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
using System.IO;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace MidiPlayer.Droid {
    /// <summary>
    /// the only screen: the song and the sound font at the top, the keys, and the 16 channels. the files are read from
    /// the folder of the app, `SoundFont` and `MIDI`.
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
    public class MainActivity : Activity {

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string TAG = "MidiPlayer";
        const int LOOK_MILLISECONDS = 50;
        const string STORE = "midiplayer";
        const string KEY_FONT = "sound_font";
        const string KEY_SONG = "song";

        static readonly Color GROUND = Color.Rgb(24, 26, 30);
        static readonly Color GLASS = Color.Rgb(198, 214, 160);
        static readonly Color INK = Color.Rgb(30, 40, 24);
        static readonly Color TEXT = Color.Rgb(220, 224, 230);
        static readonly Color QUIET = Color.Rgb(110, 116, 126);
        static readonly Color LAMP_ON = Color.Rgb(90, 230, 110);
        static readonly Color LAMP_OFF = Color.Rgb(58, 64, 70);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // static Fields [nouns, noun phrases]

        // of the app and not of the screen: a song goes on when the screen is made again.
        static Synth? _synth;

        static SongDesk? _desk;

        static bool _is_busy; // a load runs

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        readonly TextView[] _lamps = new TextView[Synth.CHANNEL_COUNT];

        readonly TextView[] _names = new TextView[Synth.CHANNEL_COUNT];

        readonly TextView[] _voices = new TextView[Synth.CHANNEL_COUNT];

        readonly bool[] _is_lit = new bool[Synth.CHANNEL_COUNT];

        readonly string[] _shown = new string[Synth.CHANNEL_COUNT];

        TextView _song_text = null!;

        TextView _font_text = null!;

        Button _play_key = null!;

        ProgressBar _place = null!;

        Handler _clock = null!;

        string _song = string.Empty;

        string _shown_song = string.Empty;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // protected Methods [verb, verb phrases]

        protected override void OnCreate(Bundle? savedInstanceState) {
            base.OnCreate(savedInstanceState);
            Directory.CreateDirectory(folderOf("SoundFont"));
            Directory.CreateDirectory(folderOf("MIDI"));
            MidiPlayer.Log.Open(folderOf("logs"));
            if (_synth == null) {
                _synth = new Synth();
                _desk = new SongDesk(_synth);
            }
            buildScreen();
            if (OperatingSystem.IsAndroidVersionAtLeast(33)) { RequestPermissions(new[] { Android.Manifest.Permission.PostNotifications }, 1); }
            _clock = new Handler(Looper.MainLooper!);
            _clock.Post(look);
            _song = _desk!.IsWanted ? _desk.SongPath : kept(KEY_SONG, "MIDI");
            var font = kept(KEY_FONT, "SoundFont");
            if (_synth.SoundFontPath.Length == 0 && font.Length > 0) { openFont(font); }
            showTexts();
        }

        protected override void OnDestroy() {
            _clock.RemoveCallbacksAndMessages(null);
            base.OnDestroy();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        string folderOf(string name) {
            return System.IO.Path.Combine(GetExternalFilesDir(null)!.AbsolutePath, name);
        }

        string[] filesOf(string folder, params string[] kinds) {
            var files = Array.FindAll(Directory.GetFiles(folderOf(folder)), x => Array.IndexOf(kinds, System.IO.Path.GetExtension(x).ToLowerInvariant()) >= 0);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files;
        }

        // the file of the last time, or the first one there is.
        string kept(string key, string folder) {
            var path = GetSharedPreferences(STORE, FileCreationMode.Private)!.GetString(key, string.Empty) ?? string.Empty;
            if (File.Exists(path)) { return path; }
            var files = folder == "MIDI" ? filesOf(folder, ".mid", ".midi") : filesOf(folder, ".sf2");
            return files.Length > 0 ? files[0] : string.Empty;
        }

        void keep(string key, string path) {
            var edit = GetSharedPreferences(STORE, FileCreationMode.Private)!.Edit()!;
            edit.PutString(key, path);
            edit.Apply();
        }

        void buildScreen() {
            var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
            root.SetBackgroundColor(GROUND);
            root.SetFitsSystemWindows(true);
            root.SetPadding(px(12), px(12), px(12), px(12));

            var glass = new LinearLayout(this) { Orientation = Orientation.Vertical };
            glass.SetBackgroundColor(GLASS);
            glass.SetPadding(px(12), px(10), px(12), px(10));
            _song_text = textOf(20, INK);
            _font_text = textOf(14, INK);
            _place = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000 };
            glass.AddView(_song_text);
            glass.AddView(_font_text);
            glass.AddView(_place);
            root.AddView(glass);

            var keys = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            _play_key = keyOf("PLAY", onPlay);
            foreach (var key in new[] { keyOf("SOUND", onSound), keyOf("SONG", onSong), _play_key, keyOf("NEXT", onNext) }) {
                keys.AddView(key, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            }
            root.AddView(keys);

            var rows = new LinearLayout(this) { Orientation = Orientation.Vertical };
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetPadding(0, px(5), 0, px(5));
                _lamps[i] = textOf(16, LAMP_OFF);
                _lamps[i].Text = "●";
                var number = textOf(14, QUIET);
                number.Text = (i + 1).ToString();
                _names[i] = textOf(14, TEXT);
                _voices[i] = textOf(14, TEXT);
                _shown[i] = string.Empty;
                row.AddView(_lamps[i], new LinearLayout.LayoutParams(px(26), ViewGroup.LayoutParams.WrapContent));
                row.AddView(number, new LinearLayout.LayoutParams(px(28), ViewGroup.LayoutParams.WrapContent));
                row.AddView(_names[i], new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
                row.AddView(_voices[i], new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
                rows.AddView(row);
            }
            var scroll = new ScrollView(this);
            scroll.AddView(rows);
            root.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
            SetContentView(root);
        }

        int px(int dp) {
            return (int) (dp * Resources!.DisplayMetrics!.Density + 0.5f);
        }

        TextView textOf(int size, Color color) {
            var text = new TextView(this) { TextSize = size };
            text.SetTextColor(color);
            text.SetSingleLine(true);
            return text;
        }

        Button keyOf(string name, Action act) {
            var key = new Button(this) { Text = name };
            key.Click += (_, _) => act();
            return key;
        }

        void onSound() {
            choose("SOUND", filesOf("SoundFont", ".sf2"), openFont);
        }

        void onSong() {
            choose("SONG", filesOf("MIDI", ".mid", ".midi"), path => {
                _song = path;
                keep(KEY_SONG, path);
                play();
            });
        }

        void onPlay() {
            if (_is_busy) { return; }
            if (_desk!.IsWanted) {
                _desk.Stop();
                StopService(new Intent(this, typeof(PlayService)));
                showTexts();
                return;
            }
            play();
        }

        void onNext() {
            if (_is_busy || !_desk!.IsWanted) { return; }
            _desk.Next();
        }

        void play() {
            if (_is_busy || _song.Length == 0) { return; }
            if (_desk!.Play(_song)) { StartForegroundService(new Intent(this, typeof(PlayService))); }
            Android.Util.Log.Info(TAG, $"play: {_desk.IsWanted} {_desk.SongPath}");
            showTexts();
        }

        void choose(string title, string[] files, Action<string> act) {
            if (_is_busy) { return; }
            var names = Array.ConvertAll(files, x => System.IO.Path.GetFileName(x));
            var dialog = new AlertDialog.Builder(this);
            dialog.SetTitle(files.Length > 0 ? title : $"{title}: no file in the folder of the app");
            dialog.SetItems(names, (_, e) => act(files[e.Which]));
            dialog.Show();
        }

        // a large one takes seconds, so the screen does not wait for it. a song goes on with the new sound.
        async void openFont(string path) {
            if (_is_busy) { return; }
            _is_busy = true;
            _font_text.Text = $"loading {System.IO.Path.GetFileName(path)}";
            var is_good = await Task.Run(() => _synth!.OpenSoundFont(path));
            _is_busy = false;
            if (is_good) { keep(KEY_FONT, path); }
            Android.Util.Log.Info(TAG, $"sound font: {is_good} {path}");
            showTexts();
        }

        void showTexts() {
            _song_text.Text = _song.Length > 0 ? System.IO.Path.GetFileNameWithoutExtension(_song) : "no song";
            _font_text.Text = _synth!.SoundFontPath.Length > 0 ? System.IO.Path.GetFileName(_synth.SoundFontPath) : "no sound font";
            _play_key.Text = _desk!.IsWanted ? "STOP" : "PLAY";
            _shown_song = _desk.SongPath;
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { _names[i].Text = _desk.Names[i]; }
        }

        // only what is not the same as before is written.
        void look() {
            if (!_is_busy) {
                _desk!.Look();
                if (_desk.SongPath != _shown_song) {
                    _song = _desk.SongPath;
                    showTexts();
                }
                var all = _synth!.TotalTicks;
                var place = all > 0 ? (int) (_synth.Tick * 1000L / all) : 0;
                if (_place.Progress != place) { _place.Progress = place; }
            }
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                var is_lit = _synth!.IsSounding(i);
                if (_is_lit[i] != is_lit) {
                    _is_lit[i] = is_lit;
                    _lamps[i].SetTextColor(is_lit ? LAMP_ON : LAMP_OFF);
                }
                var voice = _desk!.IsWanted && _desk.Names[i].Length > 0 ? _synth.VoiceOf(i) : string.Empty;
                if (_shown[i] != voice) {
                    _shown[i] = voice;
                    _voices[i].Text = voice;
                }
            }
            _clock.PostDelayed(look, LOOK_MILLISECONDS);
        }
    }
}
