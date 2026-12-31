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
using System.Text;

namespace MidiPlayer.Midi {
    /// <summary>
    /// the names and the midi channels of the tracks of an smf file.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public class StandardMidiFile {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int HEAD_SIZE = 8; // the name of a part, and its length
        const int META = 0xFF;
        const int META_TRACK_NAME = 0x03;
        const int SYSTEM_EXCLUSIVE = 0xF0;
        const int SYSTEM_EXCLUSIVE_PART = 0xF7;
        const int NO_CHANNEL = -1;
        const int SHIFT_JIS = 932;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        readonly List<(string name, int channel)> _track_list = new();

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // static Constructor

        static StandardMidiFile() {
            Encoding.RegisterProvider(provider: CodePagesEncodingProvider.Instance);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public StandardMidiFile(string file_path) : this(data: File.ReadAllBytes(path: file_path)) {
        }

        public StandardMidiFile(byte[] data) {
            if (data.Length < HEAD_SIZE || !isPart(data: data, offset: 0, name: "MThd")) { throw new FormatException("not a midi file."); }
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
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective] 

        /// <summary>
        /// the tracks that play, in the order of the file. a track with no message of a channel is left out.
        /// </summary>
        public IReadOnlyList<(string name, int channel)> TrackList {
            get => _track_list;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb, verb phrases]

        static bool isPart(byte[] data, int offset, string name) {
            return Encoding.ASCII.GetString(bytes: data, index: offset, count: name.Length) == name;
        }

        static int lengthAt(byte[] data, int offset) {
            return data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3];
        }

        /// <summary>
        /// reads a track till its name and its first channel are known. a track that is cut off gives what it has.
        /// </summary>
        static (string name, int channel) read(ReadOnlySpan<byte> data) {
            string? name = null;
            var channel = NO_CHANNEL;
            var status = 0;
            var at = 0;
            while (at < data.Length && (name is null || channel == NO_CHANNEL)) {
                numberAt(data: data, at: ref at); // the ticks before the event
                if (at >= data.Length) { break; }
                if (data[at] >= 0x80) { status = data[at++]; }
                if (status is META or SYSTEM_EXCLUSIVE or SYSTEM_EXCLUSIVE_PART) {
                    var type = status == META && at < data.Length ? data[at++] : 0;
                    var size = Math.Min(numberAt(data: data, at: ref at), data.Length - at);
                    if (type == META_TRACK_NAME) { name ??= textOf(data: data.Slice(start: at, length: size)); }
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
    }
}
