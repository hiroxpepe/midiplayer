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

using System.IO;

namespace MidiPlayer {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// environment value for the application.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public class Env {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Properties [noun, adjective]

        public static string SoundFontDir {
            get => Config.Value.Synth.SoundFontDir;
            set => Config.Value.Synth.SoundFontDir = value;
        }
        public static string MidiFileDir {
            get => Config.Value.Synth.MidiFileDir;
            set => Config.Value.Synth.MidiFileDir = value;
        }
        public static string SoundFontDirForPhone {
            get {
                if (!ExistsSoundFont) {
                    return "Music";
                }
                return SoundFontDir.Replace("/storage/emulated/0/", string.Empty).Replace("/", "%2F");
            }
        }
        public static string MidiFileDirForPhone {
            get {
                if (!ExistsMidiFile) {
                    return "Music";
                }
                return MidiFileDir.Replace("/storage/emulated/0/", string.Empty).Replace("/", "%2F");
            }
        }
        public static string SoundFontName {
            get => Config.Value.Synth.SoundFontName;
            set => Config.Value.Synth.SoundFontName = value;
        }
        public static string MidiFileName {
            get => Config.Value.Synth.MidiFileName;
            set => Config.Value.Synth.MidiFileName = value;
        }
        public static string SoundFontPath {
            get => $"{SoundFontDir}/{SoundFontName}";
            set {
                SoundFontDir = value.ToDirectoryName();
                SoundFontName = value.ToFileName();
            }
        }
        public static string MidiFilePath {
            get => $"{MidiFileDir}/{MidiFileName}";
            set {
                MidiFileDir = value.ToDirectoryName();
                MidiFileName = value.ToFileName();
            }
        }
        public static bool ExistsSoundFont {
            get => File.Exists(SoundFontPath);
        }
        public static bool ExistsMidiFile {
            get => File.Exists(MidiFilePath);
        }
    }
}
