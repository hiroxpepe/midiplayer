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
using System.Globalization;

namespace MidiPlayer.Check {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// says if what came out of the PC is the song: the two sounds are put side by side by their loudness in each
    /// 10 ms, and by how loud the low and the high parts are. the two may have other sample rates and another volume.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class SoundCompare {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const double WINDOW_SECONDS = 0.01;
        const int MAX_DELAY = 400; // windows
        const int SMOOTH = 2; // windows on each side: two notes that beat, and the edge of a window, are no difference
        const int PARTS = 4;
        const int PART_DELAY = 30; // windows on each side of the delay of the whole
        const float SILENCE = 0.0005f; // of the top: about -66 dB
        const double MATCH_WANTED = 0.95;
        const double BAND_WANTED_DB = 3;
        const double QUIET = 0.02; // of the loudest window: what is under it is not looked at for a gap
        const double GAP = 0.1; // of what should be heard
        const int GAP_WINDOWS = 2; // shorter ones are the edge of a window
        const double TOP_PART_WANTED = 0.0001; // of all values

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly double[] BANDS = { 100, 300, 1000, 3000, 9000 };

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public bool IsGood { get; private set; }

        /// <summary>
        /// what is wrong, in words; empty when it is good.
        /// </summary>
        public string Reason { get; private set; } = string.Empty;

        /// <summary>
        /// the largest value that was heard.
        /// </summary>
        public float Peak { get; private set; }

        /// <summary>
        /// 1 when the loudness goes the same way at all times.
        /// </summary>
        public double Match { get; private set; }

        /// <summary>
        /// the time from the start of the hearing to the start of the song.
        /// </summary>
        public int DelayMilliseconds { get; private set; }

        /// <summary>
        /// the delay of each quarter: it goes up when the PC plays too slow, or has lost time.
        /// </summary>
        public IReadOnlyList<int> PartDelaysMilliseconds { get; private set; } = Array.Empty<int>();

        /// <summary>
        /// how much louder each quarter is: the same in all, when nothing on the way changes the volume.
        /// </summary>
        public IReadOnlyList<double> PartGainsDB { get; private set; } = Array.Empty<double>();

        /// <summary>
        /// how much louder what was heard is.
        /// </summary>
        public double GainDB { get; private set; }

        /// <summary>
        /// the time in which the song sounds and nothing is heard.
        /// </summary>
        public int GapMilliseconds { get; private set; }

        /// <summary>
        /// for each part from low to high: how much louder it is than the song has it, apart from the volume.
        /// </summary>
        public IReadOnlyList<double> BandsDB { get; private set; } = Array.Empty<double>();

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Methods [verb]

        /// <summary>
        /// both are in one channel.
        /// </summary>
        public static SoundCompare Of(float[] heard, int heard_rate, float[] song, int song_rate) {
            var result = new SoundCompare();
            var at_top = 0;
            foreach (var value in heard) {
                result.Peak = Math.Max(result.Peak, Math.Abs(value));
                if (Math.Abs(value) >= 0.999f) { at_top++; }
            }
            if (result.Peak < SILENCE) {
                result.Reason = "no sound came out";
                return result;
            }
            var heard_loud = levelsOf(sound: heard, rate: heard_rate);
            var song_loud = levelsOf(sound: song, rate: song_rate);
            var (heard_smooth, song_smooth) = (smoothOf(levels: heard_loud), smoothOf(levels: song_loud));
            var delay = 0;
            result.Match = -1;
            for (var i = 0; i <= Math.Min(MAX_DELAY, heard_loud.Length - song_loud.Length / 2); i++) {
                var match = matchOf(heard: heard_smooth, song: song_smooth, delay: i);
                if (match > result.Match) { (result.Match, delay) = (match, i); }
            }
            var many = Math.Min(song_loud.Length, heard_loud.Length - delay);
            result.DelayMilliseconds = (int) Math.Round(delay * WINDOW_SECONDS * 1000);
            var gain = Math.Sqrt(energyOf(levels: heard_loud, from: delay, many: many) / Math.Max(energyOf(levels: song_loud, from: 0, many: many), double.Epsilon));
            result.GainDB = inDB(power: gain * gain);
            result.GapMilliseconds = (int) Math.Round(gapOf(heard: heard_loud, song: song_loud, delay: delay, many: many, gain: gain) * WINDOW_SECONDS * 1000);
            result.lookAtParts(heard: heard_smooth, song: song_smooth, delay: delay, many: many);
            var bands = new List<double>();
            foreach (var band in BANDS) {
                var wanted = powerOf(sound: song, rate: song_rate, from: 0, seconds: many * WINDOW_SECONDS, band: band);
                var got = powerOf(sound: heard, rate: heard_rate, from: delay * WINDOW_SECONDS, seconds: many * WINDOW_SECONDS, band: band);
                bands.Add(wanted < 1e-9 ? 0 : inDB(power: Math.Max(got, 1e-15) / wanted) - result.GainDB); // a part that the song does not have says nothing
            }
            result.BandsDB = bands;
            result.Reason = result.Match < MATCH_WANTED ? "it does not go as the song does"
                : result.GapMilliseconds > 0 ? "the sound has breaks"
                : at_top > heard.Length * TOP_PART_WANTED ? "the sound goes over the top"
                : bands.Exists(x => Math.Abs(x) > BAND_WANTED_DB) ? "a part from low to high is too weak or too loud"
                : string.Empty;
            result.IsGood = result.Reason.Length == 0;
            return result;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public override string ToString() {
            var culture = CultureInfo.InvariantCulture;
            var bands = string.Join("/", new List<double>(BandsDB).ConvertAll(x => x.ToString("F1", culture)));
            return $"{(IsGood ? "OK" : "NG")} peak={Peak.ToString("F3", culture)} match={Match.ToString("F3", culture)} delay_ms={DelayMilliseconds} gain_db={GainDB.ToString("F1", culture)} gap_ms={GapMilliseconds} bands_db={bands} part_delays_ms={string.Join("/", PartDelaysMilliseconds)} part_gains_db={string.Join("/", new List<double>(PartGainsDB).ConvertAll(x => x.ToString("F1", culture)))}{(IsGood ? "" : " reason=" + Reason)}";
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static double inDB(double power) => 10 * Math.Log10(Math.Max(power, 1e-15));

        static double[] levelsOf(float[] sound, int rate) {
            var levels = new double[(int) (sound.Length / (rate * WINDOW_SECONDS))];
            for (var i = 0; i < levels.Length; i++) {
                var from = (int) (i * rate * WINDOW_SECONDS);
                var to = (int) ((i + 1) * rate * WINDOW_SECONDS);
                var sum = 0.0;
                for (var k = from; k < to; k++) { sum += sound[k] * (double) sound[k]; }
                levels[i] = Math.Sqrt(sum / (to - from));
            }
            return levels;
        }

        static double[] smoothOf(double[] levels) {
            var smooth = new double[levels.Length];
            for (var i = 0; i < smooth.Length; i++) {
                var (from, to) = (Math.Max(i - SMOOTH, 0), Math.Min(i + SMOOTH, smooth.Length - 1));
                smooth[i] = Math.Sqrt(energyOf(levels: levels, from: from, many: to - from + 1) / (to - from + 1));
            }
            return smooth;
        }

        static double energyOf(double[] levels, int from, int many) {
            var sum = 0.0;
            for (var i = from; i < from + many; i++) { sum += levels[i] * levels[i]; }
            return sum;
        }

        static double matchOf(double[] heard, double[] song, int delay) {
            var many = Math.Min(song.Length, heard.Length - delay);
            double x = 0, y = 0, square_x = 0, square_y = 0, both = 0;
            for (var i = 0; i < many; i++) {
                var (one, other) = (heard[i + delay], song[i]);
                x += one; y += other; square_x += one * one; square_y += other * other; both += one * other;
            }
            var under = Math.Sqrt(Math.Max(square_x - x * x / many, 0) * Math.Max(square_y - y * y / many, 0));
            return under < 1e-12 ? 0 : (both - x * y / many) / under;
        }

        static int gapOf(double[] heard, double[] song, int delay, int many, double gain) {
            var loudest = 0.0;
            foreach (var value in song) { loudest = Math.Max(loudest, value); }
            var (gap, run) = (0, 0);
            for (var i = 1; i < many - 1; i++) {
                var wanted = Math.Min(song[i], Math.Min(song[i - 1], song[i + 1]));
                run = wanted > loudest * QUIET && heard[i + delay] < wanted * gain * GAP ? run + 1 : 0;
                gap += run == GAP_WINDOWS ? GAP_WINDOWS : run > GAP_WINDOWS ? 1 : 0;
            }
            return gap;
        }

        // the mean power of what is about the given height.
        static double powerOf(float[] sound, int rate, double from, double seconds, double band) {
            var turn = 2 * Math.PI * band / rate;
            var narrow = Math.Sin(turn) / 2;
            var (gain, back1, back2) = (narrow / (1 + narrow), -2 * Math.Cos(turn) / (1 + narrow), (1 - narrow) / (1 + narrow));
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0, sum = 0;
            var begin = (int) (from * rate);
            var end = Math.Min((int) ((from + seconds) * rate), sound.Length);
            for (var i = begin; i < end; i++) {
                var y = gain * (sound[i] - x2) - back1 * y1 - back2 * y2;
                (x2, x1, y2, y1) = (x1, sound[i], y1, y);
                sum += y * y;
            }
            return sum / Math.Max(end - begin, 1);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void lookAtParts(double[] heard, double[] song, int delay, int many) {
            var (delays, gains) = (new List<int>(), new List<double>());
            var size = many / PARTS;
            for (var from = 0; size > 0 && from + size <= many; from += size) {
                var part = song[from..(from + size)];
                var (best, best_delay) = (-2.0, delay);
                for (var i = Math.Max(delay - PART_DELAY, 0); i <= delay + PART_DELAY && from + i + size <= heard.Length; i++) {
                    var match = matchOf(heard: heard, song: part, delay: from + i);
                    if (match > best) { (best, best_delay) = (match, i); }
                }
                delays.Add((int) Math.Round(best_delay * WINDOW_SECONDS * 1000));
                gains.Add(inDB(power: energyOf(levels: heard, from: from + best_delay, many: size) / Math.Max(energyOf(levels: part, from: 0, many: size), 1e-12)));
            }
            (PartDelaysMilliseconds, PartGainsDB) = (delays, gains);
        }
    }
}
