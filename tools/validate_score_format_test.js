// Tests for the form check of a score file, and for the files the hook gives to it.
// Run with: node --test tools/*_test.js
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { cpSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { tmpdir } from 'node:os';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const TOOLS = fileURLToPath(new URL('.', import.meta.url));
const ROOT = dirname(TOOLS.replace(/[\\/]$/, ''));
const CRAMMED = '{\n    "a": { "b": 1, "c": 2 }\n}\n';
const SPREAD = '{\n    "a": {\n        "b": 1,\n        "c": 2\n    }\n}\n';

// Git tells its hooks of the outer repository by GIT_* values, and the outer test run tells its files by NODE_TEST_CONTEXT;
// a hook run in a folder of a test must see neither.
const ENV = Object.fromEntries(Object.entries(process.env).filter(([name]) => !name.startsWith('GIT_') && name !== 'NODE_TEST_CONTEXT'));

function in_folder(files, run) {
  const folder = mkdtempSync(join(tmpdir(), 'score_format_'));
  try {
    for (const [name, text] of Object.entries(files)) {
      mkdirSync(dirname(join(folder, name)), { recursive: true });
      writeFileSync(join(folder, name), text);
    }
    return run(folder);
  } finally {
    rmSync(folder, { recursive: true, force: true });
  }
}

function check(name, text) {
  return in_folder({ [name]: text }, (folder) =>
    spawnSync(process.execPath, [join(TOOLS, 'validate_score_format.js'), join(folder, name)], { encoding: 'utf-8' }));
}

function run_hook(files) {
  return in_folder(files, (folder) => {
    cpSync(join(ROOT, '.githooks'), join(folder, '.githooks'), { recursive: true });
    mkdirSync(join(folder, 'tools'), { recursive: true });
    cpSync(join(TOOLS, 'validate_score_format.js'), join(folder, 'tools', 'validate_score_format.js'));
    writeFileSync(join(folder, 'package.json'), '{ "type": "module" }\n');
    spawnSync('git', ['init', '-q'], { cwd: folder, env: ENV });
    spawnSync('git', ['add', '--', ...Object.keys(files)], { cwd: folder, env: ENV });
    return spawnSync('sh', ['.githooks/pre-commit'], { cwd: folder, env: ENV, encoding: 'utf-8' });
  });
}

test('an object with one property on each line is taken', () => {
  assert.equal(check('song.json', SPREAD).status, 0);
});

test('an object with two properties on one line is turned down, with its line number', () => {
  const result = check('song.json', CRAMMED);
  assert.equal(result.status, 1);
  assert.match(result.stderr, /line 2:/);
});

test('a line of 120 letters is taken, and one of 121 is turned down', () => {
  const line = (length) => `"${'x'.repeat(length - 2)}"`;
  assert.equal(check('phrase.json', line(120)).status, 0);
  assert.equal(check('phrase.json', line(121)).status, 1);
});

test('a drum with no sound in its beat is turned down in phrase.json, by its name', () => {
  const phrase = (beat) => JSON.stringify({ phrase: [{ type: 'drum', name: 'p', data: { inst: ['Closed_Hi_hat'], beat: [beat] } }] }, null, 4);
  assert.equal(check('phrase.json', phrase('[x---|----]')).status, 0);
  const result = check('phrase.json', phrase('[----|----]'));
  assert.equal(result.status, 1);
  assert.match(result.stderr, /Closed_Hi_hat/);
});

test('the hook stops each of the five score files when its form is wrong', () => {
  for (const name of ['song', 'pattern', 'phrase', 'player', 'mixer']) {
    const result = run_hook({ [`scores/${name}.json`]: CRAMMED });
    assert.equal(result.status, 1, name);
    assert.match(result.stdout, /JSON format check failed/, name);
  }
});

test('the hook lets a file that is not a score through', () => {
  for (const name of ['.markdownlint.json', 'Droid~/Packages/manifest.json', 'my_song.json']) {
    const result = run_hook({ [name]: CRAMMED });
    assert.equal(result.status, 0, `${name}: ${result.stdout}${result.stderr}`);
  }
});

test('the hook runs the tests of the tools when a tool is in the commit, and stops on a failed one', () => {
  const bad = "import { test } from 'node:test';\ntest('bad', () => { throw new Error('bad'); });\n";
  const good = "import { test } from 'node:test';\ntest('good', () => {});\n";
  assert.equal(run_hook({ 'tools/one_test.js': bad }).status, 1);
  assert.equal(run_hook({ 'tools/one_test.js': good }).status, 0);
});
