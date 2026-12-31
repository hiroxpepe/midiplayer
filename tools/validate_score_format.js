#!/usr/bin/env node
// CLI: node validate_score_format.js <song-folder-or-file.json> [max-line-length]
//
// A real, given formatting need the master's own true word raised, checked
// against the real Meowziq data (song.json/pattern.json/phrase.json/
// player.json), the DSL's own true, given style: every JSON object holding
// more than one property spreads those properties one per line — never
// several key/value pairs crammed onto one dense line, and never a whole
// object's braces held on one physical line. `data`/`auto`/`chord`/`beat`
// values themselves stay one whole string each, exactly as the DSL already
// reads them; this check is about the surrounding object's own true shape,
// never about splitting a value's own text.
//
// Reads every *.json file at the given path (a single file, or every
// *.json a folder holds) and rejects:
//   1) a line holding an opening "{" and its own closing "}" together, once
//      that line holds two or more "key": pairs (a whole object crammed
//      onto one line, rather than one property per line);
//   2) any physical line over the given max length (default 120) — even a
//      single long `auto`/`chord`/`beat` value stays under this, in every
//      real Meowziq/Quyno score checked so far (the longest real line found
//      is under 100 chars); a line past 120 is the one true, given symptom
//      of packing too many true bars into a single pattern/phrase entry
//      instead of repeating a shorter pattern name several times in
//      song.json's own pattern array.
//   3) (phrase.json only) a silent instrument held inside a `drum` entry's
//      own `data.inst`/`data.beat` pair — the master's own true word: a
//      beat string holding nothing but "-" (past "[", "]", "|") plays no
//      real sound at all, and its own instrument name is dead weight in
//      the file; drop that instrument (and its own paired beat string)
//      from both arrays outright rather than keeping a silent placeholder.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join } from 'node:path';

const target = process.argv[2];
const max_length = Number(process.argv[3]) || 120;
if (!target) {
  console.error('usage: node validate_score_format.js <song-folder-or-file.json> [max-line-length]');
  process.exit(1);
}

function collect_json_files(path) {
  const st = statSync(path);
  if (st.isFile()) { return path.endsWith('.json') ? [path] : []; }
  return readdirSync(path)
    .filter((name) => name.endsWith('.json'))
    .map((name) => join(path, name));
}

function count_key_pairs(line) {
  const matches = line.match(/"[^"]+"\s*:/g);
  return matches ? matches.length : 0;
}

function is_silent_beat(beat) {
  const inner = beat.replace(/[[\]|]/g, '');
  return [...inner].every((c) => c === '-');
}

function check_silent_drum_instruments(path) {
  const text = readFileSync(path, 'utf-8');
  let json;
  try {
    json = JSON.parse(text);
  } catch {
    return []; // a JSON syntax error is a different check's own true job
  }
  const problems = [];
  for (const entry of json.phrase ?? []) {
    if (entry.type !== 'drum' || !entry.data?.inst || !entry.data?.beat) { continue; }
    entry.data.inst.forEach((inst, i) => {
      const beat = entry.data.beat[i];
      if (beat !== undefined && is_silent_beat(beat)) {
        problems.push({ kind: 'silent_drum_instrument', pattern: entry.name, inst });
      }
    });
  }
  return problems;
}

function check_file(path, max_length) {
  const text = readFileSync(path, 'utf-8');
  const lines = text.split('\n');
  const problems = [];
  lines.forEach((raw_line, i) => {
    const line = raw_line.replace(/\r$/, '');
    if (line.length > max_length) {
      problems.push({ line_number: i + 1, kind: 'long_line', length: line.length });
      return;
    }
    if (line.includes('{') && line.includes('}') && count_key_pairs(line) >= 2) {
      problems.push({ line_number: i + 1, kind: 'crammed_object' });
    }
  });
  if (path.endsWith('phrase.json')) {
    problems.push(...check_silent_drum_instruments(path));
  }
  return problems;
}

const files = collect_json_files(target);
if (files.length === 0) {
  console.error(`validate_score_format: no .json files found at ${target}`);
  process.exit(1);
}

let any_failed = false;
for (const file of files) {
  const problems = check_file(file, max_length);
  if (problems.length === 0) {
    console.log(`${file}: format OK`);
    continue;
  }
  any_failed = true;
  console.error(`validate_score_format: REJECTED — ${file}`);
  for (const p of problems) {
    if (p.kind === 'long_line') {
      console.error(`  line ${p.line_number}: ${p.length} chars (max ${max_length}) — a pattern/phrase entry this long packs too many bars into one name; repeat a shorter pattern name in song.json's own pattern array instead`);
    } else if (p.kind === 'crammed_object') {
      console.error(`  line ${p.line_number}: an object's properties are crammed onto one line — one "key": value per line, matching the real Meowziq data's own true style`);
    } else if (p.kind === 'silent_drum_instrument') {
      console.error(`  pattern "${p.pattern}": "${p.inst}" plays no real sound at all (its own beat string holds only "-") — drop it from both data.inst and data.beat`);
    }
  }
}

process.exit(any_failed ? 1 : 0);
