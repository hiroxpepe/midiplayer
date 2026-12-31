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

using Android.Content.Res;
using Android.Graphics;

namespace MidiPlayer.Droid {
    /// <summary>
    /// draws on the canvas of a view.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public sealed class AndroidPaper : IPaper {

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields [nouns, noun phrases]

        readonly Paint _paint = new(PaintFlags.AntiAlias);

        readonly Paint _letter = new(PaintFlags.AntiAlias | PaintFlags.SubpixelText);

        readonly Path _arrow = new();

        readonly Typeface?[] _faces; // a letter that a face does not have is taken from those of the phone

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Constructor

        public AndroidPaper(AssetManager assets) {
            _faces = new[] { faceOf(assets, "key.ttf", "'wght' 600"), faceOf(assets, "logo.ttf", "'wght' 700"), Typeface.CreateFromAsset(assets, "glass.ttf") };
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Properties [noun, noun phrase, adjective]

        public Canvas Canvas { get; set; } = null!;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb, verb phrases]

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

        public void Clip(float x, float y, float width, float height) {
            Canvas.Save();
            Canvas.ClipRect(x, y, x + width, y + height);
        }

        public void Unclip() {
            Canvas.Restore();
        }

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private Methods [verb, verb phrases]

        static Typeface? faceOf(AssetManager assets, string file, string weight) {
            using var builder = new Typeface.Builder(assets, file);
            builder.SetFontVariationSettings(weight);
            return builder.Build();
        }

        void take(Face face, float size) {
            _letter.SetTypeface(_faces[(int) face]);
            _letter.TextSize = size;
        }
    }
}
