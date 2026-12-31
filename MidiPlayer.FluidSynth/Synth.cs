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
using System.Runtime.InteropServices;
using System.Threading;
using static MidiPlayer.FluidSynth.FluidLibrary;

namespace MidiPlayer.FluidSynth {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// one sound font, and the song that plays on it. nothing is made on the heap while a song plays: what a
    /// window shows is asked for by the window, and no event is sent to it.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class Synth : IDisposable {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const float SYNTH_GAIN = 0.5f;
        const int NOTE_OFF = 128;
        const int NOTE_ON = 144;
        const int PROGRAM_CHANGE = 192;
        const int CONTROL_CHANGE = 176;
        const int SYSTEM_EXCLUSIVE = 240;
        const int BANK_SELECT_MSB = 0;
        const int BANK_SELECT_LSB = 32;
        const int GEN_ATTENUATION = 48;
        const float SILENT = 1440f; // the most that the library takes away, in 0.1 dB
        const int AS_THE_SONG_SAYS = -1; // no voice of the player

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        public const int CHANNEL_COUNT = 16;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        // the callback takes none of the two. the first is taken before the second.
        readonly object _lock = new(); // a load holds it for long, so a window only tries to take it
        readonly object _player_lock = new(); // held for a moment alone
        readonly handle_midi_event_func_t _callback; // held here, since the library alone holds no object
        readonly Channel[] _channels = new Channel[CHANNEL_COUNT];
        readonly SoundFontReader _reader;
        readonly bool _has_driver;
        IntPtr _setting;
        IntPtr _synth;
        IntPtr _player;
        IntPtr _driver;
        int _sound_font_id = FLUID_FAILED;
        IReadOnlyList<Voice> _voices = Array.Empty<Voice>();

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        /// <summary>
        /// with no driver nothing is heard, and `Render` gives the sound. the chorus is not the same from one time to the
        /// next, so it is taken away only to put two sounds side by side.
        /// </summary>
        public Synth(bool has_driver = true, bool has_chorus = true) {
            for (var i = 0; i < CHANNEL_COUNT; i++) { _channels[i] = new Channel(); }
            _callback = handleEvent;
            _setting = new_fluid_settings();
            if (OperatingSystem.IsAndroid()) { fluid_settings_setstr(settings: _setting, name: "audio.driver", str: "opensles"); } // the one that was heard on a phone in April 2026
            fluid_settings_setint(settings: _setting, name: "player.reset-synth", val: 0); // Stop does it: here it would come on the thread of the sound, and say nothing
            _synth = new_fluid_synth(settings: _setting);
            if (_synth.IsZero()) { throw new InvalidOperationException("FluidSynth gives no synth."); }
            _reader = new SoundFontReader(setting: _setting, synth: _synth);
            fluid_synth_set_gain(synth: _synth, gain: SYNTH_GAIN);
            if (!has_chorus) { fluid_synth_set_chorus_on(synth: _synth, on: 0); }
            _has_driver = has_driver;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public string SoundFontPath { get; private set; } = string.Empty;

        /// <summary>
        /// the voices of the sound font, by bank and program.
        /// </summary>
        public IReadOnlyList<Voice> Voices {
            get => Volatile.Read(ref _voices);
        }

        public bool IsPlaying {
            get { lock (_player_lock) { return !_player.IsZero() && fluid_player_get_status(player: _player) == FLUID_PLAYER_PLAYING; } }
        }

        /// <summary>
        /// the song came to its end by itself.
        /// </summary>
        public bool IsEnded {
            get { lock (_player_lock) { return !_player.IsZero() && fluid_player_get_status(player: _player) > FLUID_PLAYER_PLAYING; } }
        }

        public int Tick {
            get { lock (_player_lock) { return _player.IsZero() ? 0 : fluid_player_get_current_tick(player: _player); } }
        }
        public int TotalTicks {
            get { lock (_player_lock) { return _player.IsZero() ? 0 : fluid_player_get_total_ticks(player: _player); } }
        }

        /// <summary>
        /// the voices of the synth that sound now.
        /// </summary>
        public int VoiceCount {
            get => fluid_synth_get_active_voice_count(synth: _synth);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal Properties [noun, adjective]

        internal int DriverTries { get; private set; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// takes the sound font in place of the one of now. a song that plays goes on with it, after a rest as long as
        /// the load. a file that is no sound font changes nothing.
        /// </summary>
        public bool OpenSoundFont(string path) {
            lock (_lock) {
                var id = _reader.Load(path: path);
                if (id == FLUID_FAILED) { return false; }
                if (_sound_font_id != FLUID_FAILED) { fluid_synth_sfunload(synth: _synth, id: _sound_font_id, reset_presets: true); }
                _sound_font_id = id;
                SoundFontPath = path;
                Volatile.Write(ref _voices, readVoices());
                foreach (var channel in _channels) {
                    if (channel.Wanted != AS_THE_SONG_SAYS && find(id: channel.Wanted) is null) { Volatile.Write(ref channel.Wanted, AS_THE_SONG_SAYS); }
                }
                foreach (var channel in _channels) { Interlocked.Increment(ref channel.Stamp); }
                Log.Info(target: $"loaded the sound font: {path}");
                return true;
            }
        }

        /// <summary>
        /// plays the song from its beginning, in place of the one of now.
        /// </summary>
        public bool Play(string path) {
            lock (_lock) {
                Stop();
                if (_sound_font_id == FLUID_FAILED) {
                    Log.Warn(target: "no sound font.");
                    return false;
                }
                var data = File.ReadAllBytes(path: path); // the library is given no name: it can not read each one
                if (data.Length < 4 || data[0] != 'M' || data[1] != 'T' || data[2] != 'h' || data[3] != 'd') {
                    Log.Error(target: $"not a midi file: {path}");
                    return false;
                }
                openDriver();
                var player = new_fluid_player(synth: _synth);
                fluid_player_set_playback_callback(player: player, handler: _callback, handler_data: _synth);
                if (fluid_player_add_mem(player: player, buffer: data, len: (nuint) data.Length) != FLUID_OK || fluid_player_play(player: player) != FLUID_OK) {
                    Log.Error(target: $"failed to load the midi file: {path}");
                    delete_fluid_player(player: player);
                    return false;
                }
                lock (_player_lock) { _player = player; }
                Log.Info(target: $"play: {path}");
                return true;
            }
        }

        public void Stop() {
            lock (_lock) {
                if (_player.IsZero()) { return; }
                lock (_player_lock) {
                    fluid_player_stop(player: _player);
                    delete_fluid_player(player: _player);
                    _player = IntPtr.Zero;
                }
                fluid_synth_system_reset(synth: _synth);
                foreach (var channel in _channels) {
                    Volatile.Write(ref channel.Held, 0);
                    channel.Taken = AS_THE_SONG_SAYS; // the reset gave each channel its first voice
                    Interlocked.Increment(ref channel.Stamp);
                }
            }
        }

        public bool IsSounding(int channel) {
            var state = _channels[channel];
            return Volatile.Read(ref state.Held) > 0 && !Volatile.Read(ref state.IsMuted);
        }

        /// <summary>
        /// the hardest hit of a note since the last time this was asked, 0 to 127.
        /// </summary>
        public int TakeHit(int channel) {
            return Interlocked.Exchange(ref _channels[channel].Hit, 0);
        }

        public bool IsMuted(int channel) {
            return Volatile.Read(ref _channels[channel].IsMuted);
        }

        /// <summary>
        /// a mute is heard at once. when it is taken away, the channel comes back with its next note. it stays over a stop.
        /// </summary>
        public void SetMute(int channel, bool is_muted) {
            var state = _channels[channel];
            if (state.IsMuted == is_muted) { return; }
            if (is_muted) {
                Volatile.Write(ref state.IsMuted, true);
                fluid_synth_set_gen(synth: _synth, chan: channel, param: GEN_ATTENUATION, value: SILENT); // the library goes there in steps, so no click is heard
            } else {
                fluid_synth_all_sounds_off(synth: _synth, chan: channel); // what is left of the notes from before, which no one hears
                fluid_synth_set_gen(synth: _synth, chan: channel, param: GEN_ATTENUATION, value: 0f);
                Volatile.Write(ref state.IsMuted, false);
            }
        }

        public bool IsChanged(int channel) {
            return Volatile.Read(ref _channels[channel].Wanted) != AS_THE_SONG_SAYS;
        }

        /// <summary>
        /// the channel plays with this voice from its next note on, whatever the song says.
        /// </summary>
        public void SetVoice(int channel, Voice voice) {
            Volatile.Write(ref _channels[channel].Wanted, voice.ID);
            Interlocked.Increment(ref _channels[channel].Stamp);
        }

        /// <summary>
        /// no mute and no voice of the player: all is as the song says.
        /// </summary>
        public void Restore() {
            for (var i = 0; i < CHANNEL_COUNT; i++) {
                SetMute(channel: i, is_muted: false);
                Volatile.Write(ref _channels[i].Wanted, AS_THE_SONG_SAYS);
                Interlocked.Increment(ref _channels[i].Stamp);
            }
        }

        /// <summary>
        /// the name that the sound font has for the sound of the channel.
        /// </summary>
        public string VoiceOf(int channel) {
            return read(channel: channel).Voice;
        }

        public int BankOf(int channel) {
            return read(channel: channel).Bank;
        }

        public int ProgramOf(int channel) {
            return read(channel: channel).Program;
        }

        /// <summary>
        /// makes the next part of the sound, for a synth with no driver.
        /// </summary>
        public void Render(float[] left, float[] right) {
            fluid_synth_write_float(synth: _synth, len: left.Length, lout: left, loff: 0, lincr: 1, rout: right, roff: 0, rincr: 1);
        }

        public void Dispose() {
            lock (_lock) {
                if (_synth.IsZero()) { return; }
                Stop();
                if (!_driver.IsZero()) { delete_fluid_audio_driver(driver: _driver); }
                delete_fluid_synth(synth: _synth);
                delete_fluid_settings(settings: _setting);
                _driver = _synth = _setting = IntPtr.Zero;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal Methods [verb]

        /// <summary>
        /// what the library itself has on the channel now.
        /// </summary>
        internal string HeldVoiceOf(int channel) {
            var held = fluid_synth_get_channel_preset(synth: _synth, chan: channel);
            return held.IsZero() ? string.Empty : Marshal.PtrToStringUTF8(fluid_preset_get_name(preset: held)) ?? string.Empty;
        }

        /// <summary>
        /// what the channel would have with no voice of the player.
        /// </summary>
        internal string SongVoiceOf(int channel) {
            var state = _channels[channel];
            return state.Taken == AS_THE_SONG_SAYS ? HeldVoiceOf(channel: channel) : find(id: state.Song)?.Name ?? string.Empty;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        // with the first song, and not before: a load of a sound font holds the library for seconds, and an open way out has no sound to give then.
        void openDriver() {
            if (!_has_driver || !_driver.IsZero()) { return; }
            DriverTries++;
            var from = Environment.TickCount64;
            _driver = new_fluid_audio_driver(settings: _setting, synth: _synth);
            if (_driver.IsZero()) { Log.Error(target: "no way out for the sound."); } else { Log.Info(target: $"opened the way out for the sound in {Environment.TickCount64 - from} ms."); }
        }

        // on the thread of the sound: it takes no lock and makes nothing on the heap.
        int handleEvent(IntPtr data, IntPtr evt) {
            var type = fluid_midi_event_get_type(evt: evt);
            if (type == SYSTEM_EXCLUSIVE) { // it may be a reset of all
                for (var i = 0; i < CHANNEL_COUNT; i++) { giveBack(channel: i); }
                var answer = fluid_synth_handle_midi_event(data: data, evt: evt);
                foreach (var each in _channels) { Interlocked.Increment(ref each.Stamp); }
                return answer;
            }
            var channel = fluid_midi_event_get_channel(evt: evt);
            if ((uint) channel >= CHANNEL_COUNT) { return fluid_synth_handle_midi_event(data: data, evt: evt); }
            var state = _channels[channel];
            var is_note = type == NOTE_ON && fluid_midi_event_get_velocity(evt: evt) > 0;
            var is_voice = type == PROGRAM_CHANGE || type == CONTROL_CHANGE && fluid_midi_event_get_control(evt: evt) is BANK_SELECT_MSB or BANK_SELECT_LSB;
            if (is_note && Volatile.Read(ref state.IsMuted)) { return FLUID_OK; }
            if (is_note) { takeVoice(channel: channel); }
            if (is_voice) { giveBack(channel: channel); } // the song says it to its own voice; the next note takes that of the player again
            var result = fluid_synth_handle_midi_event(data: data, evt: evt); // before the rest, so a window never reads the sound before it is changed
            switch (type) {
                case NOTE_ON when is_note:
                    state.Hold(key: fluid_midi_event_get_key(evt: evt), is_down: true);
                    if (fluid_midi_event_get_velocity(evt: evt) > state.Hit) { Volatile.Write(ref state.Hit, fluid_midi_event_get_velocity(evt: evt)); }
                    break;
                case NOTE_ON:
                case NOTE_OFF:
                    state.Hold(key: fluid_midi_event_get_key(evt: evt), is_down: false);
                    break;
            }
            if (is_voice) { Interlocked.Increment(ref state.Stamp); }
            return result;
        }

        // on the thread of the sound: the one place that puts a voice of the player on a channel, so no lock is wanted.
        void takeVoice(int channel) {
            var state = _channels[channel];
            var wanted = Volatile.Read(ref state.Wanted);
            if (wanted == state.Taken) { return; }
            giveBack(channel: channel);
            if (wanted == AS_THE_SONG_SAYS) { return; }
            fluid_synth_get_program(synth: _synth, chan: channel, sfont_id: out _, bank_num: out var song_bank, preset_num: out var song_program);
            var (bank, program) = Voice.NumbersOf(id: wanted);
            if (fluid_synth_program_select(synth: _synth, chan: channel, sfont_id: _sound_font_id, bank_num: bank, preset_num: program) != FLUID_OK) { return; } // a sound font is on its way: the next note tries again
            state.Song = Voice.IDOf(bank: song_bank, program: song_program);
            Volatile.Write(ref state.Taken, wanted);
        }

        // on the thread of the sound: puts the voice of the song on the channel again.
        void giveBack(int channel) {
            var state = _channels[channel];
            if (state.Taken == AS_THE_SONG_SAYS) { return; }
            var (bank, program) = Voice.NumbersOf(id: state.Song);
            fluid_synth_bank_select(synth: _synth, chan: channel, bank: bank);
            fluid_synth_program_change(synth: _synth, chan: channel, program: program);
            Volatile.Write(ref state.Taken, AS_THE_SONG_SAYS);
            Interlocked.Increment(ref state.Stamp);
        }

        Voice? find(int id) {
            var voices = Voices;
            for (var i = 0; i < voices.Count; i++) {
                if (voices[i].ID == id) { return voices[i]; }
            }
            return null;
        }

        IReadOnlyList<Voice> readVoices() {
            var voices = new List<Voice>();
            var font = fluid_synth_get_sfont_by_id(synth: _synth, id: _sound_font_id);
            fluid_sfont_iteration_start(sfont: font);
            for (var held = fluid_sfont_iteration_next(sfont: font); !held.IsZero(); held = fluid_sfont_iteration_next(sfont: font)) {
                voices.Add(new Voice(bank: fluid_preset_get_banknum(preset: held), program: fluid_preset_get_num(preset: held), name: Marshal.PtrToStringUTF8(fluid_preset_get_name(preset: held))?.Trim() ?? string.Empty));
            }
            voices.Sort((x, y) => x.ID.CompareTo(y.ID));
            return voices;
        }

        // the library is asked only when something was changed, since its answer makes a text on the heap.
        Channel read(int channel) {
            var state = _channels[channel];
            if (Volatile.Read(ref state.Stamp) == state.ReadStamp) { return state; }
            var known = Volatile.Read(ref state.Wanted); // that of the player, or that of the song while the library still has that of the player
            if (known == AS_THE_SONG_SAYS && Volatile.Read(ref state.Taken) != AS_THE_SONG_SAYS) { known = state.Song; }
            if (known != AS_THE_SONG_SAYS && find(id: known) is Voice voice) {
                state.ReadStamp = Volatile.Read(ref state.Stamp);
                (state.Voice, state.Bank, state.Program) = (voice.Name, voice.Bank, voice.Program);
                return state;
            }
            if (!Monitor.TryEnter(_lock)) { return state; } // a load may hold it for long: what was read last is given
            try {
                state.ReadStamp = Volatile.Read(ref state.Stamp);
                var held = _synth.IsZero() ? IntPtr.Zero : fluid_synth_get_channel_preset(synth: _synth, chan: channel);
                state.Voice = held.IsZero() ? string.Empty : Marshal.PtrToStringUTF8(fluid_preset_get_name(preset: held)) ?? string.Empty;
                state.Bank = held.IsZero() ? 0 : fluid_preset_get_banknum(preset: held);
                state.Program = held.IsZero() ? 0 : fluid_preset_get_num(preset: held);
                return state;
            } finally {
                Monitor.Exit(_lock);
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        sealed class Channel {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // Fields

            readonly bool[] _keys = new bool[128];

            ///////////////////////////////////////////////////////////////////////////////////////////
            // internal Fields

            // by the thread of the sound
            internal int Held;
            internal int Stamp = 1; // goes up when the sound may be another one
            internal int Hit;
            internal int Taken = AS_THE_SONG_SAYS; // the voice of the player that the library has now
            internal int Song; // the voice of the song, while one of the player is in its place
            // by the thread of the window, and read by that of the sound
            internal bool IsMuted;
            internal int Wanted = AS_THE_SONG_SAYS; // the voice of the player
            // by the thread of the window
            internal int ReadStamp;
            internal string Voice = string.Empty;
            internal int Bank;
            internal int Program;

            ///////////////////////////////////////////////////////////////////////////////////////////
            // internal Methods [verb]

            // a key that goes down two times is one key: it goes up one time.
            internal void Hold(int key, bool is_down) {
                if (Held == 0) { Array.Clear(_keys); } // after a stop too
                if (_keys[key & 127] == is_down) { return; }
                _keys[key & 127] = is_down;
                Held += is_down ? 1 : -1;
            }
        }
    }
}
