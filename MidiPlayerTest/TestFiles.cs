
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MidiPlayerTest {
    /// <summary>
    /// makes the small files of the tests, so no file of a song or of a sound font is in the repository.
    /// </summary>
    static class TestFiles {
#nullable enable

        /// <summary>
        /// a track: its events, and the end of the track. each event begins with the ticks before it.
        /// </summary>
        internal static byte[] Track(params byte[][] events) {
            var body = events.SelectMany(x => x).Concat(new byte[] { 0, 0xFF, 0x2F, 0 }).ToArray();
            return Encoding.ASCII.GetBytes("MTrk").Concat(big(body.Length, 4)).Concat(body).ToArray();
        }

        internal static byte[] Name(byte[] text) => new byte[] { 0, 0xFF, 0x03, (byte) text.Length }.Concat(text).ToArray();

        internal static byte[] Name(string text) => Name(Encoding.UTF8.GetBytes(text));

        /// <summary>
        /// 480 ticks for a quarter, so one second is 960 ticks when no tempo is given.
        /// </summary>
        internal static byte[] Song(params byte[][] tracks) =>
            Encoding.ASCII.GetBytes("MThd").Concat(big(6, 4)).Concat(big(1, 2)).Concat(big(tracks.Length, 2)).Concat(big(480, 2)).Concat(tracks.SelectMany(x => x)).ToArray();

        /// <summary>
        /// a sound font with one looped wave, and one preset for each given bank and program.
        /// </summary>
        internal static byte[] SoundFont(params (int bank, int program, string name)[] presets) {
            const int WAVE = 100;
            var wave = Enumerable.Range(0, WAVE * 4).Select(x => (short) (20000 * Math.Sin(2 * Math.PI * x / WAVE))).Concat(new short[46]);
            var info = list("INFO", chunk("ifil", shorts(2, 1)), chunk("isng", text("EMU8000", 8)), chunk("INAM", text("test", 6)));
            var sdta = list("sdta", chunk("smpl", wave.SelectMany(BitConverter.GetBytes).ToArray()));
            var phdr = presets.OrderBy(x => x.bank).ThenBy(x => x.program).Append((bank: 0, program: 0, name: "EOP")).SelectMany((x, i) => text(x.name, 20).Concat(shorts(x.program, x.bank, i)).Concat(new byte[12]));
            var pbag = Enumerable.Range(0, presets.Length + 1).SelectMany(i => shorts(i, 0));
            var pgen = Enumerable.Range(0, presets.Length).SelectMany(_ => shorts(41, 0)).Concat(shorts(0, 0));
            var inst = text("wave", 20).Concat(shorts(0)).Concat(text("EOI", 20)).Concat(shorts(1));
            var igen = shorts(54, 1, 53, 0, 0, 0);
            var shdr = text("wave", 20).Concat(ints(0, WAVE * 4, WAVE, WAVE * 3, 44100)).Concat(new byte[] { 69, 0 }).Concat(shorts(0, 1)).Concat(text("EOS", 20)).Concat(new byte[26]);
            var pdta = list("pdta", chunk("phdr", phdr.ToArray()), chunk("pbag", pbag.ToArray()), chunk("pmod", new byte[10]), chunk("pgen", pgen.ToArray()),
                chunk("inst", inst.ToArray()), chunk("ibag", shorts(0, 0, 2, 0)), chunk("imod", new byte[10]), chunk("igen", igen), chunk("shdr", shdr.ToArray()));
            var body = text("sfbk", 4).Concat(info).Concat(sdta).Concat(pdta).ToArray();
            return chunk("RIFF", body);
        }

        internal static string Write(string name, byte[] data) {
            var path = Path.Combine(Path.GetTempPath(), "midiplayer_test_" + Guid.NewGuid().ToString("N") + "_" + name);
            File.WriteAllBytes(path, data);
            return path;
        }

        static byte[] list(string name, params byte[][] parts) => chunk("LIST", text(name, 4).Concat(parts.SelectMany(x => x)).ToArray());
        static byte[] chunk(string name, byte[] data) => text(name, 4).Concat(ints(data.Length)).Concat(data).Concat(new byte[data.Length % 2]).ToArray();
        static byte[] text(string value, int size) => Encoding.ASCII.GetBytes(value.PadRight(size, '\0')).Take(size).ToArray();
        static byte[] shorts(params int[] values) => values.SelectMany(x => BitConverter.GetBytes((ushort) x)).ToArray();
        static byte[] ints(params int[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();
        static byte[] big(int value, int size) => BitConverter.GetBytes(value).Take(size).Reverse().ToArray();
    }
}
