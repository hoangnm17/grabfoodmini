// Export/import ordinary account fields across Mongo versions, preserving ObjectId and bcrypt.
// Refresh tokens are deliberately invalidated at the RS256 cutover.
const mongoose = require('mongoose');
const fs = require('node:fs');

(async () => {
  const [mode, file] = process.argv.slice(2);
  if (!file || !['export', 'import', 'verify'].includes(mode) || !process.env.MONGO_URI)
    throw new Error('MONGO_URI and export|import|verify <file.jsonl> required');
  const connection = await mongoose.createConnection(process.env.MONGO_URI).asPromise();
  try {
    const users = connection.db.collection('users');
    if (mode === 'export') {
      const fd = fs.openSync(file, 'wx', 0o600);
      let count = 0;
      try {
        for await (const u of users.find()) {
          fs.writeSync(
            fd,
            JSON.stringify({
              _id: String(u._id),
              phone: u.phone,
              password: u.password,
              username: u.username || '',
              email: u.email || null,
              role: u.role === 'admin' ? 'admin' : 'customer',
            }) + '\n',
          );
          count++;
        }
      } finally {
        fs.closeSync(fd);
      }
      console.log(`Exported ${count} identities to sensitive local file; source unchanged.`);
      return;
    }
    const rows = fs
      .readFileSync(file, 'utf8')
      .trim()
      .split(/\r?\n/)
      .filter(Boolean)
      .map(JSON.parse);
    if (
      new Set(rows.map((r) => r._id)).size !== rows.length ||
      new Set(rows.map((r) => r.phone)).size !== rows.length
    )
      throw new Error('Duplicate source ID/phone');
    for (const row of rows)
      if (
        !/^[a-f0-9]{24}$/.test(row._id) ||
        typeof row.phone !== 'string' ||
        !row.phone ||
        !/^\$2[aby]\$/.test(row.password || '')
      )
        throw new Error('Invalid source identity; review before migration');
    if (mode === 'import') await users.createIndex({ phone: 1 }, { unique: true });
    let inserted = 0;
    for (const row of rows)
      await connection.transaction(async (session) => {
        const id = new mongoose.Types.ObjectId(row._id);
        const old = await users.findOne({ $or: [{ _id: id }, { phone: row.phone }] }, { session });
        if (old) {
          if (
            String(old._id) !== row._id ||
            ['phone', 'password', 'username', 'email', 'role'].some(
              (k) => (old[k] ?? (k === 'email' ? null : '')) !== row[k],
            )
          )
            throw new Error('Existing identity conflict ' + row._id);
        } else {
          if (mode === 'verify') throw new Error('Missing identity ' + row._id);
          await users.insertOne({ ...row, _id: id }, { session });
          inserted++;
        }
      });
    console.log(JSON.stringify({ mode, verified: rows.length, inserted }));
  } finally {
    await connection.close();
  }
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
