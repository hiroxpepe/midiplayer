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

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Interfaces

    /// <summary>
    /// what the phone does for the screen.
    /// </summary>
    public interface IPhone {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, adjective]

        /// <summary>
        /// a sound font is on its way: no key works till it is there.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// the song that PLAY plays.
        /// </summary>
        string Song { get; set; }

        string[] Songs { get; }
        string[] SoundFonts { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void OpenSoundFont(string path);

        /// <summary>
        /// called when a song began, or all stopped.
        /// </summary>
        void OnPlay(bool is_playing);
    }

    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// the only screen: the keys, the orange glass, and the 16 channels with a mute and a voice for each. it knows nothing of
    /// Android. while a song plays and no key is pressed, nothing is made on the heap.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class PlayScreen {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const float SIDE = 14;
        const float INSIDE = WIDTH - SIDE * 2;
        const float GAP = 10;
        const float QUARTER = (INSIDE - GAP * 3) / 4;
        const float MIDDLE_TOP = 230;
        const float FOOT = 56; // the height of the lowest keys
        const float SLIP = 8; // a finger that goes no further than this did not move
        const float LEVEL_X = 253, LEVEL_WIDTH = 54, LEVEL_HEIGHT = 12;
        const float BAR_X = 26, BAR_Y = 192, BAR_WIDTH = 338, BAR_HEIGHT = 10;
        const int NOTHING = -1;
        const long SAY_MILLISECONDS = 2500;
        const float FALL = 0.82f; // of a level, from one look to the next
        const float HELD = 0.25f; // the level of a note that is held
        const uint GROUND = 0xFF1E1F21, PAPER = 0xFFECECE6, QUIET = 0xFF8D9093, DIM = 0xFF55585B, BLACK = 0xFF000000;
        const uint ORANGE = 0xFFFFAB3D, INK = 0xFF2A1200, RED = 0xFFC9261B, PLAY_RED = 0xFF8F1D16, GREEN = 0xFF46D35A;
        const uint KEY = 0xFF47494C, KEY_ON = 0xFF75777A, KEY_EDGE = 0xFF75777A, KEY_RESET = 0xFF606265, KEY_OFF = 0xFF2B2D2F;
        const uint LIST = 0xFF131415, LIST_ON = 0xFF3A3C3F, LAMP_ON = 0xFFFF3B2F, LAMP_OFF = 0xFF3A0F0C;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        public const float WIDTH = 390;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly Synth _synth;
        readonly SongDesk _desk;
        readonly IPhone _phone;
        readonly List<Key> _keys = new(); // of the page of now
        readonly LongText _head = new(face: Face.Glass, size: 14, room: 236);
        readonly LongText _large = new(face: Face.Glass, size: 25, room: BAR_WIDTH);
        readonly LongText _small = new(face: Face.Glass, size: 16, room: BAR_WIDTH);
        readonly LongText _title = new(face: Face.Key, size: 19, room: 178); // of the voices
        readonly LongText[] _names = new LongText[Synth.CHANNEL_COUNT];
        readonly float[] _levels = new float[Synth.CHANNEL_COUNT];
        string[] _files = Array.Empty<string>(); // of the list of songs or sound fonts
        string[] _times = { string.Empty }; // the text of each second of the song
        List<VoiceFamily> _families = new();
        int _family;
        int _channel; // whose voices are seen
        Page _page;
        float _height = 844;
        float _roll; // how far the list is pushed up
        float _roll_end;
        float _finger_y, _finger_roll;
        int _finger = NOTHING; // the one that pushes the list
        Key? _touched; // that acts when the finger goes up
        Key? _pressed; // to be seen as pressed
        string _said = string.Empty;
        long _said_till;
        string _last_song_name = string.Empty;
        long _said_from;
        string _last_font = string.Empty, _last_head_song = string.Empty, _last_head = string.Empty;
        string _last_small = string.Empty;
        int _last_mutes = NOTHING, _last_voices = NOTHING;
        long _now;
        string _shown_song = string.Empty;
        int _shown_ticks;
        int _shown_second;
        int _shown_bar;
        bool _is_shown_busy;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly string[] NUMBERS = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15", "16" };

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public PlayScreen(Synth synth, SongDesk desk, IPhone phone) {
            _synth = synth;
            _desk = desk;
            _phone = phone;
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { _names[i] = new LongText(face: Face.Key, size: 14, room: 72); }
            build();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Enums [noun]

        enum Page { Tracks, Songs, Sounds, Voices }

        enum Act { None, Songs, Sounds, Stop, Play, Next, Reset, Mute, Voice, Close, Back, Forward, Song, Sound, Pick }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        /// <summary>
        /// what DrawStill draws is another picture than before.
        /// </summary>
        public bool IsStillOld { get; private set; } = true;

        /// <summary>
        /// a text goes by, so each frame is another one.
        /// </summary>
        public bool IsMoving { get; private set; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public void SetHeight(float height) {
            if (_height == height) { return; }
            _height = height;
            build();
        }

        /// <summary>
        /// to be called some times in a second, seen or not: the next song comes by it. says if the screen is to be drawn.
        /// </summary>
        public bool Look(long now) {
            _now = now;
            if (!_phone.IsBusy) { _desk.Look(); }
            if (_phone.IsBusy != _is_shown_busy) {
                _is_shown_busy = _phone.IsBusy;
                if (!_is_shown_busy) { build(); }
                IsStillOld = true;
            }
            if (_desk.SongPath != _shown_song) { showSong(); }
            var is_new = lookTime();
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                var level = _synth.IsMuted(channel: i) ? 0 : Math.Max(Math.Max(_levels[i] * FALL, _synth.TakeHit(channel: i) / 127f), _synth.IsSounding(channel: i) ? HELD : 0);
                if (level < 0.02f) { level = 0; }
                is_new |= level != _levels[i];
                _levels[i] = level;
            }
            Step(now: now);
            return is_new || IsStillOld || IsMoving;
        }

        /// <summary>
        /// to be called before each frame: the texts begin to go by, and stop.
        /// </summary>
        public void Step(long now) {
            _now = now;
            showGlass();
            IsMoving = false;
            step(text: _head);
            step(text: _large);
            step(text: _small);
            if (_page == Page.Voices) { step(text: _title); }
            if (_page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { step(text: _names[i]); }
            }
            for (var i = 0; i < _keys.Count; i++) {
                if (_keys[i].Long is not LongText text) { continue; }
                if (_keys[i].Act == Act.Voice) { IsStillOld |= text.Set(text: voiceTextOf(channel: _keys[i].Number), now: now); }
                step(text: text);
            }
        }

        public void Press(int finger, float x, float y) {
            if (_phone.IsBusy) { return; }
            var key = keyAt(x: x, y: y);
            if (_roll_end > 0 && y >= listTop() && y < middleEnd()) {
                (_finger, _finger_y, _finger_roll, _touched) = (finger, y, _roll, key);
                IsStillOld = true;
                return;
            }
            if (key is null) { return; }
            _pressed = key;
            IsStillOld = true;
            act(key: key);
        }

        public void Move(int finger, float y) {
            if (finger != _finger) { return; }
            if (Math.Abs(y - _finger_y) > SLIP) { _touched = null; }
            if (_touched != null) { return; }
            _roll = Math.Clamp(_finger_roll + _finger_y - y, 0, _roll_end);
            IsStillOld = true;
        }

        public void Release(int finger) {
            _pressed = null;
            IsStillOld = true;
            if (finger != _finger) { return; }
            var key = _touched;
            _finger = NOTHING;
            _touched = null;
            if (key != null && !_phone.IsBusy) { act(key: key); }
        }

        /// <summary>
        /// the phone took the fingers away: nothing is done.
        /// </summary>
        public void Cancel() {
            _pressed = _touched = null;
            _finger = NOTHING;
            IsStillOld = true;
        }

        public void DrawStill(IPaper paper) {
            IsStillOld = false;
            paper.Box(x: 0, y: 0, width: WIDTH, height: _height, round: 0, color: GROUND);
            paper.Text(text: "MidiPlayer", x: SIDE, y: 45, face: Face.Title, size: 29, color: PAPER);
            paper.Box(x: SIDE, y: 50, width: QUARTER * 2 + GAP - 8, height: 3, round: 0, color: ORANGE);
            paper.Box(x: 5, y: 64, width: 380, height: 156, round: 5, color: BLACK);
            paper.Box(x: SIDE, y: 73, width: INSIDE, height: 138, round: 2, color: ORANGE);
            _head.DrawStill(paper: paper, x: BAR_X, y: 95, color: INK);
            var time = _times[Math.Min(_shown_second, _times.Length - 1)];
            paper.Text(text: time, x: BAR_X + BAR_WIDTH - paper.WidthOf(text: time, face: Face.Glass, size: 14), y: 95, face: Face.Glass, size: 14, color: INK);
            _large.DrawStill(paper: paper, x: BAR_X, y: 135, color: INK);
            _small.DrawStill(paper: paper, x: BAR_X, y: 174, color: INK);
            paper.Box(x: BAR_X, y: BAR_Y, width: BAR_WIDTH, height: BAR_HEIGHT, round: 0, color: INK);
            paper.Box(x: BAR_X + 1, y: BAR_Y + 1, width: BAR_WIDTH - 2, height: BAR_HEIGHT - 2, round: 0, color: ORANGE);
            if (_page == Page.Tracks) { drawTracks(paper: paper); }
            if (_page == Page.Voices) {
                _title.DrawStill(paper: paper, x: SIDE, y: MIDDLE_TOP + 29, color: PAPER);
                var name = _families.Count > 0 ? _families[_family].Name : "NO VOICE";
                paper.Text(text: name, x: (WIDTH - paper.WidthOf(text: name, face: Face.Key, size: 18)) / 2, y: MIDDLE_TOP + 80, face: Face.Key, size: 18, color: PAPER);
            }
            if (_page is Page.Songs or Page.Sounds) {
                paper.Box(x: SIDE, y: MIDDLE_TOP, width: INSIDE, height: middleEnd() - MIDDLE_TOP, round: 0, color: LIST);
                if (_files.Length == 0) { paper.Text(text: "NO FILE", x: SIDE + 14, y: MIDDLE_TOP + 34, face: Face.Key, size: 17, color: QUIET); }
            }
            for (var i = 0; i < _keys.Count; i++) {
                if (!_keys[i].IsInList) { drawKey(paper: paper, key: _keys[i]); }
            }
            paper.SetEdge(x: 0, y: listTop(), width: WIDTH, height: middleEnd() - listTop());
            for (var i = 0; i < _keys.Count; i++) {
                if (_keys[i].IsInList && isSeen(key: _keys[i])) { drawKey(paper: paper, key: _keys[i]); }
            }
            paper.ClearEdge();
            if (_roll_end > 0) { // where the list is, for one that goes on out of sight
                var seen = middleEnd() - listTop();
                paper.Box(x: WIDTH - 9, y: listTop() + seen * _roll / (seen + _roll_end), width: 3, height: seen * seen / (seen + _roll_end), round: 0, color: KEY_ON);
            }
        }

        public void DrawMoving(IPaper paper) {
            paper.Box(x: BAR_X, y: BAR_Y, width: _shown_bar, height: BAR_HEIGHT, round: 0, color: INK);
            _head.DrawMoving(paper: paper, x: BAR_X, y: 95, color: INK, now: _now);
            _large.DrawMoving(paper: paper, x: BAR_X, y: 135, color: INK, now: _now);
            _small.DrawMoving(paper: paper, x: BAR_X, y: 174, color: INK, now: _now);
            if (_page == Page.Voices) { _title.DrawMoving(paper: paper, x: SIDE, y: MIDDLE_TOP + 29, color: PAPER, now: _now); }
            if (_page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                    if (_levels[i] > 0) { paper.Box(x: LEVEL_X, y: rowY(i: i) + (rowHeight() - LEVEL_HEIGHT) / 2, width: LEVEL_WIDTH * _levels[i], height: LEVEL_HEIGHT, round: 0, color: GREEN); }
                    _names[i].DrawMoving(paper: paper, x: 43, y: rowY(i: i) + rowHeight() / 2 + 5, color: PAPER, now: _now);
                }
            }
            for (var i = 0; i < _keys.Count; i++) {
                var key = _keys[i];
                if (key.Long is not LongText text || !text.IsMoving || !isSeen(key: key)) { continue; }
                if (key.IsInList) { paper.SetEdge(x: 0, y: listTop(), width: WIDTH, height: middleEnd() - listTop()); }
                text.DrawMoving(paper: paper, x: key.X + key.Inside, y: lineOf(key: key), color: inkOf(key: key), now: _now);
                if (key.IsInList) { paper.ClearEdge(); }
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static string nameOf(string path) {
            return Path.GetFileNameWithoutExtension(path);
        }

        static float column(int i) => SIDE + i * (QUARTER + GAP);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void step(LongText text) {
            IsStillOld |= text.Step(now: _now);
            IsMoving |= text.IsMoving;
        }

        // the songs and the sound fonts are files of the folder of the app, by name.
        void showSong() {
            _shown_song = _desk.SongPath;
            _shown_ticks = 0;
            _times = new[] { string.Empty };
            if (_desk.IsWanted) { _phone.Song = _shown_song; }
            forgetTexts();
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { _names[i].Set(text: _desk.Names[i], now: _now); }
            if (_page is Page.Tracks or Page.Voices) { _page = Page.Tracks; }
            build();
        }

        // so a long one goes by again, though it is the same as before.
        void forgetTexts() {
            _head.Set(text: string.Empty, now: _now);
            _large.Set(text: string.Empty, now: _now);
            _small.Set(text: string.Empty, now: _now);
            foreach (var name in _names) { name.Set(text: string.Empty, now: _now); }
        }

        bool lookTime() {
            var all = _synth.TotalTicks;
            if (all != _shown_ticks && all > 0) {
                _shown_ticks = all;
                var end = (int) _desk.SecondsAt(tick: all);
                _times = new string[end + 1]; // made one time, so nothing is made while the song plays
                for (var i = 0; i <= end; i++) { _times[i] = $"{i / 60}:{i % 60:00} / {end / 60}:{end % 60:00}"; }
                IsStillOld = true;
            }
            var seconds = all > 0 ? _desk.SecondsAt(tick: _synth.Tick) : 0;
            var whole = all > 0 ? _desk.SecondsAt(tick: all) : 0;
            var bar = whole > 0 ? (int) Math.Min(seconds / whole * BAR_WIDTH, BAR_WIDTH) : 0;
            IsStillOld |= _shown_second != (int) seconds;
            _shown_second = (int) seconds;
            var is_new = bar != _shown_bar;
            _shown_bar = bar;
            return is_new;
        }

        // each text is made again only when what it says is another.
        void showGlass() {
            if (_last_font != _synth.SoundFontPath || _last_head_song != _phone.Song) {
                (_last_font, _last_head_song) = (_synth.SoundFontPath, _phone.Song);
                var songs = _phone.Songs;
                var font = _last_font.Length > 0 ? nameOf(path: _last_font) : "NO SOUND FONT";
                _last_head = songs.Length > 0 ? $"{Array.IndexOf(songs, _last_head_song) + 1}/{songs.Length} {font}" : font;
                _last_song_name = _last_head_song.Length > 0 ? nameOf(path: _last_head_song) : "NO SONG";
            }
            IsStillOld |= _head.Set(text: _last_head, now: _now);
            var is_said = _now < _said_till;
            IsStillOld |= _large.Set(text: _phone.IsBusy ? "LOADING" : is_said ? _said : _desk.IsWanted || _shown_song.Length == 0 ? _last_song_name : "STOPPED", now: _now);
            if (is_said && _large.Text == _said && _large.Milliseconds > 0) { _said_till = Math.Max(_said_till, _said_from + _large.Milliseconds + 600); }
            var (mutes, voices) = (0, 0);
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                if (_synth.IsMuted(channel: i)) { mutes++; }
                if (_synth.IsChanged(channel: i)) { voices++; }
            }
            if (mutes != _last_mutes || voices != _last_voices) {
                (_last_mutes, _last_voices) = (mutes, voices);
                _last_small = mutes + voices == 0 ? "AS THE SONG SAYS" : $"{(mutes > 0 ? $"MUTE {mutes}  " : string.Empty)}{(voices > 0 ? $"VOICE {voices}" : string.Empty)}";
            }
            IsStillOld |= _small.Set(text: _last_small, now: _now);
        }

        void say(string text) {
            _said = text;
            _said_from = _now;
            _said_till = _now + SAY_MILLISECONDS;
        }

        string trackOf(int channel) {
            return _desk.Names[channel].Length > 0 ? _desk.Names[channel] : $"TRACK {channel + 1}";
        }

        bool isUsed(int channel) {
            return _desk.IsUsed(channel: channel);
        }

        string voiceTextOf(int channel) {
            return isUsed(channel: channel) ? _synth.VoiceOf(channel: channel) : string.Empty;
        }

        void act(Key key) {
            switch (key.Act) {
                case Act.Songs:
                    open(page: _page == Page.Songs ? Page.Tracks : Page.Songs);
                    break;
                case Act.Sounds:
                    open(page: _page == Page.Sounds ? Page.Tracks : Page.Sounds);
                    break;
                case Act.Close:
                    open(page: Page.Tracks);
                    break;
                case Act.Stop:
                    _desk.Stop();
                    _phone.OnPlay(is_playing: false);
                    break;
                case Act.Play:
                    if (!_desk.IsWanted) { play(path: _phone.Song); }
                    break;
                case Act.Next:
                    next();
                    break;
                case Act.Reset:
                    _synth.Restore();
                    say(text: "AS THE SONG SAYS");
                    break;
                case Act.Mute:
                    if (!isUsed(channel: key.Number)) { break; }
                    _synth.SetMute(channel: key.Number, is_muted: !_synth.IsMuted(channel: key.Number));
                    say(text: $"{trackOf(channel: key.Number)}: {(_synth.IsMuted(channel: key.Number) ? "MUTE" : "ON")}");
                    break;
                case Act.Voice:
                    if (!isUsed(channel: key.Number)) { break; }
                    _channel = key.Number;
                    openVoices();
                    break;
                case Act.Back:
                case Act.Forward:
                    if (_families.Count == 0) { break; }
                    _family = (_family + (key.Act == Act.Back ? _families.Count - 1 : 1)) % _families.Count;
                    _roll = 0;
                    build();
                    break;
                case Act.Pick:
                    var voice = _families[_family].Voices[key.Number];
                    _synth.SetVoice(channel: _channel, voice: voice);
                    say(text: $"{trackOf(channel: _channel)}: {voice.Name}");
                    break;
                case Act.Song:
                    var song = _files[key.Number];
                    open(page: Page.Tracks);
                    play(path: song);
                    break;
                case Act.Sound:
                    var font = _files[key.Number];
                    open(page: Page.Tracks);
                    _phone.OpenSoundFont(path: font);
                    break;
            }
            IsStillOld = true;
        }

        void play(string path) {
            if (path.Length == 0) { return; }
            if (_synth.SoundFontPath.Length == 0) {
                say(text: "NO SOUND FONT");
                return;
            }
            forgetTexts();
            _phone.Song = path;
            var is_playing = _desk.Play(path: path);
            showSong();
            if (!is_playing) { say(text: "CAN NOT PLAY"); }
            _phone.OnPlay(is_playing: is_playing);
        }

        void next() {
            if (_desk.IsWanted) {
                if (!_desk.Next()) { _phone.OnPlay(is_playing: false); }
                showSong();
                return;
            }
            var songs = _phone.Songs;
            if (songs.Length > 0) { play(path: songs[(Array.IndexOf(songs, _phone.Song) + 1) % songs.Length]); }
        }

        void open(Page page) {
            _page = page;
            _files = page == Page.Songs ? _phone.Songs : page == Page.Sounds ? _phone.SoundFonts : Array.Empty<string>();
            _roll = 0;
            if (page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                    _names[i].Set(text: string.Empty, now: _now);
                    _names[i].Set(text: _desk.Names[i], now: _now);
                }
            }
            build();
        }

        void openVoices() {
            _families = VoiceFamily.ListOf(voices: _synth.Voices, is_drum: _synth.BankOf(channel: _channel) == Voice.DRUM_BANK);
            _family = 0;
            var at = 0;
            for (var i = 0; i < _families.Count; i++) {
                for (var j = 0; j < _families[i].Voices.Count; j++) {
                    if (isOn(voice: _families[i].Voices[j])) { (_family, at) = (i, j); }
                }
            }
            _title.Set(text: string.Empty, now: _now);
            _title.Set(text: $"{_channel + 1} {trackOf(channel: _channel)}", now: _now);
            _roll = 0;
            _page = Page.Voices;
            build();
            _roll = Math.Clamp(at / 2 * (voiceHeight() + 8) - voiceHeight(), 0, _roll_end); // so the one of now is seen
        }

        bool isOn(Voice voice) {
            return voice.Bank == _synth.BankOf(channel: _channel) && voice.Program == _synth.ProgramOf(channel: _channel);
        }

        // the places of the page. a key is drawn and found by the same numbers.
        float middleEnd() => _height - SIDE - FOOT - GAP;

        float rowHeight() => (middleEnd() - MIDDLE_TOP - 15 * 3) / 16;

        float rowY(int i) => MIDDLE_TOP + i * (rowHeight() + 3);

        float listTop() => _page == Page.Voices ? MIDDLE_TOP + 104 : MIDDLE_TOP;

        float voiceHeight() => (middleEnd() - listTop() - 8 * 3 - 2) / 4; // eight are seen at a time

        void build() {
            _keys.Clear();
            add(act: Act.Songs, name: "SONGS", x: column(i: 2), y: SIDE, width: QUARTER, height: 40, size: 15);
            add(act: Act.Sounds, name: "SOUND", x: column(i: 3), y: SIDE, width: QUARTER, height: 40, size: 15);
            var foot = _height - SIDE - FOOT;
            add(act: Act.Stop, name: "STOP", x: column(i: 0), y: foot, width: QUARTER, height: FOOT, size: 17);
            add(act: Act.Play, name: "PLAY", x: column(i: 1), y: foot, width: QUARTER, height: FOOT, size: 18);
            add(act: Act.Next, name: "NEXT", x: column(i: 2), y: foot, width: QUARTER, height: FOOT, size: 17);
            add(act: Act.Reset, name: "RESET", x: column(i: 3), y: foot, width: QUARTER, height: FOOT, size: 15);
            var end = 0f;
            switch (_page) {
                case Page.Tracks:
                    for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                        addLong(act: Act.Voice, text: voiceTextOf(channel: i), x: 122, y: rowY(i: i), width: 124, height: rowHeight(), size: 13, number: i, inside: 8, is_in_list: false);
                        add(act: Act.Mute, name: "MUTE", x: 314, y: rowY(i: i), width: 62, height: rowHeight(), size: 13, number: i);
                    }
                    break;
                case Page.Voices:
                    add(act: Act.Mute, name: "MUTE", x: 200, y: MIDDLE_TOP, width: 84, height: 44, size: 15, number: _channel);
                    add(act: Act.Close, name: "CLOSE", x: 292, y: MIDDLE_TOP, width: 84, height: 44, size: 15);
                    add(act: Act.Back, name: string.Empty, x: SIDE, y: MIDDLE_TOP + 52, width: 58, height: 44, size: 15);
                    add(act: Act.Forward, name: string.Empty, x: WIDTH - SIDE - 58, y: MIDDLE_TOP + 52, width: 58, height: 44, size: 15);
                    var voices = _families.Count > 0 ? _families[_family].Voices : Array.Empty<Voice>();
                    var height = voiceHeight();
                    for (var i = 0; i < voices.Count; i++) {
                        addLong(act: Act.Pick, text: voices[i].Name, x: i % 2 == 0 ? SIDE : 199, y: listTop() + i / 2 * (height + 8), width: 177, height: height, size: 17, number: i, inside: 8, is_in_list: true);
                    }
                    end = (voices.Count + 1) / 2 * (height + 8) - 8 + 2;
                    break;
                default:
                    for (var i = 0; i < _files.Length; i++) {
                        addLong(act: _page == Page.Songs ? Act.Song : Act.Sound, text: nameOf(path: _files[i]), x: SIDE, y: MIDDLE_TOP + i * 54, width: INSIDE, height: 53, size: 17, number: i, inside: 46, is_in_list: true);
                    }
                    end = _files.Length * 54;
                    break;
            }
            _roll_end = Math.Max(0, end - (middleEnd() - listTop()));
            if (_roll_end < 1) { _roll_end = 0; }
            _roll = Math.Min(_roll, _roll_end);
            _pressed = _touched = null;
            _finger = NOTHING;
            IsStillOld = true;
        }

        void add(Act act, string name, float x, float y, float width, float height, float size, int number = 0) {
            _keys.Add(new Key { Act = act, Name = name, X = x, Y = y, Width = width, Height = height, Size = size, Number = number });
        }

        void addLong(Act act, string text, float x, float y, float width, float height, float size, int number, float inside, bool is_in_list) {
            var is_file = act is Act.Song or Act.Sound;
            var words = new LongText(face: Face.Key, size: size, room: width - inside - (is_file ? 56 : inside));
            words.Set(text: text, now: _now);
            _keys.Add(new Key { Act = act, Long = words, X = x, Y = y, Width = width, Height = height, Size = size, Number = number, Inside = inside, IsInList = is_in_list });
        }

        float topOf(Key key) => key.IsInList ? key.Y - _roll : key.Y;

        bool isSeen(Key key) => !key.IsInList || topOf(key: key) < middleEnd() && topOf(key: key) + key.Height > listTop();

        float lineOf(Key key) => topOf(key: key) + key.Height / 2 + key.Size * 0.35f;

        Key? keyAt(float x, float y) {
            for (var i = 0; i < _keys.Count; i++) {
                var key = _keys[i];
                if (key.IsInList && (y < listTop() || y >= middleEnd())) { continue; }
                if (x >= key.X - 2 && x < key.X + key.Width + 2 && y >= topOf(key: key) - 1.5f && y < topOf(key: key) + key.Height + 1.5f) { return key; }
            }
            return null;
        }

        bool isOrange(Key key) => key.Act == Act.Pick && isOn(voice: _families[_family].Voices[key.Number]);

        uint colorOf(Key key) {
            return key.Act switch {
                Act.Songs => _page == Page.Songs ? KEY_ON : KEY,
                Act.Sounds => _page == Page.Sounds ? KEY_ON : KEY,
                Act.Play => _desk.IsWanted ? PLAY_RED : KEY,
                Act.Reset => KEY_RESET,
                Act.Mute => !isUsed(channel: key.Number) ? KEY_OFF : _synth.IsMuted(channel: key.Number) ? RED : KEY,
                Act.Voice => isUsed(channel: key.Number) ? KEY : KEY_OFF,
                Act.Pick => isOrange(key: key) ? ORANGE : KEY,
                _ => KEY,
            };
        }

        uint inkOf(Key key) {
            return key.Act switch {
                Act.Voice => _synth.IsChanged(channel: key.Number) ? ORANGE : PAPER,
                Act.Mute => isUsed(channel: key.Number) ? PAPER : DIM,
                Act.Pick => isOrange(key: key) ? INK : PAPER,
                _ => PAPER,
            };
        }

        void drawTracks(IPaper paper) {
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                var line = rowY(i: i) + rowHeight() / 2 + 5;
                var number = NUMBERS[i];
                paper.Text(text: number, x: 36 - paper.WidthOf(text: number, face: Face.Key, size: 14), y: line, face: Face.Key, size: 14, color: isUsed(channel: i) ? QUIET : DIM);
                _names[i].DrawStill(paper: paper, x: 43, y: line, color: PAPER);
                paper.Box(x: LEVEL_X, y: rowY(i: i) + (rowHeight() - LEVEL_HEIGHT) / 2, width: LEVEL_WIDTH, height: LEVEL_HEIGHT, round: 0, color: BLACK);
            }
        }

        void drawKey(IPaper paper, Key key) {
            var y = topOf(key: key);
            if (key.Act is Act.Song or Act.Sound) {
                var is_now = _files[key.Number] == (key.Act == Act.Song ? _phone.Song : _synth.SoundFontPath);
                paper.Box(x: key.X, y: y, width: key.Width, height: key.Height, round: 0, color: is_now || key == _touched ? LIST_ON : LIST);
                paper.Box(x: key.X + 14, y: y + key.Height / 2 - 2.5f, width: 20, height: 5, round: 0, color: is_now && (key.Act == Act.Sound || _desk.IsWanted) ? LAMP_ON : LAMP_OFF);
                if (is_now) { paper.Text(text: "NOW", x: key.X + key.Width - 42, y: y + key.Height / 2 + 5, face: Face.Key, size: 13, color: QUIET); }
            } else {
                paper.Box(x: key.X, y: y, width: key.Width, height: key.Height + 2, round: 3, color: BLACK);
                paper.Box(x: key.X + 1, y: y + 1, width: key.Width - 2, height: key.Height - 2, round: 2, color: key == _pressed || key == _touched ? KEY_OFF : colorOf(key: key));
                paper.Box(x: key.X + 2, y: y + 1, width: key.Width - 4, height: 1, round: 0, color: KEY_EDGE);
            }
            if (key.Act is Act.Back or Act.Forward) { paper.Arrow(x: key.X + key.Width / 2 - 7, y: y + key.Height / 2 - 7, size: 14, is_left: key.Act == Act.Back, color: PAPER); }
            if (key.Long != null) {
                key.Long.DrawStill(paper: paper, x: key.X + key.Inside, y: lineOf(key: key), color: inkOf(key: key), is_center: key.Act == Act.Pick);
            } else if (key.Name.Length > 0) {
                paper.Text(text: key.Name, x: key.X + (key.Width - paper.WidthOf(text: key.Name, face: Face.Key, size: key.Size)) / 2, y: lineOf(key: key), face: Face.Key, size: key.Size, color: inkOf(key: key));
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        sealed class Key {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // internal Fields

            internal Act Act;
            internal string Name = string.Empty;
            internal LongText? Long;
            internal float X, Y, Width, Height, Size;
            internal float Inside; // from the edge to the text
            internal int Number; // of the channel, the file or the voice
            internal bool IsInList; // goes up and down with the finger
        }
    }
}
