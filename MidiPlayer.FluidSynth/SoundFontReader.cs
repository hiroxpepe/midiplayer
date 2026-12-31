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
using System.Runtime.InteropServices;
using static MidiPlayer.FluidSynth.FluidLibrary;

namespace MidiPlayer.FluidSynth {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // Classes

    /// <summary>
    /// reads a sound font for the library, which can not open a file with each name: on Windows a name in Japanese is
    /// one it does not find. so the library is given a name that says nothing, and the file is opened here. it is
    /// opened to be read alone.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    internal sealed class SoundFontReader {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string NAME = "sound_font";
        const int HEAD_SIZE = 12;
        const int PART_SIZE = 65536;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        // held here, since the library alone holds no object
        readonly sfloader_open_t _open;
        readonly sfloader_read_t _read;
        readonly sfloader_seek_t _seek;
        readonly sfloader_tell_t _tell;
        readonly sfloader_close_t _close;
        readonly byte[] _part = new byte[PART_SIZE];
        readonly IntPtr _synth;
        FileStream? _file;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly IntPtr HANDLE = new(1); // one file is open at a time

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        /// <summary>
        /// the synth takes the loader, and frees it at its own end.
        /// </summary>
        internal SoundFontReader(IntPtr setting, IntPtr synth) {
            _synth = synth;
            _open = name => _file is null ? IntPtr.Zero : HANDLE;
            _read = read;
            _seek = seek;
            _tell = handle => _file?.Position ?? FLUID_FAILED;
            _close = handle => FLUID_OK; // the file is closed by Load
            var loader = new_fluid_defsfloader(settings: setting);
            if (fluid_sfloader_set_callbacks(loader: loader, open: _open, read: _read, seek: _seek, tell: _tell, close: _close) != FLUID_OK) { throw new InvalidOperationException("FluidSynth takes no reader."); }
            fluid_synth_add_sfloader(synth: synth, loader: loader);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal Methods [verb]

        /// <summary>
        /// gives the id of the sound font, or FLUID_FAILED.
        /// </summary>
        internal int Load(string path) {
            try {
                using var file = new FileStream(path: path, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.Read);
                var head = new byte[HEAD_SIZE];
                if (file.Read(buffer: head, offset: 0, count: HEAD_SIZE) < HEAD_SIZE || !isText(data: head, offset: 0, text: "RIFF") || !isText(data: head, offset: 8, text: "sfbk")) {
                    Log.Error(target: $"not a sound font: {path}");
                    return FLUID_FAILED;
                }
                file.Position = 0;
                _file = file;
                var id = fluid_synth_sfload(synth: _synth, path: NAME, reset_presets: true);
                if (id == FLUID_FAILED) { Log.Error(target: $"failed to load the sound font: {path}"); }
                return id;
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                Log.Error(target: $"failed to open the sound font: {path}: {ex.Message}");
                return FLUID_FAILED;
            } finally {
                _file = null;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static bool isText(byte[] data, int offset, string text) {
            for (var i = 0; i < text.Length; i++) {
                if (data[offset + i] != text[i]) { return false; }
            }
            return true;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        // the library calls these: a fault here must not go through it.
        int read(IntPtr buffer, int count, IntPtr handle) {
            try {
                for (var at = 0; at < count;) {
                    var many = _file!.Read(buffer: _part, offset: 0, count: Math.Min(count - at, PART_SIZE));
                    if (many == 0) { return FLUID_FAILED; }
                    Marshal.Copy(source: _part, startIndex: 0, destination: buffer + at, length: many);
                    at += many;
                }
                return FLUID_OK;
            } catch (Exception ex) {
                Log.Error(target: $"failed to read the sound font: {ex.Message}");
                return FLUID_FAILED;
            }
        }

        int seek(IntPtr handle, int offset, int origin) {
            try {
                _file!.Seek(offset: offset, origin: (SeekOrigin) origin); // the numbers are the same in C
                return FLUID_OK;
            } catch (Exception ex) {
                Log.Error(target: $"failed to read the sound font: {ex.Message}");
                return FLUID_FAILED;
            }
        }
    }
}
