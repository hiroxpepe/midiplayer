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

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Enums [noun]

    /// <summary>
    /// the letters of the screen.
    /// </summary>
    public enum Face {
        Key,
        Title,
        Glass
    }

    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Interfaces

    /// <summary>
    /// what the screen is drawn on. a color is 0xAARRGGBB, and all sizes are those of a screen 390 wide.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public interface IPaper {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void Box(float x, float y, float width, float height, float round, uint color);

        void Arrow(float x, float y, float size, bool is_left, uint color);

        /// <summary>
        /// y is the line that the letters stand on.
        /// </summary>
        void Text(string text, float x, float y, Face face, float size, uint color);

        float WidthOf(string text, Face face, float size);

        /// <summary>
        /// till ClearEdge, nothing is drawn out of the box.
        /// </summary>
        void SetEdge(float x, float y, float width, float height);

        void ClearEdge();
    }
}
