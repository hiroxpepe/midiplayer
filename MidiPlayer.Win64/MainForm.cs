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
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

using MidiPlayer.Midi;

using MidiPlayer.FluidSynth;
namespace MidiPlayer.Win64 {
    /// <summary>
    /// the main window. it asks the synth for what it shows, some times in a second.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public partial class MainForm : Form {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int LOOK_MILLISECONDS = 50;

        const string SOUND_FILTER = "sound font (*.sf2)|*.sf2|all files|*.*";

        const string SONG_FILTER = "midi file (*.mid;*.midi)|*.mid;*.midi|all files|*.*";

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        readonly Synth _synth = new();

        readonly PlayList _playlist = new();

        readonly Timer _timer = new() { Interval = LOOK_MILLISECONDS };

        IReadOnlyList<(string name, int channel)> _track_list = Array.Empty<(string name, int channel)>();

        string _midi_file_path = string.Empty;

        bool _is_wanted; // START was pressed, and STOP was not since

        bool _is_busy; // a load runs

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public MainForm() {
            InitializeComponent();
            DoubleBuffered = true;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // EventHandler

        async void MainForm_Load(object sender, EventArgs e) {
            Config.Load();
            initializeControl();
            _timer.Tick += timer_Tick;
            _timer.Start();

            // load previous setting.
            if (Env.ExistsMidiFile) {
                _midi_file_path = Env.MidiFilePath;
                _playlist.Load(file_path: _midi_file_path);
            }
            if (Env.ExistsSoundFont) { await openSoundFont(path: Env.SoundFontPath); }
            showTitle();
        }

        /// <summary>
        /// a song that plays goes on with the new sound font.
        /// </summary>
        async void buttonLoadSoundFont_Click(object sender, EventArgs e) {
            if (_is_busy || choose(filter: SOUND_FILTER, dir: Env.SoundFontDir) is not { } path) { return; }
            if (!await openSoundFont(path: path)) {
                MessageBox.Show(owner: this, text: $"This file can not be used as a sound font.\n{path}");
                return;
            }
            Env.SoundFontPath = path;
            Config.Save();
        }

        /// <summary>
        /// the songs of the same folder come after the chosen one.
        /// </summary>
        void buttonLoadMidiFile_Click(object sender, EventArgs e) {
            if (_is_busy || choose(filter: SONG_FILTER, dir: Env.MidiFileDir) is not { } path) { return; }
            _midi_file_path = path;
            _playlist.Load(file_path: path);
            Env.MidiFilePath = path;
            Config.Save();
            if (_is_wanted) { playNext(); } else { showTitle(); }
        }

        void buttonStart_Click(object sender, EventArgs e) {
            if (_is_busy || _is_wanted || !_playlist.Ready) { return; }
            _is_wanted = true;
            playNext();
        }

        void buttonStop_Click(object sender, EventArgs e) {
            if (_is_busy) { return; }
            _is_wanted = false;
            _synth.Stop();
            if (_midi_file_path.HasValue()) { _playlist.Load(file_path: _midi_file_path); } // START begins with the song of now
        }

        void timer_Tick(object? sender, EventArgs e) {
            showTracks();
            if (_is_wanted && !_is_busy && _synth.IsEnded) { playNext(); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e) {
            _timer.Stop();
            _synth.Dispose();
            base.OnFormClosed(e);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        string? choose(string filter, string dir) {
            _openfiledialog.Filter = filter;
            _openfiledialog.FileName = string.Empty;
            if (Directory.Exists(path: dir)) { _openfiledialog.InitialDirectory = dir; }
            return _openfiledialog.ShowDialog(owner: this) == DialogResult.OK ? Path.GetFullPath(path: _openfiledialog.FileName) : null;
        }

        // a large one takes seconds, so the window does not wait for it.
        async Task<bool> openSoundFont(string path) {
            _is_busy = true;
            Text = $"MidiPlayer: loading {path.ToFileName()}";
            try {
                return await Task.Run(() => _synth.OpenSoundFont(path: path));
            } finally {
                _is_busy = false;
                showTitle();
            }
        }

        // a song that can not be played is passed over. when none can, it stops.
        void playNext() {
            for (var i = _playlist.List.Length; i > 0; i--) {
                var path = _playlist.Next;
                try {
                    if (!_synth.Play(path: path)) { continue; }
                    _midi_file_path = path;
                    _track_list = new StandardMidiFile(file_path: path).TrackList;
                    makeRows();
                    showTitle();
                    return;
                } catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException) {
                    Log.Error($"{path}: {ex.Message}");
                }
            }
            _is_wanted = false;
            _synth.Stop();
        }

        void showTitle() {
            Text = $"MidiPlayer: {_midi_file_path.ToFileName()} {_synth.SoundFontPath.ToFileName()}";
        }

        void makeRows() {
            _listview.BeginUpdate();
            _listview.Items.Clear();
            foreach (var (name, channel) in _track_list) {
                _listview.Items.Add(new ListViewItem(new[] { "  ●", name, "--", (channel + 1).ToString(), "--", "--" }) { UseItemStyleForSubItems = false });
            }
            _listview.EndUpdate();
        }

        // only what is not the same as before is written.
        void showTracks() {
            for (var i = 0; i < _listview.Items.Count; i++) {
                var channel = _track_list[i].channel;
                var row = _listview.Items[i].SubItems;
                var color = _synth.IsSounding(channel: channel) ? Color.Lime : Color.Black;
                if (row[0].ForeColor != color) { row[0].ForeColor = color; }
                var voice = _synth.VoiceOf(channel: channel);
                if (row[2].Text == voice) { continue; }
                row[2].Text = voice;
                row[4].Text = _synth.BankOf(channel: channel).ToString();
                row[5].Text = _synth.ProgramOf(channel: channel).ToString();
            }
        }

        /// <summary>
        /// initialize UI control.
        /// </summary>
        void initializeControl() {
            _listview.FullRowSelect = true;
            _listview.GridLines = true;
            _listview.Sorting = SortOrder.None; // do not sort automatically.
            _listview.View = View.Details;
            foreach (var (text, width) in new[] { ("On", 35), ("Name", 115), ("Voice", 115), ("Chan", 45), ("Bank", 45), ("Prog", 45) }) {
                _listview.Columns.Add(text: text, width: width);
            }
        }
    }
}
