'use strict';
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname, '..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const pkg = JSON.parse(read('package.json'));
const lock = JSON.parse(read('package-lock.json'));
const tools = JSON.parse(read('scripts/toolchain.json'));
assert.equal(pkg.version, lock.version);
assert.deepEqual(pkg.dependencies, lock.packages[''].dependencies);
assert.match(pkg.version, /^\d+\.\d+\.\d+$/);
assert.equal(pkg.private, true);
for (const [name, version] of Object.entries(pkg.dependencies)) {
  const item = lock.packages['node_modules/' + name];
  assert.equal(item.version, version);
  assert.match(item.integrity, /^sha512-/);
  assert.match(item.resolved, /^https:\/\/registry\.npmjs\.org\//);
  assert.equal(JSON.parse(read('node_modules/' + name + '/package.json')).version, version);
}
for (const dep of Object.values(tools)) {
  assert.match(dep.sha256, /^[0-9a-f]{64}$/);
  assert.ok(dep.url.startsWith('https://github.com/') && dep.url.includes(dep.version));
}
const files = fs.readdirSync(path.join(root, 'src/workspace'));
for (const file of files) {
  if (!/\.(js|html|json)$/.test(file)) continue;
  const code = read('src/workspace/' + file);
  if (file.endsWith('.js')) new vm.Script(code, {filename:file});
  if (file.endsWith('.json')) JSON.parse(code);
  if (file.endsWith('.html')) for (const m of code.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/gi)) {
    if (m[1].trim()) new vm.Script(m[1], {filename:file});
  }
}
assert.equal((read('src/workspace/index.html').match(/__FLOATSPACE_VERSION__/g) || []).length, 1);
assert.match(read('src/workspace/index.html'), /href="FloatSpace.png"/);
assert.match(read('src/workspace/tabs.html'), /src="\/FloatSpace.png"/);
assert.ok(read('licenses/Wisland.txt').includes('MIT License'));
assert.ok(read('licenses/Motion.txt').includes('Motion'));
assert.ok(read('docs/releases/v'+pkg.version+'.md').includes(pkg.version));
const icon = fs.readFileSync(path.join(root, 'assets/FloatSpace.ico'));
assert.equal(icon.readUInt16LE(2), 1);
const sizes = new Set();
for (let i = 0; i < icon.readUInt16LE(4); ++i) {
  const offset = 6 + i * 16;
  sizes.add(icon[offset] || 256);
  assert.ok(icon.readUInt32LE(offset + 8) + icon.readUInt32LE(offset + 12) <= icon.length);
}
for (const n of [16,20,24,32,48,64,128,256]) assert.ok(sizes.has(n));
console.log('Source, dependency lock, version and icons OK: v' + pkg.version);
