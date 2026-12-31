/*
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 2 of the License, or
 * (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MidiPlayer.Sample {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// a song made by code, for the pictures and for a first try of the player. it plays on all 16 channels, each with
    /// its own beat. the same number gives the same song each time.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class SampleSong {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int QUARTER = 480;
        const int STEP = QUARTER / 4;
        const int STEPS = 16; // of a bar
        const int BARS = 32;
        const int DRUM = 9;
        const int VOLUME = 7;
        const int PLACE = 10; // from left to right
        const int ROOM = 91;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly List<(int tick, int order, byte[] data)>[] _tracks = new List<(int, int, byte[])>[16];
        readonly Random _random;
        readonly int[] _roots;
        readonly int _key;
        readonly int _tempo;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly (string name, int program, int volume, int place)[] PARTS = {
            ("Lead", 81, 88, 64), ("Flute", 73, 84, 80), ("E Piano", 4, 84, 48), ("Piano", 0, 80, 72),
            ("Organ", 16, 60, 40), ("Guitar L", 27, 78, 14), ("Guitar R", 30, 58, 114), ("Bass", 33, 104, 64),
            ("Strings", 48, 66, 56), ("Drum", 0, 108, 64), ("Brass", 61, 78, 90), ("Chorus", 52, 64, 64),
            ("Warm Pad", 89, 58, 64), ("Bell", 9, 72, 98), ("Arpeggio", 90, 62, 34), ("Marimba", 12, 82, 104)
        };
        static readonly int[] SCALE = { 0, 2, 3, 5, 7, 8, 10 };

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        SampleSong(string name, int number, int key, int tempo, int[] roots) {
            Name = name;
            _random = new Random(number);
            _key = key;
            _tempo = tempo;
            _roots = roots;
            for (var i = 0; i < _tracks.Length; i++) { _tracks[i] = new List<(int, int, byte[])>(); }
            for (var bar = 0; bar < BARS; bar++) { play(bar: bar); }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Properties [noun, adjective]

        /// <summary>
        /// the songs, by name.
        /// </summary>
        public static IReadOnlyList<SampleSong> All {
            get => new[] {
                new SampleSong(name: "Blue Lantern", number: 11, key: 57, tempo: 112, roots: new[] { 0, 5, 2, 6 }),
                new SampleSong(name: "City After Rain", number: 23, key: 55, tempo: 96, roots: new[] { 5, 6, 0, 0 }),
                new SampleSong(name: "Night Train", number: 37, key: 52, tempo: 126, roots: new[] { 0, 0, 5, 6 }),
                new SampleSong(name: "Paper Boat", number: 41, key: 59, tempo: 104, roots: new[] { 0, 3, 5, 4 }),
                new SampleSong(name: "Summer Signal", number: 53, key: 54, tempo: 120, roots: new[] { 5, 2, 6, 0 }),
            };
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public string Name { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// gives the song as a midi file.
        /// </summary>
        public byte[] ToFile() {
            var file = new MemoryStream();
            write(file: file, name: "MThd", data: new byte[] { 0, 1, 0, 17, QUARTER >> 8, QUARTER & 0xFF });
            var microseconds = 60_000_000 / _tempo;
            var head = new List<(int, int, byte[])> { (0, 0, textOf(text: Name)), (0, 1, new byte[] { 0xFF, 0x51, 3, (byte) (microseconds >> 16), (byte) (microseconds >> 8), (byte) microseconds }) };
            write(file: file, name: "MTrk", data: dataOf(track: head));
            for (var i = 0; i < PARTS.Length; i++) {
                var (name, program, volume, place) = PARTS[i];
                var track = new List<(int, int, byte[])> {
                    (0, 0, textOf(text: name)), (0, 0, new[] { (byte) (0xC0 | i), (byte) program }),
                    (0, 0, new[] { (byte) (0xB0 | i), (byte) VOLUME, (byte) volume }), (0, 0, new[] { (byte) (0xB0 | i), (byte) PLACE, (byte) place }), (0, 0, new[] { (byte) (0xB0 | i), (byte) ROOM, (byte) 48 })
                };
                track.AddRange(_tracks[i]);
                write(file: file, name: "MTrk", data: dataOf(track: track));
            }
            return file.ToArray();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static byte[] textOf(string text) {
            var letters = Encoding.ASCII.GetBytes(s: text);
            var result = new byte[letters.Length + 3];
            (result[0], result[1], result[2]) = (0xFF, 3, (byte) letters.Length);
            letters.CopyTo(array: result, index: 3);
            return result;
        }

        // each event with the ticks since the one before it; at one time, a note ends before the next one begins.
        static byte[] dataOf(List<(int tick, int order, byte[] data)> track) {
            var sorted = track.ConvertAll(converter: x => x);
            var places = new Dictionary<byte[], int>();
            for (var i = 0; i < sorted.Count; i++) { places[sorted[i].data] = i; }
            sorted.Sort(comparison: (x, y) => x.tick != y.tick ? x.tick.CompareTo(value: y.tick) : x.order != y.order ? x.order.CompareTo(value: y.order) : places[x.data].CompareTo(value: places[y.data]));
            var result = new List<byte>();
            var last = 0;
            foreach (var (tick, _, data) in sorted) {
                var wait = tick - last;
                if (wait >= 1 << 14) { result.Add(item: (byte) (0x80 | wait >> 14)); }
                if (wait >= 1 << 7) { result.Add(item: (byte) (0x80 | wait >> 7 & 0x7F)); }
                result.Add(item: (byte) (wait & 0x7F));
                result.AddRange(collection: data);
                last = tick;
            }
            result.AddRange(collection: new byte[] { 0, 0xFF, 0x2F, 0 });
            return result.ToArray();
        }

        static void write(Stream file, string name, byte[] data) {
            file.Write(buffer: Encoding.ASCII.GetBytes(s: name));
            file.Write(buffer: new[] { (byte) (data.Length >> 24), (byte) (data.Length >> 16), (byte) (data.Length >> 8), (byte) data.Length });
            file.Write(buffer: data);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void play(int bar) {
            var root = _roots[bar % _roots.Length];
            var is_last = bar == BARS - 1;
            var level = bar < 2 ? 0 : bar < 4 ? 1 : 2; // the parts come in one after another
            if (is_last) {
                foreach (var channel in new[] { 3, 7, 8, 12, 13 }) { note(channel: channel, bar: bar, step: 0, length: 14, key: keyOf(degree: 0, octave: channel == 7 ? -2 : 0), power: 92); }
                note(channel: DRUM, bar: bar, step: 0, length: 4, key: 49, power: 100);
                return;
            }
            // what is held
            for (var i = 0; i < 3; i++) {
                note(channel: 12, bar: bar, step: 0, length: 16, key: keyOf(degree: root + i * 2, octave: 0), power: 70 + i * 6);
                if (level > 0) { note(channel: 8, bar: bar, step: 0, length: 15, key: keyOf(degree: root + i * 2, octave: 1), power: 74 + bar % 4 * 8); }
                if (level > 1) {
                    note(channel: 11, bar: bar, step: bar % 2 * 4, length: 10, key: keyOf(degree: root + i * 2, octave: 0), power: 82);
                    foreach (var step in new[] { 0, 6, 12 }) { note(channel: 4, bar: bar, step: step, length: 3, key: keyOf(degree: root + i * 2, octave: 0), power: 58 + step * 2); }
                }
            }
            // what is hit
            foreach (var step in new[] { 0, 3, 6, 10, 12 }) {
                for (var i = 0; i < 3; i++) { note(channel: 2, bar: bar, step: step, length: 2, key: keyOf(degree: root + i * 2, octave: 0), power: step % 4 == 0 ? 88 : 62); }
            }
            for (var step = 0; step < STEPS; step += 2) {
                note(channel: 7, bar: bar, step: step, length: step % 4 == 0 ? 2 : 1, key: keyOf(degree: root, octave: step % 8 == 6 ? -1 : -2), power: step % 4 == 0 ? 112 : 84);
                note(channel: DRUM, bar: bar, step: step, length: 1, key: step == 14 ? 46 : 42, power: step % 4 == 0 ? 84 : 58);
            }
            foreach (var step in new[] { 0, 7, 8 }) { note(channel: DRUM, bar: bar, step: step, length: 1, key: 36, power: step == 7 ? 82 : 116); }
            if (level > 0) {
                foreach (var step in new[] { 4, 12 }) { note(channel: DRUM, bar: bar, step: step, length: 1, key: 38, power: 112); }
                for (var step = 0; step < STEPS; step++) { note(channel: 14, bar: bar, step: step, length: 1, key: keyOf(degree: root + step % 4 * 2, octave: 1), power: 62 + step % 4 * 12); }
                foreach (var step in new[] { 2, 5, 8, 11, 14 }) { note(channel: 5, bar: bar, step: step, length: 1, key: keyOf(degree: root + step % 3 * 2, octave: 0), power: 64 + step * 3); }
            }
            if (bar % 4 == 0) { note(channel: DRUM, bar: bar, step: 0, length: 4, key: 49, power: 96); }
            if (bar % 4 == 3) { for (var step = 12; step < STEPS; step++) { note(channel: DRUM, bar: bar, step: step, length: 1, key: 50 - (step - 12) * 2 - (step > 13 ? 1 : 0), power: 88 + (step - 12) * 8); } }
            if (level < 2) { return; }
            for (var i = 0; i < 2; i++) { note(channel: 6, bar: bar, step: 0, length: 7, key: keyOf(degree: root + i * 4, octave: -1), power: 92); note(channel: 6, bar: bar, step: 8, length: 6, key: keyOf(degree: root + i * 4, octave: -1), power: 80); }
            foreach (var step in new[] { 1, 4, 9, 13 }) { note(channel: 3, bar: bar, step: step, length: 2, key: keyOf(degree: root + step % 5, octave: 1), power: 68 + step * 3); }
            foreach (var step in new[] { 0, 3, 6, 8, 11, 14 }) { note(channel: 15, bar: bar, step: step, length: 1, key: keyOf(degree: root + step % 4 * 2, octave: 1), power: 70 + step % 3 * 18); }
            foreach (var step in new[] { 2, 10 }) { note(channel: 13, bar: bar, step: step, length: 5, key: keyOf(degree: root + step / 5 * 2, octave: 2), power: 76 + step * 2); }
            foreach (var step in bar % 2 == 0 ? new[] { 6, 7 } : new[] { 10, 12, 14 }) {
                for (var i = 0; i < 3; i++) { note(channel: 10, bar: bar, step: step, length: 1, key: keyOf(degree: root + i * 2, octave: 0), power: 90 + step); }
            }
            sing(channel: bar / 4 % 2 == 0 ? 0 : 1, other: bar / 4 % 2 == 0 ? 1 : 0, bar: bar, root: root);
        }

        // the song itself: on the beat it is a note of the chord, and between two beats it goes to the next one of the scale.
        void sing(int channel, int other, int bar, int root) {
            var degree = root + _random.Next(maxValue: 3) * 2;
            for (var step = 0; step < 14;) {
                var length = new[] { 2, 2, 3, 4 }[_random.Next(maxValue: 4)];
                if (step % 4 == 0) { degree = root + (degree - root + 1) / 2 * 2; }
                note(channel: channel, bar: bar, step: step, length: length, key: keyOf(degree: degree, octave: 1), power: 84 + _random.Next(maxValue: 34));
                degree = Math.Clamp(value: degree + _random.Next(minValue: -2, maxValue: 3), min: root - 1, max: root + 7);
                step += length;
            }
            foreach (var step in new[] { 6, 14 }) { note(channel: other, bar: bar, step: step, length: 2, key: keyOf(degree: root + 4, octave: 1), power: 66 + step); }
        }

        int keyOf(int degree, int octave) {
            var turn = (int) Math.Floor(d: degree / 7.0);
            return _key + SCALE[degree - turn * 7] + (turn + octave) * 12;
        }

        void note(int channel, int bar, int step, int length, int key, int power) {
            var tick = (bar * STEPS + step) * STEP;
            _tracks[channel].Add(item: (tick, 1, new[] { (byte) (0x90 | channel), (byte) key, (byte) Math.Clamp(value: power + _random.Next(minValue: -4, maxValue: 5), min: 1, max: 127) }));
            _tracks[channel].Add(item: (tick + length * STEP - STEP / 8, 0, new[] { (byte) (0x80 | channel), (byte) key, (byte) 0 }));
        }
    }
}
