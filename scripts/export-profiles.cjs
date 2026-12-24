// Offline migration, not service-to-service integration. Requires an operator-supplied source URI.
const mongoose = require('mongoose');
const fs = require('node:fs');
const path = require('node:path');

(async () => {
  if (!process.env.SOURCE_MONGO_URI || !process.argv[2])
    throw new Error('SOURCE_MONGO_URI and output JSONL path required');
  const connection = await mongoose.createConnection(process.env.SOURCE_MONGO_URI).asPromise();
  const target = path.resolve(process.argv[2]);
  const fd = fs.openSync(target, 'wx', 0o600);
  let count = 0;
  try {
    for await (const p of connection.db.collection('userprofiles').find()) {
      if (!p.userId || !p._id) throw new Error('Profile without source IDs');
      fs.writeSync(
        fd,
        JSON.stringify({
          legacyId: String(p._id),
          userId: String(p.userId),
          fullName: p.fullName || '',
          address: p.address || '',
          avatar: p.avatar || '',
        }) + '\n',
      );
      count++;
    }
  } finally {
    fs.closeSync(fd);
    await connection.close();
  }
  console.log(
    `Exported ${count} profiles; source untouched. Importer validates mapping and field equality.`,
  );
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
