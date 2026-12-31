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

using Android.Content.Res;
using Android.Graphics;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// draws on the canvas of a view.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class PhonePaper : IPaper {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        readonly Paint _paint = new(PaintFlags.AntiAlias);
        readonly Paint _letter = new(PaintFlags.AntiAlias | PaintFlags.SubpixelText);
        readonly Path _arrow = new();
        readonly Typeface?[] _faces; // a letter that a face does not have is taken from those of the phone

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public PhonePaper(AssetManager assets) {
            _faces = new[] { faceOf(assets: assets, file: "key.ttf", weight: "'wght' 600"), faceOf(assets: assets, file: "logo.ttf", weight: "'wght' 700"), Typeface.CreateFromAsset(assets, "glass.ttf") };
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Properties [noun, adjective]

        public Canvas Canvas { get; set; } = null!;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public void Box(float x, float y, float width, float height, float round, uint color) {
            _paint.Color = new Color(unchecked((int) color));
            if (round > 0) {
                Canvas.DrawRoundRect(x, y, x + width, y + height, round, round, _paint);
            } else {
                Canvas.DrawRect(x, y, x + width, y + height, _paint);
            }
        }

        public void Arrow(float x, float y, float size, bool is_left, uint color) {
            _paint.Color = new Color(unchecked((int) color));
            _arrow.Reset();
            _arrow.MoveTo(is_left ? x : x + size, y + size / 2);
            _arrow.LineTo(is_left ? x + size : x, y);
            _arrow.LineTo(is_left ? x + size : x, y + size);
            _arrow.Close();
            Canvas.DrawPath(_arrow, _paint);
        }

        public void Text(string text, float x, float y, Face face, float size, uint color) {
            take(face: face, size: size);
            _letter.Color = new Color(unchecked((int) color));
            Canvas.DrawText(text, x, y, _letter);
        }

        public float WidthOf(string text, Face face, float size) {
            take(face: face, size: size);
            return _letter.MeasureText(text);
        }

        public void SetEdge(float x, float y, float width, float height) {
            Canvas.Save();
            Canvas.ClipRect(x, y, x + width, y + height);
        }

        public void ClearEdge() {
            Canvas.Restore();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static Typeface? faceOf(AssetManager assets, string file, string weight) {
            using var builder = new Typeface.Builder(assets, file);
            builder.SetFontVariationSettings(weight);
            return builder.Build();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb]

        void take(Face face, float size) {
            _letter.SetTypeface(_faces[(int) face]);
            _letter.TextSize = size;
        }
    }
}
