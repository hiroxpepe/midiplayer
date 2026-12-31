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
using System.Globalization;
using System.IO;
using System.Threading;
using MidiPlayer.FluidSynth;

namespace MidiPlayer.Check {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // internal Classes

    /// <summary>
    /// plays the beginning of a song as the player does, hears what comes out of the PC, and says if it is that song.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    static class Program {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int SYNTH_RATE = 44100;
        const int PART = 441;
        const int SECONDS = 20;
        const string SETTINGS = "conf/app_conf.json";

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal static Methods [verb]

        /// <summary>
        /// usage: MidiPlayer.Check [the sound font] [the song]. with none, those that the window has in its settings are
        /// taken: it is run in the folder of the window. the result is 0 when it is good.
        /// </summary>
        internal static int Main(string[] args) {
            try {
                if (args.Length < 2 && !File.Exists(path: SETTINGS)) {
                    Console.WriteLine($"sound_check: NG reason=the window has no settings yet: {Path.GetFullPath(path: SETTINGS)}");
                    return 1;
                }
                Config.Load();
                var font = args.Length < 2 ? Env.SoundFontPath : args[0];
                var song = args.Length < 2 ? Env.MidiFilePath : args[1];
                foreach (var path in new[] { font, song }) {
                    Console.WriteLine($"file: {path} {(File.Exists(path: path) ? new FileInfo(fileName: path).Length.ToString(CultureInfo.InvariantCulture) : "is not there")}");
                }
                var wanted = render(font: font, song: song);
                using var synth = new Synth(has_chorus: false);
                if (!synth.OpenSoundFont(path: font)) { throw new InvalidOperationException("the sound font can not be used."); }
                using (var before = new PCSound()) { // with the way out open, and no song yet
                    Console.WriteLine(FormattableString.Invariant($"speaker: {before.Name}, volume {before.Volume * 100:F0} of 100{(before.IsMuted ? ", MUTED" : "")}, {before.Rate} Hz"));
                    Thread.Sleep(1000);
                    var peak = peakOf(sound: before.Stop());
                    Console.WriteLine(FormattableString.Invariant($"before the song: peak {peak:F4}{(peak > 0.0005f ? ", ANOTHER SOUND PLAYS" : "")}"));
                }
                using var sound = new PCSound();
                Thread.Sleep(500);
                if (!synth.Play(path: song)) { throw new InvalidOperationException("the song can not be played."); }
                Thread.Sleep(SECONDS * 1000 + 500);
                var result = SoundCompare.Of(heard: sound.Stop(), heard_rate: sound.Rate, song: wanted, song_rate: SYNTH_RATE);
                var is_shut = sound.IsMuted || sound.Volume < 0.01f; // the sound is right up to the speaker, and nobody hears it
                Console.WriteLine($"sound_check: {result}{(is_shut ? " BUT the volume of the PC is off" : "")}");
                return result.IsGood && !is_shut ? 0 : 1;
            } catch (Exception ex) {
                Console.WriteLine($"sound_check: NG reason={ex.GetType().Name}: {ex.Message}");
                return 1;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static float peakOf(float[] sound) {
            var peak = 0f;
            foreach (var value in sound) { peak = Math.Max(peak, Math.Abs(value)); }
            return peak;
        }

        // the song as it should be, made with no speaker.
        static float[] render(string font, string song) {
            using var synth = new Synth(has_driver: false, has_chorus: false);
            if (!synth.OpenSoundFont(path: font)) { throw new InvalidOperationException("the sound font can not be used."); }
            if (!synth.Play(path: song)) { throw new InvalidOperationException("the song can not be used."); }
            var (left, right, whole) = (new float[PART], new float[PART], new float[SYNTH_RATE * SECONDS]);
            for (var i = 0; i < whole.Length; i += PART) {
                synth.Render(left: left, right: right);
                for (var k = 0; k < PART; k++) { whole[i + k] = (left[k] + right[k]) / 2; }
            }
            return whole;
        }
    }
}
