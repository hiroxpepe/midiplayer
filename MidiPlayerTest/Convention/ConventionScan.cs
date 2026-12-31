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

using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MidiPlayerTest.Convention {
    /// <summary>
    /// Locates the sources to police. This is the only file that knows about paths;
    /// the rules in ConventionRules are pure and path free.
    ///
    /// PORTING: change TARGET_DIRS and this works in any C# repo. MidiPlayer.Win64 is
    /// left out: its window is of 2022, and it is kept as it is.
    /// </summary>
    static class ConventionScan
    {
        internal static readonly string[] TARGET_DIRS = {
            "MidiPlayer",
            "MidiPlayer.Midi",
            "MidiPlayer.FluidSynth",
            "MidiPlayer.Droid",
            "MidiPlayer.Check",
            "MidiPlayer.Sample",
        };

        // The build output.
        static readonly string[] NOT_OWN_FOLDERS = { "bin", "obj" };

        // Resolve a directory by walking up from the test binary location.
        internal static string find_dir(string relative_path)
        {
            var dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 10; i++) {
                var candidate = Path.GetFullPath(Path.Combine(dir, relative_path));
                if (Directory.Exists(candidate) && Directory.EnumerateFiles(candidate, "*.csproj").Any()) return candidate;
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return "";
        }

        // True for a file that is written here: not build output.
        internal static bool is_own_file(string path)
        {
            var norm = path.Replace(Path.DirectorySeparatorChar, '/');
            foreach (var folder in NOT_OWN_FOLDERS) {
                if (norm.Contains("/" + folder + "/")) return false;
            }
            return true;
        }

        // All .cs files under the target roots that are written here.
        internal static IEnumerable<string> source_files()
        {
            foreach (var rel in TARGET_DIRS) {
                var root = find_dir(rel);
                if (root.Length == 0) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)) {
                    if (!is_own_file(path)) continue;
                    yield return path;
                }
            }
        }
    }
}
