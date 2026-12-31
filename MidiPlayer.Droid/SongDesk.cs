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
using System.IO;

using MidiPlayer.Midi;

namespace MidiPlayer.Droid {
    /// <summary>
    /// plays the songs of a folder one after another. it knows nothing of the phone.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class SongDesk {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        readonly Synth _synth;

        readonly PlayList _playlist = new();

        readonly string[] _names = new string[Synth.CHANNEL_COUNT];

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public SongDesk(Synth synth) {
            _synth = synth;
            Array.Fill(_names, string.Empty);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective]

        public bool IsWanted { get; private set; }

        public string SongPath { get; private set; } = string.Empty;

        /// <summary>
        /// the name of the track on each channel; empty for a channel with no track.
        /// </summary>
        public IReadOnlyList<string> Names {
            get => _names;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb, verb phrases]

        /// <summary>
        /// plays the song, and the others of its folder after it.
        /// </summary>
        public bool Play(string path) {
            _playlist.Load(file_path: path);
            IsWanted = true;
            return Next();
        }

        /// <summary>
        /// goes on to the next song. one that can not be played is passed over; when none can, it stops.
        /// </summary>
        public bool Next() {
            if (!IsWanted) { return false; }
            for (var i = _playlist.List.Length; i > 0; i--) {
                var path = _playlist.Next;
                try {
                    var tracks = new StandardMidiFile(file_path: path).TrackList;
                    if (!_synth.Play(path: path)) { continue; }
                    SongPath = path;
                    Array.Fill(_names, string.Empty);
                    foreach (var (name, channel) in tracks) { _names[channel] = _names[channel].Length == 0 ? name : $"{_names[channel]}, {name}"; }
                    return true;
                } catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException) {
                    Log.Error($"{path}: {ex.Message}");
                }
            }
            Stop();
            return false;
        }

        public void Stop() {
            IsWanted = false;
            _synth.Stop();
        }

        /// <summary>
        /// to be called some times in a second: a song that came to its end is followed by the next one.
        /// </summary>
        public void Look() {
            if (IsWanted && _synth.IsEnded) { Next(); }
        }
    }
}
