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
    // public Classes

    /// <summary>
    /// a text in a room of a given width. one that is too long waits, goes left one time till its head is back, and
    /// stops there; at rest its end is cut.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class LongText {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const string DOTS = "…";
        const long WAIT_MILLISECONDS = 1200;
        const float GAP = 44; // from the end of the text to its head that comes in
        const float SPEED = 55; // in a second

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly Face _face;
        readonly float _size;
        string _text = string.Empty;
        string _cut = string.Empty; // what is seen at rest
        float _width = -1; // less than 0: not known yet
        float _room;
        long _from; // the time when the text was given

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public LongText(Face face, float size, float room) {
            _face = face;
            _size = size;
            _room = room;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public string Text {
            get => _text;
        }
        public bool IsMoving { get; private set; }

        /// <summary>
        /// from the time it was given till it stops; 0 for one that does not move.
        /// </summary>
        public long Milliseconds {
            get => _width > _room ? WAIT_MILLISECONDS + (long) ((_width + GAP) / SPEED * 1000) : 0;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        /// <summary>
        /// the same text as before goes on as it was.
        /// </summary>
        public bool Set(string text, long now) {
            if (_text == text) { return false; }
            _text = text;
            _width = -1;
            _from = now;
            IsMoving = false;
            return true;
        }

        /// <summary>
        /// says if it began to move, or stopped.
        /// </summary>
        public bool Step(long now) {
            var was_moving = IsMoving;
            IsMoving = _width > _room && now - _from >= WAIT_MILLISECONDS && now - _from < Milliseconds;
            return IsMoving != was_moving;
        }

        public void DrawStill(IPaper paper, float x, float y, uint color, bool is_center = false) {
            measure(paper: paper);
            if (IsMoving || _text.Length == 0) { return; }
            paper.Text(text: _cut, x: is_center && _width <= _room ? x + (_room - _width) / 2 : x, y: y, face: _face, size: _size, color: color);
        }

        public void DrawMoving(IPaper paper, float x, float y, uint color, long now) {
            if (!IsMoving) { return; }
            var way = (now - _from - WAIT_MILLISECONDS) / 1000f * SPEED;
            paper.SetEdge(x: x, y: y - _size * 1.2f, width: _room, height: _size * 1.6f);
            paper.Text(text: _text, x: x - way, y: y, face: _face, size: _size, color: color);
            paper.Text(text: _text, x: x - way + _width + GAP, y: y, face: _face, size: _size, color: color);
            paper.ClearEdge();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void measure(IPaper paper) {
            if (_width >= 0) { return; }
            _width = paper.WidthOf(text: _text, face: _face, size: _size);
            _cut = _text;
            for (var end = _text.Length - 1; end > 0 && paper.WidthOf(text: _cut, face: _face, size: _size) > _room; end--) {
                if (char.IsLowSurrogate(_text[end])) { continue; } // the two halves of one letter go together
                _cut = _text.Substring(0, end).TrimEnd() + DOTS;
            }
        }
    }
}
