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
using System.Reflection;
using System.Runtime.InteropServices;
using void_ptr = System.IntPtr;
using fluid_settings_t = System.IntPtr;
using fluid_synth_t = System.IntPtr;
using fluid_audio_driver_t = System.IntPtr;
using fluid_player_t = System.IntPtr;
using fluid_midi_event_t = System.IntPtr;

namespace MidiPlayer.FluidSynth {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // internal Classes

    /// <summary>
    /// class for Fluidsynth API definitions.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    internal static class FluidLibrary {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string LIBLARY = "fluidsynth"; // the file of each platform is found by resolve
        const UnmanagedType LPSTR = UnmanagedType.LPStr;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        internal const int FLUID_OK = 0;
        internal const int FLUID_FAILED = -1;
        internal const int FLUID_PLAYER_PLAYING = 1; // a number over this one: done

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // static Constructor

        static FluidLibrary() {
            NativeLibrary.SetDllImportResolver(assembly: typeof(FluidLibrary).Assembly, resolver: resolve);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal Delegate

        internal delegate int handle_midi_event_func_t(void_ptr data, fluid_midi_event_t evt);

        // the numbers of a place in a file are 32 bits on Windows and 64 elsewhere, by the version. a file is under 2 GB, so
        // the low half is taken, and the answer is given in 64.
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void_ptr sfloader_open_t(void_ptr name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int sfloader_read_t(void_ptr buffer, int count, void_ptr handle);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int sfloader_seek_t(void_ptr handle, int offset, int origin);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate long sfloader_tell_t(void_ptr handle);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int sfloader_close_t(void_ptr handle);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal static Methods [verb]

        [DllImport(LIBLARY)]
        internal static extern fluid_settings_t new_fluid_settings();

        [DllImport(LIBLARY)]
        internal static extern void delete_fluid_settings(fluid_settings_t settings);

        [DllImport(LIBLARY)]
        internal static extern fluid_synth_t new_fluid_synth(fluid_settings_t settings);

        [DllImport(LIBLARY)]
        internal static extern void delete_fluid_synth(fluid_synth_t synth);

        [DllImport(LIBLARY)]
        internal static extern fluid_audio_driver_t new_fluid_audio_driver(fluid_settings_t settings, fluid_synth_t synth);

        [DllImport(LIBLARY)]
        internal static extern void delete_fluid_audio_driver(fluid_audio_driver_t driver);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_sfload(fluid_synth_t synth, [MarshalAs(LPSTR)] string path, bool reset_presets);

        [DllImport(LIBLARY)]
        internal static extern int fluid_is_soundfont([MarshalAs(LPSTR)] string path); // 1 or 0

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_noteon(fluid_synth_t synth, int chan, int key, int vel);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_noteoff(fluid_synth_t synth, int chan, int key);

        [DllImport(LIBLARY)]
        internal static extern void fluid_synth_set_gain(fluid_synth_t synth, float gain);

        [DllImport(LIBLARY)]
        internal static extern fluid_player_t new_fluid_player(fluid_synth_t synth);

        [DllImport(LIBLARY)]
        internal static extern int delete_fluid_player(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_add(fluid_player_t player, [MarshalAs(LPSTR)] string midifile);

        [DllImport(LIBLARY)]
        internal static extern int fluid_is_midifile([MarshalAs(LPSTR)] string path); // 1 or 0

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_play(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_join(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_stop(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_set_playback_callback(fluid_player_t player, handle_midi_event_func_t handler, void_ptr handler_data);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_handle_midi_event(void_ptr data, fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_program_change(fluid_synth_t synth, int chan, int program);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_cc(fluid_synth_t synth, int chan, int ctrl, int val);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_type(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_channel(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_key(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_velocity(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_control(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_value(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern int fluid_midi_event_get_program(fluid_midi_event_t evt);

        [DllImport(LIBLARY)]
        internal static extern void_ptr new_fluid_defsfloader(fluid_settings_t settings);

        [DllImport(LIBLARY)]
        internal static extern int fluid_sfloader_set_callbacks(void_ptr loader, sfloader_open_t open, sfloader_read_t read, sfloader_seek_t seek, sfloader_tell_t tell, sfloader_close_t close);

        [DllImport(LIBLARY)]
        internal static extern void fluid_synth_add_sfloader(fluid_synth_t synth, void_ptr loader);

        [DllImport(LIBLARY)]
        internal static extern int fluid_settings_setstr(fluid_settings_t settings, [MarshalAs(LPSTR)] string name, [MarshalAs(LPSTR)] string str);

        [DllImport(LIBLARY)]
        internal static extern void fluid_synth_set_chorus_on(fluid_synth_t synth, int on);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_sfunload(fluid_synth_t synth, int id, bool reset_presets);

        [DllImport(LIBLARY)]
        internal static extern int fluid_settings_setint(fluid_settings_t settings, [MarshalAs(LPSTR)] string name, int val);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_all_sounds_off(fluid_synth_t synth, int chan);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_set_gen(fluid_synth_t synth, int chan, int param, float value);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_program_select(fluid_synth_t synth, int chan, int sfont_id, int bank_num, int preset_num);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_bank_select(fluid_synth_t synth, int chan, int bank);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_get_program(fluid_synth_t synth, int chan, out int sfont_id, out int bank_num, out int preset_num);

        [DllImport(LIBLARY)]
        internal static extern void_ptr fluid_synth_get_sfont_by_id(fluid_synth_t synth, int id);

        [DllImport(LIBLARY)]
        internal static extern void fluid_sfont_iteration_start(void_ptr sfont);

        [DllImport(LIBLARY)]
        internal static extern void_ptr fluid_sfont_iteration_next(void_ptr sfont);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_system_reset(fluid_synth_t synth);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_get_active_voice_count(fluid_synth_t synth);

        [DllImport(LIBLARY)]
        internal static extern int fluid_synth_write_float(fluid_synth_t synth, int len, float[] lout, int loff, int lincr, float[] rout, int roff, int rincr);

        [DllImport(LIBLARY)]
        internal static extern void_ptr fluid_synth_get_channel_preset(fluid_synth_t synth, int chan);

        [DllImport(LIBLARY)]
        internal static extern void_ptr fluid_preset_get_name(void_ptr preset);

        [DllImport(LIBLARY)]
        internal static extern int fluid_preset_get_banknum(void_ptr preset);

        [DllImport(LIBLARY)]
        internal static extern int fluid_preset_get_num(void_ptr preset);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_add_mem(fluid_player_t player, byte[] buffer, nuint len);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_get_status(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_get_current_tick(fluid_player_t player);

        [DllImport(LIBLARY)]
        internal static extern int fluid_player_get_total_ticks(fluid_player_t player);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static IntPtr resolve(string name, Assembly assembly, DllImportSearchPath? path) {
            if (name != LIBLARY) { return IntPtr.Zero; }
            if (OperatingSystem.IsWindows()) {
                // what the library needs is in the same folder and in that of the system: with the first alone, Windows does not look in the second.
                return NativeLibrary.Load(libraryName: Path.Combine(AppContext.BaseDirectory, "libs", "libfluidsynth-2.dll"), assembly: assembly, searchPath: DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.SafeDirectories);
            }
            return NativeLibrary.Load(libraryName: OperatingSystem.IsAndroid() ? "libfluidsynth.so" : "libfluidsynth.so.3", assembly: assembly, searchPath: path);
        }
    }
}

// fluid_midi_event_type
// NOTE_OFF       = 128
// NOTE_ON        = 144
// CONTROL_CHANGE = 176
// PROGRAM_CHANGE = 192

// fluid_midi_control_chang
// BANK_SELECT_MSB =  0
// DATA_ENTRY_MSB  =  6
// VOLUME_MSB      =  7
// PAN_MSB         = 10
// EXPRESSION_MSB  = 11
// BANK_SELECT_LSB = 32
// DATA_ENTRY_LSB  = 38
