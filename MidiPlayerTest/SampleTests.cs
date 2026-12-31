
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

using MidiPlayer.Midi;
using MidiPlayer.Sample;

namespace MidiPlayerTest.Sample {
    [TestFixture]
    public class SampleTests {
#nullable enable

        [Test]
        public void EachSongPlaysOnAllChannelsAndIsTheSameEachTime() {
            Assert.That(SampleSong.All.Count, Is.EqualTo(5));
            foreach (var (song, again) in SampleSong.All.Zip(SampleSong.All)) {
                var data = song.ToFile();
                Assert.That(data, Is.EqualTo(again.ToFile()), song.Name);
                var tracks = new StandardMidiFile(data).TrackList;
                Assert.That(tracks.Select(x => x.channel), Is.EqualTo(Enumerable.Range(0, 16)), song.Name);
                Assert.That(tracks.All(x => x.name.Length > 0), Is.True);
            }
        }

        [Test]
        public void APictureIsCutAndReadAgain() {
            var random = new Random(3);
            var points = new byte[7 * 5 * 3];
            random.NextBytes(points);
            var picture = Picture.From(new Picture(7, 5, points).ToFile());
            Assert.That((picture.Width, picture.Height, picture.ColorAt(2, 1)), Is.EqualTo((7, 5, points[27] << 16 | points[28] << 8 | points[29])));
            var cut = Picture.From(picture.Cut(top: 1, height: 3).ToFile());
            Assert.That((cut.Height, cut.ColorAt(6, 2)), Is.EqualTo((3, picture.ColorAt(6, 3))));
        }

        [Test]
        public void TheScreenIsFoundBetweenTheTwoRowsOfThePhone() {
            // 390 wide: 30 points of the clock, the screen of 844, and 20 at the foot.
            var points = Enumerable.Repeat((byte) 0x1E, 390 * 894 * 3).ToArray();
            void box(int x, int y, int width, int height, int color) {
                for (var i = y; i < y + height; i++) {
                    for (var k = x; k < x + width; k++) { (points[(i * 390 + k) * 3], points[(i * 390 + k) * 3 + 1], points[(i * 390 + k) * 3 + 2]) = ((byte) (color >> 16), (byte) (color >> 8), (byte) color); }
                }
            }
            box(190, 8, 12, 12, 0);              // a part of the clock
            box(5, 30 + 64, 380, 156, 0);        // the glass
            box(14, 30 + 774, 83, 58, 0);        // STOP
            var place = new ScreenPlace(new Picture(390, 894, points));
            Assert.That((place.Top, place.Height), Is.EqualTo((30, 844)));
            Assert.That(place.RowOf(0), Is.EqualTo(245).Within(1));
            Assert.That(place.PointOf(100, 200), Is.EqualTo((100, 230)));
            var still = place.LifeOf(new Picture(390, 894, points));
            box(253, 30 + (int) place.RowOf(3) - 5, 30, 10, 0x46D35A);
            Assert.That((still, place.LifeOf(new Picture(390, 894, points)) > 1), Is.EqualTo((0f, true)));
        }

        [Test]
        public void AScreenOfAnotherAppIsSaid() {
            Assert.That(() => new ScreenPlace(new Picture(390, 844, new byte[390 * 844 * 3].Select(_ => (byte) 90).ToArray())), Throws.InvalidOperationException);
        }
    }
}
