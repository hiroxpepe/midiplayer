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

namespace MidiPlayer {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Enums [noun]

    /// <summary>
    /// common enums for app
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public enum Request {
        SoundFont = 128,
        MidiFile = 256,
        AddPlayList = 384,
    }

    public enum ControlChange {
        Volume = 7,
        Pan = 10,
    }

    public enum MidiChannel {
        Ch1 = 0,
        Ch2 = 1,
        Ch3 = 2,
        Ch4 = 3,
        Ch5 = 4,
        Ch6 = 5,
        Ch7 = 6,
        Ch8 = 7,
        Ch9 = 8,
        Ch10 = 9,
        Ch11 = 10,
        Ch12 = 11,
        Ch13 = 12,
        Ch14 = 13,
        Ch15 = 14,
        Ch16 = 15,
        // for Extension Method
        Enum = -128,
    }
}
