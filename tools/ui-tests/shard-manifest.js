// Playwright runs this reporter for the unsharded --list and for each shard.
// Record one ID per completed test, even when it needed a retry.
const fs = require('node:fs');
const path = require('node:path');

module.exports = class {
  onBegin(config, suite) {
    this.shard = config.shard;
    this.tests = suite.allTests();
  }

  onEnd() {
    const tests = this.shard
      ? this.tests.filter(test => test.results.some(r => r.status === 'passed' || r.status === 'failed'))
      : this.tests;
    const ids = tests.map(test => test.id);
    fs.writeFileSync(process.env.UI_TEST_MANIFEST, JSON.stringify(ids));
  }
};

// Compare identities, not just counts: a repeated test could mask a missing one.
if (require.main === module) {
  const [dir, count] = process.argv.slice(2);
  const read = name => JSON.parse(fs.readFileSync(path.join(dir, 'ui-' + name + '.json'), 'utf8'));
  const expected = read('expected');
  const missing = new Set(expected);
  if (!expected.length || missing.size !== expected.length) throw new Error('Empty or duplicate UI test inventory');
  for (let i = 1; i <= Number(count); i++) {
    const ids = read('shard-' + i);
    if (!ids.length) throw new Error(`UI shard ${i} ran no tests`);
    for (const id of ids) {
      if (!missing.delete(id)) throw new Error(`Unexpected or duplicate test in UI shard ${i}: ${id}`);
    }
  }
  if (missing.size) throw new Error(`Missing ${missing.size} UI tests: ${[...missing].slice(0, 10).join(', ')}`);
  console.log(`Verified all ${expected.length} UI tests across ${count} shards.`);
}
