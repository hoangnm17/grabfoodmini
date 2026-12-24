// Explicit operator action against a registered account; registration never accepts admin role.
const mongoose = require('mongoose');

(async () => {
  if (!process.env.MONGO_URI || !process.argv[2])
    throw new Error('MONGO_URI and registered phone required');
  const c = await mongoose.createConnection(process.env.MONGO_URI).asPromise();
  try {
    const result = await c.db
      .collection('users')
      .updateOne({ phone: process.argv[2] }, { $set: { role: 'admin' } });
    if (!result.matchedCount) throw new Error('Account not found');
    console.log('Role updated; log in again for new claims.');
  } finally {
    await c.close();
  }
})().catch((e) => {
  console.error(e.message);
  process.exitCode = 1;
});
