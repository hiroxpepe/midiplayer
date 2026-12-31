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

using System.Collections.Generic;
using MidiPlayer.FluidSynth;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// the voices of a sound font that are seen together: eight programs, with all their banks, or all the drums.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class VoiceFamily {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int SIZE = 8;
        const int SECOND_DRUM_BANK = 120; // by GM2: the same kits as in bank 128

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly string[] NAMES = {
            "PIANO", "BELLS", "ORGAN", "GUITAR", "BASS", "STRINGS", "ENSEMBLE", "BRASS",
            "REED", "PIPE", "LEAD", "PAD", "EFFECTS", "WORLD", "PERCUSSION", "NOISE"
        };

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        VoiceFamily(string name, List<Voice> voices) {
            Name = name;
            Voices = voices;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public string Name { get; }
        public IReadOnlyList<Voice> Voices { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Methods [verb]

        /// <summary>
        /// a family with no voice is left out.
        /// </summary>
        public static List<VoiceFamily> ListOf(IReadOnlyList<Voice> voices, bool is_drum) {
            var families = new List<VoiceFamily>();
            for (var i = 0; i < (is_drum ? 1 : NAMES.Length); i++) {
                var list = new List<Voice>();
                foreach (var voice in voices) {
                    if (is_drum ? voice.IsDrum : !voice.IsDrum && voice.Bank != SECOND_DRUM_BANK && voice.Program / SIZE == i) { list.Add(voice); }
                }
                list.Sort((x, y) => x.Program != y.Program ? x.Program.CompareTo(y.Program) : x.Bank.CompareTo(y.Bank));
                if (list.Count > 0) { families.Add(new VoiceFamily(name: is_drum ? "DRUM KITS" : NAMES[i], voices: list)); }
            }
            return families;
        }
    }
}
