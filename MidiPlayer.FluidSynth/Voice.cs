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

namespace MidiPlayer.FluidSynth {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// one sound of a sound font.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class Voice {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int NUMBER_BITS = 7;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        public const int DRUM_BANK = 128;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public Voice(int bank, int program, string name) {
            Bank = bank;
            Program = program;
            Name = name;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public int Bank { get; }
        public int Program { get; }
        public string Name { get; }
        public bool IsDrum {
            get => Bank == DRUM_BANK;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal Properties [noun, adjective]

        /// <summary>
        /// the bank and the program in one number, so two threads can hand it over in one step.
        /// </summary>
        internal int ID {
            get => IDOf(bank: Bank, program: Program);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // internal static Methods [verb]

        internal static int IDOf(int bank, int program) {
            return bank << NUMBER_BITS | program;
        }

        internal static (int bank, int program) NumbersOf(int id) {
            return (id >> NUMBER_BITS, id & (1 << NUMBER_BITS) - 1);
        }
    }
}
