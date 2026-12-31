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

namespace MidiPlayer.Droid {
    /// <summary>
    /// what the phone does for the screen.
    /// </summary>
    public interface IPhone {
#nullable enable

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

        void OpenSoundFont(string path);

        /// <summary>
        /// called when a song began, or all stopped.
        /// </summary>
        void OnPlay(bool is_playing);
    }

    /// <summary>
    /// the only screen: the keys, the orange glass, and the 16 channels with a mute and a voice for each. it knows nothing of
    /// Android. while a song plays and no key is pressed, nothing is made on the heap.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class PlayScreen {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        public const float WIDTH = 390;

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

        static readonly string[] NUMBERS = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15", "16" };

        enum Page { Tracks, Songs, Sounds, Voices }

        enum Act { None, Songs, Sounds, Stop, Play, Next, Reset, Mute, Voice, Close, Back, Forward, Song, Sound, Pick }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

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
        // Constructor

        public PlayScreen(Synth synth, SongDesk desk, IPhone phone) {
            _synth = synth;
            _desk = desk;
            _phone = phone;
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { _names[i] = new LongText(face: Face.Key, size: 14, room: 72); }
            build();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective]

        /// <summary>
        /// what DrawStill draws is another picture than before.
        /// </summary>
        public bool IsStillOld { get; private set; } = true;

        /// <summary>
        /// a text goes by, so each frame is another one.
        /// </summary>
        public bool IsMoving { get; private set; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb, verb phrases]

        public void Resize(float height) {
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
                var level = _synth.IsMuted(i) ? 0 : Math.Max(Math.Max(_levels[i] * FALL, _synth.TakeHit(i) / 127f), _synth.IsSounding(i) ? HELD : 0);
                if (level < 0.02f) { level = 0; }
                is_new |= level != _levels[i];
                _levels[i] = level;
            }
            Step(now);
            return is_new || IsStillOld || IsMoving;
        }

        /// <summary>
        /// to be called before each frame: the texts begin to go by, and stop.
        /// </summary>
        public void Step(long now) {
            _now = now;
            showGlass();
            IsMoving = false;
            step(_head);
            step(_large);
            step(_small);
            if (_page == Page.Voices) { step(_title); }
            if (_page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { step(_names[i]); }
            }
            for (var i = 0; i < _keys.Count; i++) {
                if (_keys[i].Long is not LongText text) { continue; }
                if (_keys[i].Act == Act.Voice) { IsStillOld |= text.Set(voiceTextOf(_keys[i].Number), now); }
                step(text);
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
            act(key);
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
            if (key != null && !_phone.IsBusy) { act(key); }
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
            paper.Box(0, 0, WIDTH, _height, 0, GROUND);
            paper.Text("MidiPlayer", SIDE, 45, Face.Logo, 29, PAPER);
            paper.Box(SIDE, 50, QUARTER * 2 + GAP - 8, 3, 0, ORANGE);
            paper.Box(5, 64, 380, 156, 5, BLACK);
            paper.Box(SIDE, 73, INSIDE, 138, 2, ORANGE);
            _head.DrawStill(paper, BAR_X, 95, INK);
            var time = _times[Math.Min(_shown_second, _times.Length - 1)];
            paper.Text(time, BAR_X + BAR_WIDTH - paper.WidthOf(time, Face.Glass, 14), 95, Face.Glass, 14, INK);
            _large.DrawStill(paper, BAR_X, 135, INK);
            _small.DrawStill(paper, BAR_X, 174, INK);
            paper.Box(BAR_X, BAR_Y, BAR_WIDTH, BAR_HEIGHT, 0, INK);
            paper.Box(BAR_X + 1, BAR_Y + 1, BAR_WIDTH - 2, BAR_HEIGHT - 2, 0, ORANGE);
            if (_page == Page.Tracks) { drawTracks(paper); }
            if (_page == Page.Voices) {
                _title.DrawStill(paper, SIDE, MIDDLE_TOP + 29, PAPER);
                var name = _families.Count > 0 ? _families[_family].Name : "NO VOICE";
                paper.Text(name, (WIDTH - paper.WidthOf(name, Face.Key, 18)) / 2, MIDDLE_TOP + 80, Face.Key, 18, PAPER);
            }
            if (_page is Page.Songs or Page.Sounds) {
                paper.Box(SIDE, MIDDLE_TOP, INSIDE, middleEnd() - MIDDLE_TOP, 0, LIST);
                if (_files.Length == 0) { paper.Text("NO FILE", SIDE + 14, MIDDLE_TOP + 34, Face.Key, 17, QUIET); }
            }
            for (var i = 0; i < _keys.Count; i++) {
                if (!_keys[i].IsInList) { drawKey(paper, _keys[i]); }
            }
            paper.Clip(0, listTop(), WIDTH, middleEnd() - listTop());
            for (var i = 0; i < _keys.Count; i++) {
                if (_keys[i].IsInList && isSeen(_keys[i])) { drawKey(paper, _keys[i]); }
            }
            paper.Unclip();
            if (_roll_end > 0) { // where the list is, for one that goes on out of sight
                var seen = middleEnd() - listTop();
                paper.Box(WIDTH - 9, listTop() + seen * _roll / (seen + _roll_end), 3, seen * seen / (seen + _roll_end), 0, KEY_ON);
            }
        }

        public void DrawMoving(IPaper paper) {
            paper.Box(BAR_X, BAR_Y, _shown_bar, BAR_HEIGHT, 0, INK);
            _head.DrawMoving(paper, BAR_X, 95, INK, _now);
            _large.DrawMoving(paper, BAR_X, 135, INK, _now);
            _small.DrawMoving(paper, BAR_X, 174, INK, _now);
            if (_page == Page.Voices) { _title.DrawMoving(paper, SIDE, MIDDLE_TOP + 29, PAPER, _now); }
            if (_page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                    if (_levels[i] > 0) { paper.Box(LEVEL_X, rowY(i) + (rowHeight() - LEVEL_HEIGHT) / 2, LEVEL_WIDTH * _levels[i], LEVEL_HEIGHT, 0, GREEN); }
                    _names[i].DrawMoving(paper, 43, rowY(i) + rowHeight() / 2 + 5, PAPER, _now);
                }
            }
            for (var i = 0; i < _keys.Count; i++) {
                var key = _keys[i];
                if (key.Long is not LongText text || !text.IsMoving || !isSeen(key)) { continue; }
                if (key.IsInList) { paper.Clip(0, listTop(), WIDTH, middleEnd() - listTop()); }
                text.DrawMoving(paper, key.X + key.Inside, lineOf(key), inkOf(key), _now);
                if (key.IsInList) { paper.Unclip(); }
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        void step(LongText text) {
            IsStillOld |= text.Step(_now);
            IsMoving |= text.IsMoving;
        }

        // the songs and the sound fonts are files of the folder of the app, by name.
        void showSong() {
            _shown_song = _desk.SongPath;
            _shown_ticks = 0;
            _times = new[] { string.Empty };
            if (_desk.IsWanted) { _phone.Song = _shown_song; }
            forgetTexts();
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) { _names[i].Set(_desk.Names[i], _now); }
            if (_page is Page.Tracks or Page.Voices) { _page = Page.Tracks; }
            build();
        }

        // so a long one goes by again, though it is the same as before.
        void forgetTexts() {
            _head.Set(string.Empty, _now);
            _large.Set(string.Empty, _now);
            _small.Set(string.Empty, _now);
            foreach (var name in _names) { name.Set(string.Empty, _now); }
        }

        bool lookTime() {
            var all = _synth.TotalTicks;
            if (all != _shown_ticks && all > 0) {
                _shown_ticks = all;
                var end = (int) _desk.SecondsAt(all);
                _times = new string[end + 1]; // made one time, so nothing is made while the song plays
                for (var i = 0; i <= end; i++) { _times[i] = $"{i / 60}:{i % 60:00} / {end / 60}:{end % 60:00}"; }
                IsStillOld = true;
            }
            var seconds = all > 0 ? _desk.SecondsAt(_synth.Tick) : 0;
            var whole = all > 0 ? _desk.SecondsAt(all) : 0;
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
                var font = _last_font.Length > 0 ? nameOf(_last_font) : "NO SOUND FONT";
                _last_head = songs.Length > 0 ? $"{Array.IndexOf(songs, _last_head_song) + 1}/{songs.Length} {font}" : font;
                _last_song_name = _last_head_song.Length > 0 ? nameOf(_last_head_song) : "NO SONG";
            }
            IsStillOld |= _head.Set(_last_head, _now);
            var is_said = _now < _said_till;
            IsStillOld |= _large.Set(_phone.IsBusy ? "LOADING" : is_said ? _said : _desk.IsWanted || _shown_song.Length == 0 ? _last_song_name : "STOPPED", _now);
            if (is_said && _large.Text == _said && _large.Milliseconds > 0) { _said_till = Math.Max(_said_till, _said_from + _large.Milliseconds + 600); }
            var (mutes, voices) = (0, 0);
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                if (_synth.IsMuted(i)) { mutes++; }
                if (_synth.IsChanged(i)) { voices++; }
            }
            if (mutes != _last_mutes || voices != _last_voices) {
                (_last_mutes, _last_voices) = (mutes, voices);
                _last_small = mutes + voices == 0 ? "AS THE SONG SAYS" : $"{(mutes > 0 ? $"MUTE {mutes}  " : string.Empty)}{(voices > 0 ? $"VOICE {voices}" : string.Empty)}";
            }
            IsStillOld |= _small.Set(_last_small, _now);
        }

        void say(string text) {
            _said = text;
            _said_from = _now;
            _said_till = _now + SAY_MILLISECONDS;
        }

        static string nameOf(string path) {
            return Path.GetFileNameWithoutExtension(path);
        }

        string trackOf(int channel) {
            return _desk.Names[channel].Length > 0 ? _desk.Names[channel] : $"TRACK {channel + 1}";
        }

        bool isUsed(int channel) {
            return _desk.IsUsed(channel);
        }

        string voiceTextOf(int channel) {
            return isUsed(channel) ? _synth.VoiceOf(channel) : string.Empty;
        }

        void act(Key key) {
            switch (key.Act) {
                case Act.Songs:
                    open(_page == Page.Songs ? Page.Tracks : Page.Songs);
                    break;
                case Act.Sounds:
                    open(_page == Page.Sounds ? Page.Tracks : Page.Sounds);
                    break;
                case Act.Close:
                    open(Page.Tracks);
                    break;
                case Act.Stop:
                    _desk.Stop();
                    _phone.OnPlay(is_playing: false);
                    break;
                case Act.Play:
                    if (!_desk.IsWanted) { play(_phone.Song); }
                    break;
                case Act.Next:
                    next();
                    break;
                case Act.Reset:
                    _synth.Restore();
                    say("AS THE SONG SAYS");
                    break;
                case Act.Mute:
                    if (!isUsed(key.Number)) { break; }
                    _synth.SetMute(key.Number, !_synth.IsMuted(key.Number));
                    say($"{trackOf(key.Number)}: {(_synth.IsMuted(key.Number) ? "MUTE" : "ON")}");
                    break;
                case Act.Voice:
                    if (!isUsed(key.Number)) { break; }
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
                    _synth.SetVoice(_channel, voice);
                    say($"{trackOf(_channel)}: {voice.Name}");
                    break;
                case Act.Song:
                    var song = _files[key.Number];
                    open(Page.Tracks);
                    play(song);
                    break;
                case Act.Sound:
                    var font = _files[key.Number];
                    open(Page.Tracks);
                    _phone.OpenSoundFont(font);
                    break;
            }
            IsStillOld = true;
        }

        void play(string path) {
            if (path.Length == 0) { return; }
            if (_synth.SoundFontPath.Length == 0) {
                say("NO SOUND FONT");
                return;
            }
            forgetTexts();
            _phone.Song = path;
            var is_playing = _desk.Play(path);
            showSong();
            if (!is_playing) { say("CAN NOT PLAY"); }
            _phone.OnPlay(is_playing: is_playing);
        }

        void next() {
            if (_desk.IsWanted) {
                if (!_desk.Next()) { _phone.OnPlay(is_playing: false); }
                showSong();
                return;
            }
            var songs = _phone.Songs;
            if (songs.Length > 0) { play(songs[(Array.IndexOf(songs, _phone.Song) + 1) % songs.Length]); }
        }

        void open(Page page) {
            _page = page;
            _files = page == Page.Songs ? _phone.Songs : page == Page.Sounds ? _phone.SoundFonts : Array.Empty<string>();
            _roll = 0;
            if (page == Page.Tracks) {
                for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                    _names[i].Set(string.Empty, _now);
                    _names[i].Set(_desk.Names[i], _now);
                }
            }
            build();
        }

        void openVoices() {
            _families = VoiceFamily.ListOf(voices: _synth.Voices, is_drum: _synth.BankOf(_channel) == Voice.DRUM_BANK);
            _family = 0;
            var at = 0;
            for (var i = 0; i < _families.Count; i++) {
                for (var j = 0; j < _families[i].Voices.Count; j++) {
                    if (isOn(_families[i].Voices[j])) { (_family, at) = (i, j); }
                }
            }
            _title.Set(string.Empty, _now);
            _title.Set($"{_channel + 1} {trackOf(_channel)}", _now);
            _roll = 0;
            _page = Page.Voices;
            build();
            _roll = Math.Clamp(at / 2 * (voiceHeight() + 8) - voiceHeight(), 0, _roll_end); // so the one of now is seen
        }

        bool isOn(Voice voice) {
            return voice.Bank == _synth.BankOf(_channel) && voice.Program == _synth.ProgramOf(_channel);
        }

        // the places of the page. a key is drawn and found by the same numbers.
        float middleEnd() => _height - SIDE - FOOT - GAP;

        float rowHeight() => (middleEnd() - MIDDLE_TOP - 15 * 3) / 16;

        float rowY(int i) => MIDDLE_TOP + i * (rowHeight() + 3);

        float listTop() => _page == Page.Voices ? MIDDLE_TOP + 104 : MIDDLE_TOP;

        float voiceHeight() => (middleEnd() - listTop() - 8 * 3 - 2) / 4; // eight are seen at a time

        void build() {
            _keys.Clear();
            add(Act.Songs, "SONGS", column(2), SIDE, QUARTER, 40, 15);
            add(Act.Sounds, "SOUND", column(3), SIDE, QUARTER, 40, 15);
            var foot = _height - SIDE - FOOT;
            add(Act.Stop, "STOP", column(0), foot, QUARTER, FOOT, 17);
            add(Act.Play, "PLAY", column(1), foot, QUARTER, FOOT, 18);
            add(Act.Next, "NEXT", column(2), foot, QUARTER, FOOT, 17);
            add(Act.Reset, "RESET", column(3), foot, QUARTER, FOOT, 15);
            var end = 0f;
            switch (_page) {
                case Page.Tracks:
                    for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                        addLong(Act.Voice, voiceTextOf(i), 122, rowY(i), 124, rowHeight(), 13, i, inside: 8, is_in_list: false);
                        add(Act.Mute, "MUTE", 314, rowY(i), 62, rowHeight(), 13, i);
                    }
                    break;
                case Page.Voices:
                    add(Act.Mute, "MUTE", 200, MIDDLE_TOP, 84, 44, 15, _channel);
                    add(Act.Close, "CLOSE", 292, MIDDLE_TOP, 84, 44, 15);
                    add(Act.Back, string.Empty, SIDE, MIDDLE_TOP + 52, 58, 44, 15);
                    add(Act.Forward, string.Empty, WIDTH - SIDE - 58, MIDDLE_TOP + 52, 58, 44, 15);
                    var voices = _families.Count > 0 ? _families[_family].Voices : Array.Empty<Voice>();
                    var height = voiceHeight();
                    for (var i = 0; i < voices.Count; i++) {
                        addLong(Act.Pick, voices[i].Name, i % 2 == 0 ? SIDE : 199, listTop() + i / 2 * (height + 8), 177, height, 17, i, inside: 8, is_in_list: true);
                    }
                    end = (voices.Count + 1) / 2 * (height + 8) - 8 + 2;
                    break;
                default:
                    for (var i = 0; i < _files.Length; i++) {
                        addLong(_page == Page.Songs ? Act.Song : Act.Sound, nameOf(_files[i]), SIDE, MIDDLE_TOP + i * 54, INSIDE, 53, 17, i, inside: 46, is_in_list: true);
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

        static float column(int i) => SIDE + i * (QUARTER + GAP);

        void add(Act act, string name, float x, float y, float width, float height, float size, int number = 0) {
            _keys.Add(new Key { Act = act, Name = name, X = x, Y = y, Width = width, Height = height, Size = size, Number = number });
        }

        void addLong(Act act, string text, float x, float y, float width, float height, float size, int number, float inside, bool is_in_list) {
            var is_file = act is Act.Song or Act.Sound;
            var words = new LongText(face: Face.Key, size: size, room: width - inside - (is_file ? 56 : inside));
            words.Set(text, _now);
            _keys.Add(new Key { Act = act, Long = words, X = x, Y = y, Width = width, Height = height, Size = size, Number = number, Inside = inside, IsInList = is_in_list });
        }

        float topOf(Key key) => key.IsInList ? key.Y - _roll : key.Y;

        bool isSeen(Key key) => !key.IsInList || topOf(key) < middleEnd() && topOf(key) + key.Height > listTop();

        float lineOf(Key key) => topOf(key) + key.Height / 2 + key.Size * 0.35f;

        Key? keyAt(float x, float y) {
            for (var i = 0; i < _keys.Count; i++) {
                var key = _keys[i];
                if (key.IsInList && (y < listTop() || y >= middleEnd())) { continue; }
                if (x >= key.X - 2 && x < key.X + key.Width + 2 && y >= topOf(key) - 1.5f && y < topOf(key) + key.Height + 1.5f) { return key; }
            }
            return null;
        }

        bool isOrange(Key key) => key.Act == Act.Pick && isOn(_families[_family].Voices[key.Number]);

        uint colorOf(Key key) {
            return key.Act switch {
                Act.Songs => _page == Page.Songs ? KEY_ON : KEY,
                Act.Sounds => _page == Page.Sounds ? KEY_ON : KEY,
                Act.Play => _desk.IsWanted ? PLAY_RED : KEY,
                Act.Reset => KEY_RESET,
                Act.Mute => !isUsed(key.Number) ? KEY_OFF : _synth.IsMuted(key.Number) ? RED : KEY,
                Act.Voice => isUsed(key.Number) ? KEY : KEY_OFF,
                Act.Pick => isOrange(key) ? ORANGE : KEY,
                _ => KEY,
            };
        }

        uint inkOf(Key key) {
            return key.Act switch {
                Act.Voice => _synth.IsChanged(key.Number) ? ORANGE : PAPER,
                Act.Mute => isUsed(key.Number) ? PAPER : DIM,
                Act.Pick => isOrange(key) ? INK : PAPER,
                _ => PAPER,
            };
        }

        void drawTracks(IPaper paper) {
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                var line = rowY(i) + rowHeight() / 2 + 5;
                var number = NUMBERS[i];
                paper.Text(number, 36 - paper.WidthOf(number, Face.Key, 14), line, Face.Key, 14, isUsed(i) ? QUIET : DIM);
                _names[i].DrawStill(paper, 43, line, PAPER);
                paper.Box(LEVEL_X, rowY(i) + (rowHeight() - LEVEL_HEIGHT) / 2, LEVEL_WIDTH, LEVEL_HEIGHT, 0, BLACK);
            }
        }

        void drawKey(IPaper paper, Key key) {
            var y = topOf(key);
            if (key.Act is Act.Song or Act.Sound) {
                var is_now = _files[key.Number] == (key.Act == Act.Song ? _phone.Song : _synth.SoundFontPath);
                paper.Box(key.X, y, key.Width, key.Height, 0, is_now || key == _touched ? LIST_ON : LIST);
                paper.Box(key.X + 14, y + key.Height / 2 - 2.5f, 20, 5, 0, is_now && (key.Act == Act.Sound || _desk.IsWanted) ? LAMP_ON : LAMP_OFF);
                if (is_now) { paper.Text("NOW", key.X + key.Width - 42, y + key.Height / 2 + 5, Face.Key, 13, QUIET); }
            } else {
                paper.Box(key.X, y, key.Width, key.Height + 2, 3, BLACK);
                paper.Box(key.X + 1, y + 1, key.Width - 2, key.Height - 2, 2, key == _pressed || key == _touched ? KEY_OFF : colorOf(key));
                paper.Box(key.X + 2, y + 1, key.Width - 4, 1, 0, KEY_EDGE);
            }
            if (key.Act is Act.Back or Act.Forward) { paper.Arrow(key.X + key.Width / 2 - 7, y + key.Height / 2 - 7, 14, key.Act == Act.Back, PAPER); }
            if (key.Long != null) {
                key.Long.DrawStill(paper, key.X + key.Inside, lineOf(key), inkOf(key), is_center: key.Act == Act.Pick);
            } else if (key.Name.Length > 0) {
                paper.Text(key.Name, key.X + (key.Width - paper.WidthOf(key.Name, Face.Key, key.Size)) / 2, lineOf(key), Face.Key, key.Size, inkOf(key));
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        sealed class Key {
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
