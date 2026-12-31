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
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MidiPlayer {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// config file for for the application.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public class Config {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static JSON _json = null;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Properties [noun, adjective]

        public static App Value {
            get {
                if (_json is null) {
                    return null;
                }
                return _json.App;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal static Properties [noun, adjective]

        internal static bool Ready {
            get => !(_json is null);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Methods [verb]

        /// <summary>
        /// load the app_conf.json file.
        /// </summary>
        public static void Load() {
            if (File.Exists(ConfigPlace.FilePath)) {
                using var stream = new StreamReader(ConfigPlace.FilePath);
                _json = loadJSON(target: stream.ReadToEnd().ToMemoryStream());
                Log.Info(target: "Conf loaded.");
            } else {
                Synth synth = new();
                synth.SoundFontDir = "undefined";
                synth.MidiFileDir = "undefined";
                App app = new();
                app.PlayList = null;
                app.Synth = synth;
                _json = new();
                _json.App = app;
            }
        }

        /// <summary>
        /// save the app_conf.json file.
        /// </summary>
        public static void Save() {
            if (!Directory.Exists(ConfigPlace.FileDir)) {
                Directory.CreateDirectory(ConfigPlace.FileDir);
            }
            using var stream = new FileStream(ConfigPlace.FilePath, FileMode.Create, FileAccess.Write);
            saveJSON(target: stream);
            Log.Info(target: "Conf saved.");
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static JSON loadJSON(Stream target) {
            var form = new DataContractJsonSerializer(typeof(JSON));
            return (JSON) form.ReadObject(target);
        }

        static void saveJSON(Stream target) {
            using var writer = JsonReaderWriterFactory.CreateJsonWriter(target, Encoding.UTF8, true, true);
            var form = new DataContractJsonSerializer(typeof(JSON));
            form.WriteObject(writer, _json);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public inner Classes

        [DataContract]
        public class App {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // public Properties [noun, adjective]

            [DataMember(Name = "synth")]
            public Synth Synth {
                get; set;
            }
            [DataMember(Name = "play_list")]
            public string[] PlayList {
                get; set;
            }
        }

        [DataContract]
        public class Synth {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // public Properties [noun, adjective]

            [DataMember(Name = "sound_font_dir")]
            public string SoundFontDir {
                get; set;
            }
            [DataMember(Name = "midi_file_dir")]
            public string MidiFileDir {
                get; set;
            }
            [DataMember(Name = "sound_font_name")]
            public string SoundFontName {
                get; set;
            }
            [DataMember(Name = "midi_file_name")]
            public string MidiFileName {
                get; set;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        class ConfigPlace {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // Const [nouns]

            const string WIN64_PATH = "conf\\app_conf.json";
            const string ANDROID_PATH = "storage/emulated/0/Android/data/com.meowtoon.midiplayer/files/app_conf.json";

            ///////////////////////////////////////////////////////////////////////////////////////////
            // public static Properties [noun, adjective]

            public static string FilePath {
                get {
                    var system = Environment.OSVersion;
                    if (system.Platform == PlatformID.Win32NT) {
                        return WIN64_PATH;
                    } else if (system.Platform == PlatformID.Unix) {
                        return ANDROID_PATH;
                    }
                    return string.Empty;
                }
            }
            public static string FileDir {
                get {
                    var system = Environment.OSVersion;
                    if (system.Platform == PlatformID.Win32NT) {
                        return WIN64_PATH.Replace("\\app_conf.json", string.Empty);
                    } else if (system.Platform == PlatformID.Unix) {
                        return ANDROID_PATH.Replace("/app_conf.json", string.Empty);
                    }
                    return string.Empty;
                }
            }
        }

        [DataContract]
        class JSON {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // public Properties [noun, adjective]

            [DataMember(Name = "app")]
            public App App {
                get; set;
            }
        }
    }
}
