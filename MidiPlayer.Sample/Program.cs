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
using System.IO;

namespace MidiPlayer.Sample {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // internal Classes

    /// <summary>
    /// makes the sample songs, and takes the pictures of the README with them.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    static class Program {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal static Methods [verb]

        /// <summary>
        /// usage: MidiPlayer.Sample songs [folder], or MidiPlayer.Sample pictures [folder of the songs] [folder of the pictures] [adb].
        /// </summary>
        internal static int Main(string[] args) {
            if (args.Length == 2 && args[0] == "songs") {
                Directory.CreateDirectory(path: args[1]);
                foreach (var song in SampleSong.All) {
                    var path = Path.Combine(path1: args[1], path2: $"{song.Name}.mid");
                    File.WriteAllBytes(path: path, bytes: song.ToFile());
                    Console.WriteLine($"{path} {new FileInfo(fileName: path).Length} bytes");
                }
                return 0;
            }
            if (args.Length == 4 && args[0] == "pictures") {
                try {
                    new PhoneCamera(tool: args[3], songs: args[1], pictures: args[2]).Take();
                    return 0;
                } catch (InvalidOperationException ex) {
                    Console.WriteLine($"NG {ex.Message}");
                    return 1;
                }
            }
            Console.WriteLine("songs [folder] | pictures [folder of the songs] [folder of the pictures] [adb]");
            return 1;
        }
    }
}
