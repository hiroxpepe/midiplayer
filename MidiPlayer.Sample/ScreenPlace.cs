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

namespace MidiPlayer.Sample {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// where the screen of the player is on the phone, found by its colors: between the row of the clock and that of the
    /// phone at the foot. the numbers are those of the screen, which is 390 wide.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class ScreenPlace {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const float WIDTH = 390;
        const float FRAME_TOP = 64; // of the black frame of the glass
        const float FOOT_END = 12; // from the edge of the lowest keys to the end of the screen
        const float MIDDLE_TOP = 230, FOOT = 80, GAP = 3;
        const float LEVEL_X = 253, LEVEL_WIDTH = 54;
        const int BLACK = 0x000000, GREEN = 0x46D35A;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly float _scale;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public ScreenPlace(Picture picture) {
            _scale = picture.Width / WIDTH;
            var (middle, stop) = (picture.Width / 2, (int) (55 * _scale)); // the second is a column that goes through STOP
            var frame = 0;
            while (frame < picture.Height && !isBlack(picture: picture, x: middle, y: frame)) { frame++; }
            var end = picture.Height - 1;
            while (end > frame && picture.ColorAt(x: stop, y: end) != BLACK) { end--; }
            Top = (int) MathF.Round(x: frame - FRAME_TOP * _scale);
            Height = (int) MathF.Round(x: end + 1 + FOOT_END * _scale) - Top;
            if (end - frame < picture.Height / 2 || Top < 0 || Top + Height > picture.Height) { throw new InvalidOperationException(message: "the screen of the player is not seen. is the phone open?"); }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public int Top { get; }
        public int Height { get; }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// where to touch, in points of the phone.
        /// </summary>
        public (int x, int y) PointOf(float x, float y) {
            return ((int) (x * _scale), Top + (int) (y * _scale));
        }

        /// <summary>
        /// the middle of the row of a channel, from the top of the screen.
        /// </summary>
        public float RowOf(int channel) {
            var height = (Height / _scale - FOOT - MIDDLE_TOP - 15 * GAP) / 16;
            return MIDDLE_TOP + channel * (height + GAP) + height / 2;
        }

        /// <summary>
        /// how lively the meters are: the rows that are lit, and how much one is not as the next.
        /// </summary>
        public float LifeOf(Picture picture) {
            var (life, last) = (0f, 0f);
            for (var channel = 0; channel < 16; channel++) {
                var y = PointOf(x: 0, y: RowOf(channel: channel)).y;
                var many = 0;
                for (var i = 0; i < 50; i++) { many += picture.ColorAt(x: PointOf(x: LEVEL_X + (i + 0.5f) * LEVEL_WIDTH / 50, y: 0).x, y: y) == GREEN ? 1 : 0; }
                var level = many / 50f;
                life += (level > 0.1f ? 1 : 0) + Math.Abs(value: level - last) + level / 2;
                last = level;
            }
            return life;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        // a letter of the clock may be black at a point: the frame is so all along.
        static bool isBlack(Picture picture, int x, int y) {
            for (var i = -20; i <= 20; i++) {
                if (picture.ColorAt(x: x + i * picture.Width / 100, y: y) != BLACK) { return false; }
            }
            return true;
        }
    }
}
