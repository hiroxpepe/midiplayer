// Tests for the word check of a document.
// Run with: node --test tools/*_test.js
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { check_basic_english } from './basic_english_check.js';

const WORDS = new Set(['the', 'dog', 'runs', 'see']);

test('a text with words of the list only is taken', () => {
  assert.deepEqual(check_basic_english('The dog runs.', WORDS), []);
});

test('a word not in the list is named one time', () => {
  assert.deepEqual(check_basic_english('The cat runs. See the cat.', WORDS), ["word not in the allowed vocabulary: 'cat'"]);
});

test('a name with a big first letter is taken inside a sentence, and looked at when it opens one', () => {
  assert.deepEqual(check_basic_english('See the Unity dog.', WORDS), []);
  assert.deepEqual(check_basic_english('Unity runs.', WORDS), ["word not in the allowed vocabulary: 'Unity'"]);
});

test('code, a comment, and the address of a link are not looked at', () => {
  const text = 'The `cat` runs.\n\n```js\nconst cat = 1;\n```\n\n<!-- cat -->\n\nSee [the dog](https://cat.example/cat).\n';
  assert.deepEqual(check_basic_english(text, WORDS), []);
});

test('a word with the mark of an owner is looked at with no mark', () => {
  assert.deepEqual(check_basic_english("See the dog's dog.", WORDS), []);
});
