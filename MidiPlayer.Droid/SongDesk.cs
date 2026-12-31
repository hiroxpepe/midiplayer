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
using MidiPlayer.FluidSynth;
using MidiPlayer.Midi;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// plays the songs of a folder one after another. it knows nothing of the phone.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class SongDesk {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly Synth _synth;
        readonly PlayList _songs = new();
        readonly string[] _names = new string[Synth.CHANNEL_COUNT];
        readonly bool[] _is_used = new bool[Synth.CHANNEL_COUNT];
        StandardMidiFile? _file;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public SongDesk(Synth synth) {
            _synth = synth;
            Array.Fill(_names, string.Empty);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public bool IsWanted { get; private set; }
        public string SongPath { get; private set; } = string.Empty;

        /// <summary>
        /// the name of the track on each channel; empty for a channel with no track.
        /// </summary>
        public IReadOnlyList<string> Names {
            get => _names;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// the song has a track on the channel, with a name or not.
        /// </summary>
        public bool IsUsed(int channel) {
            return _is_used[channel];
        }

        /// <summary>
        /// plays the song, and the others of its folder after it.
        /// </summary>
        public bool Play(string path) {
            _songs.Load(file_path: path);
            IsWanted = true;
            return Next();
        }

        /// <summary>
        /// goes on to the next song. one that can not be played is passed over; when none can, it stops.
        /// </summary>
        public bool Next() {
            if (!IsWanted) { return false; }
            for (var i = _songs.List.Length; i > 0; i--) {
                var path = _songs.Next;
                try {
                    var file = new StandardMidiFile(file_path: path);
                    if (path != SongPath) { _synth.Restore(); } // before its first note: another song begins as it says
                    if (!_synth.Play(path: path)) { continue; }
                    SongPath = path;
                    _file = file;
                    Array.Fill(_names, string.Empty);
                    Array.Clear(_is_used);
                    foreach (var (_, channel) in file.TrackList) { _is_used[channel] = true; }
                    foreach (var (name, channel) in file.TrackList) { _names[channel] = _names[channel].Length == 0 ? name : $"{_names[channel]}, {name}"; }
                    return true;
                } catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException) {
                    Log.Error(target: $"{path}: {ex.Message}");
                }
            }
            Stop();
            return false;
        }

        /// <summary>
        /// the time of the song from its beginning to the tick.
        /// </summary>
        public double SecondsAt(int tick) {
            return _file?.SecondsAt(tick: tick) ?? 0;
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
