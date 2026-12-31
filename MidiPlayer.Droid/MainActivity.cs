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
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Widget;
using MidiPlayer.FluidSynth;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// gives the screen what it wants of the phone. the files are read from the folder of the app, `SoundFont` and `MIDI`.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    [Activity(
        Label = "MidiPlayer",
        MainLauncher = true,
        Exported = true,
        LaunchMode = LaunchMode.SingleTask,
        ScreenOrientation = ScreenOrientation.Portrait,
        Theme = "@android:style/Theme.DeviceDefault.NoActionBar")]
    public class MainActivity : Activity, IPhone {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string TAG = "MidiPlayer";
        const int LOOK_MILLISECONDS = 50;
        const string STORE = "midiplayer";
        const string KEY_FONT = "sound_font";
        const string KEY_SONG = "song";

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        PlayScreen _screen = null!;
        ScreenView _view = null!;
        Handler _clock = null!;
        Runner _look = null!; // held, so nothing is made at each look
        string _song = string.Empty;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        // of the app and not of the screen: a song goes on when the screen is made again.
        static Synth? _synth;
        static SongDesk? _desk;
        static bool _is_busy; // a load runs

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public bool IsBusy {
            get => _is_busy;
        }
        public string Song {
            get => _song;
            set {
                if (_song == value) { return; }
                _song = value;
                keep(key: KEY_SONG, path: value);
            }
        }
        public string[] Songs {
            get => filesOf(folder: "MIDI", ".mid", ".midi");
        }
        public string[] SoundFonts {
            get => filesOf(folder: "SoundFont", ".sf2");
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        // a large one takes seconds, so the screen does not wait for it. a song goes on with the new sound.
        public async void OpenSoundFont(string path) {
            if (_is_busy) { return; }
            _is_busy = true;
            var is_good = await Task.Run(() => _synth!.OpenSoundFont(path: path));
            _is_busy = false;
            if (is_good) { keep(key: KEY_FONT, path: path); }
            Android.Util.Log.Info(TAG, $"sound font: {is_good} {_synth!.Voices.Count} voices {path}");
        }

        public void OnPlay(bool is_playing) {
            var service = new Intent(this, typeof(PlayService));
            if (is_playing) { StartForegroundService(service); } else { StopService(service); }
            Android.Util.Log.Info(TAG, $"play: {is_playing} {_desk!.SongPath}");
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // protected Methods [verb]

        protected override void OnCreate(Bundle? savedInstanceState) {
            base.OnCreate(savedInstanceState);
            Directory.CreateDirectory(folderOf(name: "SoundFont"));
            Directory.CreateDirectory(folderOf(name: "MIDI"));
            MidiPlayer.Log.Open(dir: folderOf(name: "logs"));
            if (_synth == null) {
                _synth = new Synth();
                _desk = new SongDesk(synth: _synth);
            }
            _song = _desk!.IsWanted ? _desk.SongPath : kept(key: KEY_SONG, files: Songs);
            _screen = new PlayScreen(synth: _synth, desk: _desk, phone: this);
            _view = new ScreenView(this, _screen);
            var root = new FrameLayout(this);
            root.SetBackgroundColor(Color.Rgb(30, 31, 33));
            root.SetFitsSystemWindows(true);
            root.AddView(_view);
            SetContentView(root);
            if (OperatingSystem.IsAndroidVersionAtLeast(33)) { RequestPermissions(new[] { Android.Manifest.Permission.PostNotifications }, 1); }
            var font = kept(key: KEY_FONT, files: SoundFonts);
            if (_synth.SoundFontPath.Length == 0 && font.Length > 0) { OpenSoundFont(path: font); }
            _clock = new Handler(Looper.MainLooper!);
            _look = new Runner(act: look);
            _clock.Post(_look);
        }

        protected override void OnDestroy() {
            _clock.RemoveCallbacksAndMessages(null);
            base.OnDestroy();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void look() {
            if (_screen.Look(now: SystemClock.UptimeMillis())) { _view.Invalidate(); }
            _clock.PostDelayed(_look, LOOK_MILLISECONDS);
        }

        string folderOf(string name) {
            return System.IO.Path.Combine(GetExternalFilesDir(null)!.AbsolutePath, name);
        }

        string[] filesOf(string folder, params string[] kinds) {
            var files = Array.FindAll(Directory.GetFiles(folderOf(name: folder)), x => Array.IndexOf(kinds, System.IO.Path.GetExtension(x).ToLowerInvariant()) >= 0);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files;
        }

        // the file of the last time, or the first one there is.
        string kept(string key, string[] files) {
            var path = GetSharedPreferences(STORE, FileCreationMode.Private)!.GetString(key, string.Empty) ?? string.Empty;
            return File.Exists(path) ? path : files.Length > 0 ? files[0] : string.Empty;
        }

        void keep(string key, string path) {
            var edit = GetSharedPreferences(STORE, FileCreationMode.Private)!.Edit()!;
            edit.PutString(key, path);
            edit.Apply();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        sealed class Runner : Java.Lang.Object, Java.Lang.IRunnable {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // Fields

            readonly Action _act;

            ///////////////////////////////////////////////////////////////////////////////////////////
            // Constructor

            internal Runner(Action act) {
                _act = act;
            }

            ///////////////////////////////////////////////////////////////////////////////////////////
            // public Methods [verb]

            public void Run() {
                _act();
            }
        }
    }
}
