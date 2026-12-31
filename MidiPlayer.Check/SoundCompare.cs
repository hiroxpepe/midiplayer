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

using System;
using System.Collections.Generic;
using System.Globalization;

namespace MidiPlayer.Check {
    /// <summary>
    /// says if what came out of the PC is the song: the two sounds are put side by side by their loudness in each
    /// 10 ms, and by how loud the low and the high parts are. the two may have other sample rates and another volume.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class SoundCompare {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const double WINDOW_SECONDS = 0.01;
        const int MAX_LAG = 400; // windows
        const int SMOOTH = 2; // windows on each side: two notes that beat, and the edge of a window, are no difference
        const int PARTS = 4;
        const int PART_LAG = 30; // windows on each side of the lag of the whole
        const float SILENCE = 0.0005f; // of the top: about -66 dB
        const double LIKENESS_WANTED = 0.95;
        const double BAND_WANTED_DB = 3;
        const double QUIET = 0.02; // of the loudest window: what is under it is not looked at for a gap
        const double GAP = 0.1; // of what should be heard
        const int GAP_WINDOWS = 2; // shorter ones are the edge of a window
        const double TOP_PART_WANTED = 0.0001; // of all values

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // static Fields [nouns, noun phrases]

        static readonly double[] BANDS = { 100, 300, 1000, 3000, 9000 };

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective]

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
        public double Likeness { get; private set; }

        /// <summary>
        /// the time from the start of the hearing to the start of the song.
        /// </summary>
        public int LagMilliseconds { get; private set; }

        /// <summary>
        /// the lag of each quarter: it goes up when the PC plays too slow, or has lost time.
        /// </summary>
        public IReadOnlyList<int> PartLagsMilliseconds { get; private set; } = Array.Empty<int>();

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
        // public static Methods [verb, verb phrases]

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
            var heard_loud = loudnessOf(sound: heard, rate: heard_rate);
            var song_loud = loudnessOf(sound: song, rate: song_rate);
            var (heard_smooth, song_smooth) = (smoothOf(loudness: heard_loud), smoothOf(loudness: song_loud));
            var lag = 0;
            result.Likeness = -1;
            for (var i = 0; i <= Math.Min(MAX_LAG, heard_loud.Length - song_loud.Length / 2); i++) {
                var likeness = likenessOf(heard: heard_smooth, song: song_smooth, lag: i);
                if (likeness > result.Likeness) { (result.Likeness, lag) = (likeness, i); }
            }
            var many = Math.Min(song_loud.Length, heard_loud.Length - lag);
            result.LagMilliseconds = (int) Math.Round(lag * WINDOW_SECONDS * 1000);
            var gain = Math.Sqrt(energyOf(loudness: heard_loud, from: lag, many: many) / Math.Max(energyOf(loudness: song_loud, from: 0, many: many), double.Epsilon));
            result.GainDB = dB(power: gain * gain);
            result.GapMilliseconds = (int) Math.Round(gapOf(heard: heard_loud, song: song_loud, lag: lag, many: many, gain: gain) * WINDOW_SECONDS * 1000);
            result.lookAtParts(heard: heard_smooth, song: song_smooth, lag: lag, many: many);
            var bands = new List<double>();
            foreach (var band in BANDS) {
                var wanted = powerOf(sound: song, rate: song_rate, from: 0, seconds: many * WINDOW_SECONDS, band: band);
                var got = powerOf(sound: heard, rate: heard_rate, from: lag * WINDOW_SECONDS, seconds: many * WINDOW_SECONDS, band: band);
                bands.Add(wanted < 1e-9 ? 0 : dB(power: Math.Max(got, 1e-15) / wanted) - result.GainDB); // a part that the song does not have says nothing
            }
            result.BandsDB = bands;
            result.Reason = result.Likeness < LIKENESS_WANTED ? "it does not go as the song does"
                : result.GapMilliseconds > 0 ? "the sound has breaks"
                : at_top > heard.Length * TOP_PART_WANTED ? "the sound goes over the top"
                : bands.Exists(x => Math.Abs(x) > BAND_WANTED_DB) ? "a part from low to high is too weak or too loud"
                : string.Empty;
            result.IsGood = result.Reason.Length == 0;
            return result;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb, verb phrases]

        public override string ToString() {
            var c = CultureInfo.InvariantCulture;
            var bands = string.Join("/", new List<double>(BandsDB).ConvertAll(x => x.ToString("F1", c)));
            return $"{(IsGood ? "OK" : "NG")} peak={Peak.ToString("F3", c)} likeness={Likeness.ToString("F3", c)} lag_ms={LagMilliseconds} gain_db={GainDB.ToString("F1", c)} gap_ms={GapMilliseconds} bands_db={bands} part_lags_ms={string.Join("/", PartLagsMilliseconds)} part_gains_db={string.Join("/", new List<double>(PartGainsDB).ConvertAll(x => x.ToString("F1", c)))}{(IsGood ? "" : " reason=" + Reason)}";
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        void lookAtParts(double[] heard, double[] song, int lag, int many) {
            var (lags, gains) = (new List<int>(), new List<double>());
            var size = many / PARTS;
            for (var from = 0; size > 0 && from + size <= many; from += size) {
                var part = song[from..(from + size)];
                var (best, best_lag) = (-2.0, lag);
                for (var i = Math.Max(lag - PART_LAG, 0); i <= lag + PART_LAG && from + i + size <= heard.Length; i++) {
                    var likeness = likenessOf(heard: heard, song: part, lag: from + i);
                    if (likeness > best) { (best, best_lag) = (likeness, i); }
                }
                lags.Add((int) Math.Round(best_lag * WINDOW_SECONDS * 1000));
                gains.Add(dB(power: energyOf(loudness: heard, from: from + best_lag, many: size) / Math.Max(energyOf(loudness: part, from: 0, many: size), 1e-12)));
            }
            (PartLagsMilliseconds, PartGainsDB) = (lags, gains);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb, verb phrases]

        static double dB(double power) => 10 * Math.Log10(Math.Max(power, 1e-15));

        static double[] loudnessOf(float[] sound, int rate) {
            var loudness = new double[(int) (sound.Length / (rate * WINDOW_SECONDS))];
            for (var i = 0; i < loudness.Length; i++) {
                var from = (int) (i * rate * WINDOW_SECONDS);
                var to = (int) ((i + 1) * rate * WINDOW_SECONDS);
                var sum = 0.0;
                for (var k = from; k < to; k++) { sum += sound[k] * (double) sound[k]; }
                loudness[i] = Math.Sqrt(sum / (to - from));
            }
            return loudness;
        }

        static double[] smoothOf(double[] loudness) {
            var smooth = new double[loudness.Length];
            for (var i = 0; i < smooth.Length; i++) {
                var (from, to) = (Math.Max(i - SMOOTH, 0), Math.Min(i + SMOOTH, smooth.Length - 1));
                smooth[i] = Math.Sqrt(energyOf(loudness: loudness, from: from, many: to - from + 1) / (to - from + 1));
            }
            return smooth;
        }

        static double energyOf(double[] loudness, int from, int many) {
            var sum = 0.0;
            for (var i = from; i < from + many; i++) { sum += loudness[i] * loudness[i]; }
            return sum;
        }

        static double likenessOf(double[] heard, double[] song, int lag) {
            var many = Math.Min(song.Length, heard.Length - lag);
            double x = 0, y = 0, xx = 0, yy = 0, xy = 0;
            for (var i = 0; i < many; i++) {
                var (a, b) = (heard[i + lag], song[i]);
                x += a; y += b; xx += a * a; yy += b * b; xy += a * b;
            }
            var under = Math.Sqrt(Math.Max(xx - x * x / many, 0) * Math.Max(yy - y * y / many, 0));
            return under < 1e-12 ? 0 : (xy - x * y / many) / under;
        }

        static int gapOf(double[] heard, double[] song, int lag, int many, double gain) {
            var loudest = 0.0;
            foreach (var value in song) { loudest = Math.Max(loudest, value); }
            var (gap, run) = (0, 0);
            for (var i = 1; i < many - 1; i++) {
                var wanted = Math.Min(song[i], Math.Min(song[i - 1], song[i + 1]));
                run = wanted > loudest * QUIET && heard[i + lag] < wanted * gain * GAP ? run + 1 : 0;
                gap += run == GAP_WINDOWS ? GAP_WINDOWS : run > GAP_WINDOWS ? 1 : 0;
            }
            return gap;
        }

        // the mean power of what is about the given height.
        static double powerOf(float[] sound, int rate, double from, double seconds, double band) {
            var w = 2 * Math.PI * band / rate;
            var alpha = Math.Sin(w) / 2;
            var (b, a1, a2) = (alpha / (1 + alpha), -2 * Math.Cos(w) / (1 + alpha), (1 - alpha) / (1 + alpha));
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0, sum = 0;
            var begin = (int) (from * rate);
            var end = Math.Min((int) ((from + seconds) * rate), sound.Length);
            for (var i = begin; i < end; i++) {
                var y = b * (sound[i] - x2) - a1 * y1 - a2 * y2;
                (x2, x1, y2, y1) = (x1, sound[i], y1, y);
                sum += y * y;
            }
            return sum / Math.Max(end - begin, 1);
        }
    }
}
