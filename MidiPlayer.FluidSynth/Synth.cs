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
using System.Runtime.InteropServices;
using System.Threading;

using static NativeFuncs.Fluidsynth;

namespace MidiPlayer {
    /// <summary>
    /// one sound font, and the song that plays on it. nothing is made on the heap while a song plays: what a
    /// window shows is asked for by the window, and no event is sent to it.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class Synth : IDisposable {
#nullable enable

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        public const int CHANNEL_COUNT = 16;

        const float SYNTH_GAIN = 0.5f;

        const int NOTE_OFF = 128;
        const int NOTE_ON = 144;
        const int PROGRAM_CHANGE = 192;
        const int CONTROL_CHANGE = 176;

        const int BANK_SELECT_MSB = 0;
        const int BANK_SELECT_LSB = 32;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        // the callback takes none of the two. the first is taken before the second.
        readonly object _lock = new(); // a load holds it for long, so a window only tries to take it

        readonly object _player_lock = new(); // held for a moment alone

        readonly handle_midi_event_func_t _callback; // held here, since the library alone holds no object

        readonly Channel[] _channels = new Channel[CHANNEL_COUNT];

        readonly SoundFontReader _reader;

        IntPtr _setting;

        IntPtr _synth;

        IntPtr _player;

        IntPtr _driver;

        int _sound_font_id = FLUID_FAILED;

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
            if (OperatingSystem.IsAndroid()) { fluid_settings_setstr(_setting, "audio.driver", "opensles"); } // the one that was heard on a phone in April 2026
            _synth = new_fluid_synth(_setting);
            if (_synth.IsZero()) { throw new InvalidOperationException("FluidSynth gives no synth."); }
            _reader = new SoundFontReader(setting: _setting, synth: _synth);
            fluid_synth_set_gain(_synth, SYNTH_GAIN);
            if (!has_chorus) { fluid_synth_set_chorus_on(_synth, 0); }
            if (!has_driver) { return; }
            _driver = new_fluid_audio_driver(_setting, _synth);
            if (_driver.IsZero()) { Log.Error("no way out for the sound."); }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective] 

        public string SoundFontPath { get; private set; } = string.Empty;

        public bool IsPlaying {
            get { lock (_player_lock) { return !_player.IsZero() && fluid_player_get_status(_player) == FLUID_PLAYER_PLAYING; } }
        }

        /// <summary>
        /// the song came to its end by itself.
        /// </summary>
        public bool IsEnded {
            get { lock (_player_lock) { return !_player.IsZero() && fluid_player_get_status(_player) > FLUID_PLAYER_PLAYING; } }
        }

        public int Tick {
            get { lock (_player_lock) { return _player.IsZero() ? 0 : fluid_player_get_current_tick(_player); } }
        }

        public int TotalTicks {
            get { lock (_player_lock) { return _player.IsZero() ? 0 : fluid_player_get_total_ticks(_player); } }
        }

        /// <summary>
        /// the voices of the synth that sound now.
        /// </summary>
        public int VoiceCount {
            get => fluid_synth_get_active_voice_count(_synth);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb, verb phrases]

        /// <summary>
        /// takes the sound font in place of the one of now. a song that plays goes on with it, after a rest as long as
        /// the load. a file that is no sound font changes nothing.
        /// </summary>
        public bool OpenSoundFont(string path) {
            lock (_lock) {
                var id = _reader.Load(path: path);
                if (id == FLUID_FAILED) { return false; }
                if (_sound_font_id != FLUID_FAILED) { fluid_synth_sfunload(_synth, _sound_font_id, true); }
                _sound_font_id = id;
                SoundFontPath = path;
                foreach (var channel in _channels) { Interlocked.Increment(ref channel.Stamp); }
                Log.Info($"loaded the sound font: {path}");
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
                    Log.Warn("no sound font.");
                    return false;
                }
                var data = File.ReadAllBytes(path: path); // the library is given no name: it can not read each one
                if (data.Length < 4 || data[0] != 'M' || data[1] != 'T' || data[2] != 'h' || data[3] != 'd') {
                    Log.Error($"not a midi file: {path}");
                    return false;
                }
                var player = new_fluid_player(_synth);
                fluid_player_set_playback_callback(player, _callback, _synth);
                if (fluid_player_add_mem(player, data, (nuint) data.Length) != FLUID_OK || fluid_player_play(player) != FLUID_OK) {
                    Log.Error($"failed to load the midi file: {path}");
                    delete_fluid_player(player);
                    return false;
                }
                lock (_player_lock) { _player = player; }
                Log.Info($"play: {path}");
                return true;
            }
        }

        public void Stop() {
            lock (_lock) {
                if (_player.IsZero()) { return; }
                lock (_player_lock) {
                    fluid_player_stop(_player);
                    delete_fluid_player(_player);
                    _player = IntPtr.Zero;
                }
                fluid_synth_system_reset(_synth);
                foreach (var channel in _channels) {
                    Volatile.Write(ref channel.Held, 0);
                    Interlocked.Increment(ref channel.Stamp);
                }
            }
        }

        public bool IsSounding(int channel) {
            return Volatile.Read(ref _channels[channel].Held) > 0;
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
            fluid_synth_write_float(_synth, left.Length, left, 0, 1, right, 0, 1);
        }

        public void Dispose() {
            lock (_lock) {
                if (_synth.IsZero()) { return; }
                Stop();
                if (!_driver.IsZero()) { delete_fluid_audio_driver(_driver); }
                delete_fluid_synth(_synth);
                delete_fluid_settings(_setting);
                _driver = _synth = _setting = IntPtr.Zero;
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        // on the thread of the sound: it takes no lock and makes nothing on the heap.
        int handleEvent(IntPtr data, IntPtr evt) {
            var result = fluid_synth_handle_midi_event(data, evt); // first, so a window never reads the sound before it is changed
            var channel = fluid_midi_event_get_channel(evt);
            if ((uint) channel >= CHANNEL_COUNT) { return result; }
            var state = _channels[channel];
            switch (fluid_midi_event_get_type(evt)) {
                case NOTE_ON when fluid_midi_event_get_velocity(evt) > 0:
                    state.Hold(key: fluid_midi_event_get_key(evt), is_down: true);
                    break;
                case NOTE_ON:
                case NOTE_OFF:
                    state.Hold(key: fluid_midi_event_get_key(evt), is_down: false);
                    break;
                case PROGRAM_CHANGE:
                case CONTROL_CHANGE when fluid_midi_event_get_control(evt) is BANK_SELECT_MSB or BANK_SELECT_LSB:
                    Interlocked.Increment(ref state.Stamp);
                    break;
            }
            return result;
        }

        // the library is asked only when something was changed, since its answer makes a text on the heap.
        Channel read(int channel) {
            var state = _channels[channel];
            if (Volatile.Read(ref state.Stamp) == state.ReadStamp || !Monitor.TryEnter(_lock)) { return state; } // a load may hold it for long: what was read last is given
            try {
                state.ReadStamp = Volatile.Read(ref state.Stamp);
                var preset = _synth.IsZero() ? IntPtr.Zero : fluid_synth_get_channel_preset(_synth, channel);
                state.Voice = preset.IsZero() ? string.Empty : Marshal.PtrToStringUTF8(fluid_preset_get_name(preset)) ?? string.Empty;
                state.Bank = preset.IsZero() ? 0 : fluid_preset_get_banknum(preset);
                state.Program = preset.IsZero() ? 0 : fluid_preset_get_num(preset);
                return state;
            } finally {
                Monitor.Exit(_lock);
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        sealed class Channel {
            // by the thread of the sound
            readonly bool[] _keys = new bool[128];
            internal int Held;
            internal int Stamp = 1; // goes up when the sound may be another one

            // by the thread of the window
            internal int ReadStamp;
            internal string Voice = string.Empty;
            internal int Bank;
            internal int Program;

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
