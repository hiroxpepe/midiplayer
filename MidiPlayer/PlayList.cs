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

namespace MidiPlayer {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// playlist for synth
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public class PlayList {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        List<string> _target_list = new();
        int _index;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public bool Ready {
            get => _target_list.Count != 0;
        }
        public string[] List {
            get => _target_list.ToArray();
        }

        /// <summary>
        /// gives the song of now, and goes on to the one after it. the first song comes after the last one.
        /// </summary>
        public string Next {
            get {
                if (_index >= _target_list.Count) {
                    _index = 0;
                }
                return _target_list[_index++];
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public void Add(string target) {
            _target_list.Add(target);
        }

        public void Clear() {
            _target_list.Clear();
            _index = 0;
        }

        /// <summary>
        /// takes all songs of the folder of the given one, by name. the given one is the first to come.
        /// </summary>
        public void Load(string file_path) {
            Clear();
            var list = new List<string>();
            foreach (var path in Directory.GetFiles(path: Path.GetDirectoryName(path: Path.GetFullPath(path: file_path))!)) {
                var extension = Path.GetExtension(path: path).ToLowerInvariant();
                if (extension is ".mid" or ".midi") { list.Add(path); }
            }
            list.Sort(comparer: StringComparer.OrdinalIgnoreCase);
            _target_list = list;
            _index = Math.Max(0, list.IndexOf(item: Path.GetFullPath(path: file_path)));
        }
    }
}
