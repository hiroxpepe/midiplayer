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
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace MidiPlayer.Sample {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// takes the pictures of the README from a phone, with the sample songs. the songs that are on the phone are put aside
    /// while it works, and put back at its end in each case.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class PhoneCamera {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string PACKAGE = "com.meowtoon.midiplayer";
        const string FILES = "/sdcard/Android/data/" + PACKAGE + "/files";
        const string KEPT = FILES + "/MIDI_kept";
        const int TRIES = 8; // of a picture with meters: the most lively one is taken
        const float MUTE_X = 345, VOICE_X = 184;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly string _tool;
        readonly string _songs;
        readonly string _pictures;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public PhoneCamera(string tool, string songs, string pictures) {
            _tool = tool;
            _songs = songs;
            _pictures = pictures;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public void Take() {
            Directory.CreateDirectory(path: _pictures);
            if (shell(command: $"[ -d {KEPT} ] && echo there").Length > 0) { throw new InvalidOperationException(message: $"songs are still put aside: {KEPT}"); }
            Console.WriteLine($"songs on the phone: {shell(command: $"ls {FILES}/MIDI | wc -l").Trim()}");
            if (!shell(command: $"am force-stop {PACKAGE}; mv {FILES}/MIDI {KEPT} && mkdir {FILES}/MIDI && echo aside").Contains(value: "aside")) { throw new InvalidOperationException(message: "the songs of the phone can not be put aside. is the phone there?"); }
            var songs = Directory.GetFiles(path: _songs, searchPattern: "*.mid");
            try {
                foreach (var path in songs) { run("push", path, $"{FILES}/MIDI/{Path.GetFileName(path: path)}"); }
                shell(command: $"input keyevent 224; monkey -p {PACKAGE} -c android.intent.category.LAUNCHER 1");
                Thread.Sleep(millisecondsTimeout: 9000); // the sound font is on its way
                take();
            } finally {
                shell(command: $"am force-stop {PACKAGE}");
                foreach (var path in songs) { shell(command: $"rm -f '{FILES}/MIDI/{Path.GetFileName(path: path)}'"); } // the sample songs alone, by name
                shell(command: $"rmdir {FILES}/MIDI && mv {KEPT} {FILES}/MIDI");
                Console.WriteLine($"songs on the phone: {shell(command: $"ls {FILES}/MIDI | wc -l").Trim()}");
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void take() {
            var place = new ScreenPlace(picture: look());
            var foot = place.Height * 390f / look().Width - 42;
            void touch(float x, float y) {
                var point = place.PointOf(x: x, y: y);
                shell(command: $"input tap {point.x} {point.y}");
                Thread.Sleep(millisecondsTimeout: 400);
            }
            Console.WriteLine("play");
            touch(x: 150, y: foot);
            Thread.Sleep(millisecondsTimeout: 11000); // all parts have come in, and the long names have gone by
            save(name: "play", place: place, tries: TRIES);
            Console.WriteLine("voice");
            touch(x: VOICE_X, y: place.RowOf(channel: 7));
            Thread.Sleep(millisecondsTimeout: 600);
            save(name: "voice", place: place, tries: 1);
            touch(x: 288, y: 500); // another bass
            touch(x: 334, y: 252); // CLOSE
            Console.WriteLine("mute");
            foreach (var channel in new[] { 4, 6, 11 }) { touch(x: MUTE_X, y: place.RowOf(channel: channel)); }
            Thread.Sleep(millisecondsTimeout: 6500); // what was said goes away, and the names stand still
            save(name: "mute", place: place, tries: TRIES);
            Console.WriteLine("songs");
            touch(x: 240, y: 34);
            save(name: "songs", place: place, tries: 1);
            touch(x: 55, y: foot);
        }

        void save(string name, ScreenPlace place, int tries) {
            var (best, life) = (look(), -1f);
            for (var i = 0; i < tries; i++) {
                var picture = i == 0 ? best : look();
                var value = place.LifeOf(picture: picture);
                if (value > life) { (best, life) = (picture, value); }
            }
            var path = Path.Combine(path1: _pictures, path2: $"{name}.png");
            File.WriteAllBytes(path: path, bytes: best.Cut(top: place.Top, height: place.Height).ToFile());
            Console.WriteLine(FormattableString.Invariant($"{name}.png {best.Width} x {place.Height}, meters {life:F1}, {new FileInfo(fileName: path).Length} bytes"));
        }

        Picture look() => Picture.From(file: run("exec-out", "screencap", "-p"));

        string shell(string command) => System.Text.Encoding.UTF8.GetString(bytes: run("shell", command));

        byte[] run(params string[] words) {
            var start = new ProcessStartInfo(fileName: _tool) { RedirectStandardOutput = true, RedirectStandardInput = true };
            foreach (var word in words) { start.ArgumentList.Add(item: word); }
            using var process = Process.Start(startInfo: start)!;
            process.StandardInput.Close();
            var result = new MemoryStream();
            process.StandardOutput.BaseStream.CopyTo(destination: result);
            process.WaitForExit();
            return result.ToArray();
        }
    }
}
