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

using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// shows the screen, and gives it the fingers. what does not move is kept as a list of the drawing, so a frame costs little.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class ScreenView : View {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly PlayScreen _screen;
        readonly PhonePaper _paper;
        readonly RenderNode _still = new("still");
        bool _is_recorded;
        float _scale = 1;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public ScreenView(Context context, PlayScreen screen) : base(context) {
            _screen = screen;
            _paper = new PhonePaper(context.Assets!);
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public override bool OnTouchEvent(MotionEvent? e) {
            if (e == null) { return false; }
            switch (e.ActionMasked) {
                case MotionEventActions.Down:
                case MotionEventActions.PointerDown:
                    _screen.Press(finger: e.GetPointerId(e.ActionIndex), x: e.GetX(e.ActionIndex) / _scale, y: e.GetY(e.ActionIndex) / _scale);
                    break;
                case MotionEventActions.Move:
                    for (var i = 0; i < e.PointerCount; i++) { _screen.Move(finger: e.GetPointerId(i), y: e.GetY(i) / _scale); }
                    break;
                case MotionEventActions.Up:
                case MotionEventActions.PointerUp:
                    _screen.Release(finger: e.GetPointerId(e.ActionIndex));
                    break;
                case MotionEventActions.Cancel:
                    _screen.Cancel();
                    break;
            }
            if (_screen.IsStillOld) { Invalidate(); }
            return true;
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // protected Methods [verb]

        protected override void OnSizeChanged(int w, int h, int oldw, int oldh) {
            base.OnSizeChanged(w, h, oldw, oldh);
            if (w == 0 || h == 0) { return; }
            _scale = w / PlayScreen.WIDTH;
            _still.SetPosition(0, 0, w, h);
            _screen.SetHeight(height: h / _scale);
        }

        protected override void OnDraw(Canvas canvas) {
            _screen.Step(now: SystemClock.UptimeMillis());
            if (canvas.IsHardwareAccelerated) {
                if (_screen.IsStillOld || !_is_recorded) {
                    draw(canvas: _still.BeginRecording(), is_still: true);
                    _still.EndRecording();
                    _is_recorded = true;
                }
                canvas.DrawRenderNode(_still);
            } else {
                draw(canvas: canvas, is_still: true);
            }
            draw(canvas: canvas, is_still: false);
            if (_screen.IsMoving) { PostInvalidateOnAnimation(); }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void draw(Canvas canvas, bool is_still) {
            _paper.Canvas = canvas;
            canvas.Save();
            canvas.Scale(_scale, _scale);
            if (is_still) { _screen.DrawStill(paper: _paper); } else { _screen.DrawMoving(paper: _paper); }
            canvas.Restore();
        }
    }
}
