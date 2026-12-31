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

namespace MidiPlayer.Midi {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// the names and the midi channels of the tracks of an smf file.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public class StandardMidiFile {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int HEAD_SIZE = 8; // the name of a part, and its length
        const int META = 0xFF;
        const int META_TRACK_NAME = 0x03;
        const int META_TEMPO = 0x51;
        const int FIRST_TEMPO = 500000; // the microseconds of a quarter till the song says it
        const int SYSTEM_EXCLUSIVE = 0xF0;
        const int SYSTEM_EXCLUSIVE_PART = 0xF7;
        const int NO_CHANNEL = -1;
        const int SHIFT_JIS = 932;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly List<(string name, int channel)> _track_list = new();
        readonly List<(int tick, int tempo)> _tempo_list = new();
        readonly int _division;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public StandardMidiFile(string file_path) : this(data: File.ReadAllBytes(path: file_path)) {
        }

        public StandardMidiFile(byte[] data) {
            if (data.Length < HEAD_SIZE || !isPart(data: data, offset: 0, name: "MThd")) { throw new FormatException("not a midi file."); }
            _division = data.Length >= HEAD_SIZE + 6 ? (short) (data[HEAD_SIZE + 4] << 8 | data[HEAD_SIZE + 5]) : 0;
            var offset = HEAD_SIZE + lengthAt(data: data, offset: 4);
            while (offset >= 0 && offset + HEAD_SIZE <= data.Length) {
                var begin = offset + HEAD_SIZE;
                var end = (int) Math.Min((long) begin + (uint) lengthAt(data: data, offset: offset + 4), data.Length);
                if (isPart(data: data, offset: offset, name: "MTrk")) {
                    var track = read(data: data.AsSpan(start: begin, length: end - begin));
                    if (track.channel != NO_CHANNEL) { _track_list.Add(track); }
                }
                offset = end;
            }
            _tempo_list.Sort((x, y) => x.tick.CompareTo(y.tick));
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // static Constructor

        static StandardMidiFile() {
            Encoding.RegisterProvider(provider: CodePagesEncodingProvider.Instance);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        /// <summary>
        /// the tracks that play, in the order of the file. a track with no message of a channel is left out.
        /// </summary>
        public IReadOnlyList<(string name, int channel)> TrackList {
            get => _track_list;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// the time from the beginning of the song to the tick.
        /// </summary>
        public double SecondsAt(int tick) {
            if (_division == 0) { return 0; }
            if (_division < 0) { return (double) tick / (-(_division >> 8) * (_division & 0xFF)); } // by the frames of a film, with no tempo
            var microseconds = 0.0;
            var (from, tempo) = (0, FIRST_TEMPO);
            for (var i = 0; i < _tempo_list.Count && _tempo_list[i].tick < tick; i++) {
                microseconds += (double) (_tempo_list[i].tick - from) * tempo / _division;
                (from, tempo) = _tempo_list[i];
            }
            return (microseconds + (double) (tick - from) * tempo / _division) / 1000000;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static bool isPart(byte[] data, int offset, string name) {
            return Encoding.ASCII.GetString(bytes: data, index: offset, count: name.Length) == name;
        }

        static int lengthAt(byte[] data, int offset) {
            return data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3];
        }

        static int numberAt(ReadOnlySpan<byte> data, ref int at) {
            var value = 0;
            for (var i = 0; i < 4 && at < data.Length; i++) {
                var part = data[at++];
                value = value << 7 | part & 0x7F;
                if (part < 0x80) { break; }
            }
            return value;
        }

        /// <summary>
        /// a name says nothing of its form: what is no true UTF-8 is read as Shift_JIS.
        /// </summary>
        static string textOf(ReadOnlySpan<byte> data) {
            try {
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes: data).TrimEnd('\0');
            } catch (DecoderFallbackException) {
                return Encoding.GetEncoding(codepage: SHIFT_JIS).GetString(bytes: data).TrimEnd('\0');
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        /// <summary>
        /// reads the name, the first channel and each tempo of a track. a track that is cut off gives what it has.
        /// </summary>
        (string name, int channel) read(ReadOnlySpan<byte> data) {
            string? name = null;
            var channel = NO_CHANNEL;
            int status;
            var running = 0; // some files leave the status out even after a name or a tempo
            var at = 0;
            var tick = 0;
            while (at < data.Length) {
                tick += numberAt(data: data, at: ref at);
                if (at >= data.Length) { break; }
                status = data[at] >= 0x80 ? data[at++] : running;
                if (status is >= 0x80 and < 0xF0) { running = status; }
                if (status is META or SYSTEM_EXCLUSIVE or SYSTEM_EXCLUSIVE_PART) {
                    var type = status == META && at < data.Length ? data[at++] : 0;
                    var size = Math.Min(numberAt(data: data, at: ref at), data.Length - at);
                    if (type == META_TRACK_NAME) { name ??= textOf(data: data.Slice(start: at, length: size)); }
                    if (type == META_TEMPO && size == 3) { _tempo_list.Add((tick, data[at] << 16 | data[at + 1] << 8 | data[at + 2])); }
                    at += size;
                } else if (status >= 0x80 && status < 0xF0) {
                    if (channel == NO_CHANNEL) { channel = status & 0x0F; }
                    at += (status & 0xE0) == 0xC0 ? 1 : 2; // a program and a pressure have one byte
                } else {
                    break; // not a midi event
                }
            }
            return (name ?? string.Empty, channel);
        }
    }
}
