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
using System.IO.Compression;
using System.Text;

namespace MidiPlayer.Sample {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// a picture of the screen of a phone: PNG, 8 bits for each color. it is read, cut and written with no other library.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class Picture {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int HEAD_SIZE = 8;
        const int COLORS = 3; // what is written: a screen has nothing to see through

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly byte[] _points; // from the top left, three bytes for each

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public Picture(int width, int height, byte[] points) {
            Width = width;
            Height = height;
            _points = points;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public int Width { get; }
        public int Height { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Methods [verb]

        public static Picture From(byte[] file) {
            var (width, height, colors) = (0, 0, 0);
            var packed = new MemoryStream();
            for (var at = HEAD_SIZE; at + 8 <= file.Length;) {
                var size = numberAt(data: file, at: at);
                var name = Encoding.ASCII.GetString(bytes: file, index: at + 4, count: 4);
                if (name == "IHDR") {
                    (width, height) = (numberAt(data: file, at: at + 8), numberAt(data: file, at: at + 12));
                    colors = (file[at + 16], file[at + 17], file[at + 20]) switch { (8, 6, 0) => 4, (8, 2, 0) => 3, _ => throw new FormatException(message: "another form of PNG.") };
                }
                if (name == "IDAT") { packed.Write(buffer: file, offset: at + 8, count: size); }
                at += size + 12;
            }
            packed.Position = 0;
            using var open = new ZLibStream(stream: packed, mode: CompressionMode.Decompress);
            var (points, row, before) = (new byte[width * height * COLORS], new byte[width * colors], new byte[width * colors]);
            for (var y = 0; y < height; y++) {
                var way = open.ReadByte();
                open.ReadExactly(buffer: row);
                for (var i = 0; i < row.Length; i++) {
                    var (left, up, corner) = (i < colors ? 0 : row[i - colors], (int) before[i], i < colors ? 0 : before[i - colors]);
                    row[i] += (byte) (way switch { 1 => left, 2 => up, 3 => (left + up) / 2, 4 => nearest(left: left, up: up, corner: corner), _ => 0 });
                }
                for (var x = 0; x < width; x++) { Array.Copy(sourceArray: row, sourceIndex: x * colors, destinationArray: points, destinationIndex: (y * width + x) * COLORS, length: COLORS); }
                (row, before) = (before, row);
            }
            return new Picture(width: width, height: height, points: points);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// the color of a point, 0xRRGGBB.
        /// </summary>
        public int ColorAt(int x, int y) {
            var at = (y * Width + x) * COLORS;
            return _points[at] << 16 | _points[at + 1] << 8 | _points[at + 2];
        }

        /// <summary>
        /// the rows from the given one, and nothing over or under them.
        /// </summary>
        public Picture Cut(int top, int height) {
            return new Picture(width: Width, height: height, points: _points[(top * Width * COLORS)..((top + height) * Width * COLORS)]);
        }

        public byte[] ToFile() {
            var file = new MemoryStream();
            file.Write(buffer: new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            var head = new byte[13];
            setNumber(data: head, at: 0, value: Width);
            setNumber(data: head, at: 4, value: Height);
            (head[8], head[9]) = (8, 2);
            write(file: file, name: "IHDR", data: head);
            var packed = new MemoryStream();
            using (var close = new ZLibStream(stream: packed, compressionLevel: CompressionLevel.SmallestSize, leaveOpen: true)) {
                var row = new byte[Width * COLORS + 1];
                row[0] = 2; // each point as the way from the one over it: most rows of a screen are the same as the last one
                for (var y = 0; y < Height; y++) {
                    for (var i = 0; i < row.Length - 1; i++) { row[i + 1] = (byte) (_points[y * Width * COLORS + i] - (y == 0 ? 0 : _points[(y - 1) * Width * COLORS + i])); }
                    close.Write(buffer: row);
                }
            }
            write(file: file, name: "IDAT", data: packed.ToArray());
            write(file: file, name: "IEND", data: Array.Empty<byte>());
            return file.ToArray();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static int nearest(int left, int up, int corner) {
            var (a_left, a_up, a_corner) = (Math.Abs(value: up - corner), Math.Abs(value: left - corner), Math.Abs(value: left + up - corner * 2));
            return a_left <= a_up && a_left <= a_corner ? left : a_up <= a_corner ? up : corner;
        }

        static int numberAt(byte[] data, int at) => data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];

        static void setNumber(byte[] data, int at, int value) {
            for (var i = 0; i < 4; i++) { data[at + i] = (byte) (value >> 24 - i * 8); }
        }

        static void write(Stream file, string name, byte[] data) {
            var part = new byte[data.Length + 12];
            setNumber(data: part, at: 0, value: data.Length);
            Encoding.ASCII.GetBytes(s: name).CopyTo(array: part, index: 4);
            data.CopyTo(array: part, index: 8);
            var check = 0xFFFFFFFFu;
            for (var i = 4; i < part.Length - 4; i++) {
                check ^= part[i];
                for (var bit = 0; bit < 8; bit++) { check = (check & 1) != 0 ? check >> 1 ^ 0xEDB88320u : check >> 1; }
            }
            setNumber(data: part, at: part.Length - 4, value: (int) ~check);
            file.Write(buffer: part);
        }
    }
}
