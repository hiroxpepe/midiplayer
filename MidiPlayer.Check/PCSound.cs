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
using System.Runtime.InteropServices;
using System.Threading;

namespace MidiPlayer.Check {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// hears what the PC gives to its speaker (WASAPI, loopback). Windows only. it changes nothing on the PC.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class PCSound : IDisposable {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int RENDER = 0; // the way out, and not a microphone
        const int CONSOLE = 0;
        const int ALL_CONTEXTS = 23;
        const int SHARED = 0;
        const int LOOPBACK = 0x00020000;
        const long BUFFER = 5_000_000; // half a second, in units of 100 ns
        const int SILENT = 2;
        const int WAIT_MILLISECONDS = 5;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly IAudioClient _sound;
        readonly IAudioCaptureClient _capture;
        readonly int _channels;
        readonly List<float> _heard = new();
        readonly Thread _thread;
        volatile bool _is_wanted = true;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public PCSound() {
            var devices = (IMMDeviceEnumerator) Activator.CreateInstance(type: Type.GetTypeFromCLSID(clsid: new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            check(result: devices.GetDefaultAudioEndpoint(flow: RENDER, role: CONSOLE, device: out var device));
            Name = nameOf(device: device);
            var volume = (IAudioEndpointVolume) open(device: device, id: typeof(IAudioEndpointVolume).GUID);
            check(result: volume.GetMasterVolumeLevelScalar(level: out var level));
            check(result: volume.GetMute(is_muted: out var is_muted));
            Volume = level;
            IsMuted = is_muted != 0;
            _sound = (IAudioClient) open(device: device, id: typeof(IAudioClient).GUID);
            check(result: _sound.GetMixFormat(format: out var format));
            _channels = Marshal.ReadInt16(ptr: format, ofs: 2);
            Rate = Marshal.ReadInt32(ptr: format, ofs: 4);
            var bits = Marshal.ReadInt16(ptr: format, ofs: 14);
            if (bits != 32) { throw new NotSupportedException($"the mix of the PC has {bits} bits."); } // Windows mixes in floats
            check(result: _sound.Initialize(mode: SHARED, flags: LOOPBACK, buffer: BUFFER, period: 0, format: format, session: IntPtr.Zero));
            Marshal.FreeCoTaskMem(ptr: format);
            var id = typeof(IAudioCaptureClient).GUID;
            check(result: _sound.GetService(id: ref id, service: out var capture));
            _capture = (IAudioCaptureClient) capture;
            check(result: _sound.Start());
            _thread = new Thread(hear) { IsBackground = true };
            _thread.Start();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Interfaces

        // the order of the methods is that of Windows, and those that are not used stand for their place
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IntPtr devices);

            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int Activate(ref Guid id, int context, IntPtr setting, [MarshalAs(UnmanagedType.IUnknown)] out object result);

            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int GetCount(out int many);

            [PreserveSig] int GetAt(int index, out PropertyKey key);

            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int Initialize(int mode, int flags, long buffer, long period, IntPtr format, IntPtr session);

            [PreserveSig] int GetBufferSize(out int frames);

            [PreserveSig] int GetStreamLatency(out long time);

            [PreserveSig] int GetCurrentPadding(out int frames);

            [PreserveSig] int IsFormatSupported(int mode, IntPtr format, out IntPtr near);

            [PreserveSig] int GetMixFormat(out IntPtr format);

            [PreserveSig] int GetDevicePeriod(out long usual, out long least);

            [PreserveSig] int Start();

            [PreserveSig] int Stop();

            [PreserveSig] int Reset();

            [PreserveSig] int SetEventHandle(IntPtr handle);

            [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long place, out long time);

            [PreserveSig] int ReleaseBuffer(int frames);

            [PreserveSig] int GetNextPacketSize(out int frames);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // private Methods [verb]

            [PreserveSig] int RegisterControlChangeNotify(IntPtr receiver);

            [PreserveSig] int UnregisterControlChangeNotify(IntPtr receiver);

            [PreserveSig] int GetChannelCount(out int many);

            [PreserveSig] int SetMasterVolumeLevel(float level, IntPtr context);

            [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);

            [PreserveSig] int GetMasterVolumeLevel(out float level);

            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);

            [PreserveSig] int SetChannelVolumeLevel(int channel, float level, IntPtr context);

            [PreserveSig] int SetChannelVolumeLevelScalar(int channel, float level, IntPtr context);

            [PreserveSig] int GetChannelVolumeLevel(int channel, out float level);

            [PreserveSig] int GetChannelVolumeLevelScalar(int channel, out float level);

            [PreserveSig] int SetMute(int is_muted, IntPtr context);

            [PreserveSig] int GetMute(out int is_muted);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        /// <summary>
        /// the name of the speaker.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// that of the PC, up to 1. what is heard here is taken before it.
        /// </summary>
        public float Volume { get; }

        public bool IsMuted { get; }
        public int Rate { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// ends the hearing and gives all of it, in one channel.
        /// </summary>
        public float[] Stop() {
            if (_is_wanted) {
                _is_wanted = false;
                _thread.Join();
                _sound.Stop();
            }
            return _heard.ToArray();
        }

        public void Dispose() {
            Stop();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static object open(IMMDevice device, Guid id) {
            check(result: device.Activate(id: ref id, context: ALL_CONTEXTS, setting: IntPtr.Zero, result: out var result));
            return result;
        }

        static string nameOf(IMMDevice device) {
            check(result: device.OpenPropertyStore(access: 0, store: out var store));
            var key = new PropertyKey { ID = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Number = 14 };
            check(result: store.GetValue(key: ref key, value: out var value));
            var name = Marshal.PtrToStringUni(ptr: value.Pointer) ?? string.Empty;
            PropVariantClear(value: ref value);
            return name;
        }

        static void check(int result) => Marshal.ThrowExceptionForHR(errorCode: result);

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant value);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void hear() {
            var values = Array.Empty<float>();
            while (_is_wanted) {
                while (_capture.GetNextPacketSize(frames: out var next) == 0 && next > 0) {
                    if (_capture.GetBuffer(data: out var data, frames: out var frames, flags: out var flags, place: out _, time: out _) != 0) { break; }
                    var many = (int) frames * _channels;
                    if (values.Length < many) { values = new float[many]; }
                    if ((flags & SILENT) != 0) { Array.Clear(values, 0, many); } else { Marshal.Copy(source: data, destination: values, startIndex: 0, length: many); }
                    for (var i = 0; i < many; i += _channels) { _heard.Add(_channels > 1 ? (values[i] + values[i + 1]) / 2 : values[i]); }
                    _capture.ReleaseBuffer(frames: frames);
                }
                Thread.Sleep(WAIT_MILLISECONDS);
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // inner Classes

        struct PropertyKey {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // internal Fields

            internal Guid ID;
            internal int Number;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVariant {
            ///////////////////////////////////////////////////////////////////////////////////////////
            // internal Fields

            [FieldOffset(0)] internal short Kind;
            [FieldOffset(8)] internal IntPtr Pointer;
        }
    }
}
