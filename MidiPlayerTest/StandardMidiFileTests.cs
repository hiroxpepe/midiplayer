
using System;
using System.Linq;
using System.Text;
using NUnit.Framework;

using MidiPlayer.Midi;
using static MidiPlayerTest.TestFiles;

namespace MidiPlayerTest.Midi {
    [TestFixture]
    public class StandardMidiFileTests {
#nullable enable

        [Test]
        public void ATickIsGivenInSecondsByTheTempoOfTheSong() {
            // 120 quarters in a minute, 60 from the second quarter, and 240 from the fourth; the tempo comes after the name and the channel.
            var file = new StandardMidiFile(Song(
                Track(Name("Lead"), new byte[] { 0, 0x90, 60, 100 }, new byte[] { 0x83, 0x60, 0xFF, 0x51, 3, 0x0F, 0x42, 0x40 }, new byte[] { 0x87, 0x40, 0xFF, 0x51, 3, 0x03, 0xD0, 0x90 }),
                Track(Name("Low"), new byte[] { 0x8F, 0x00, 0x91, 60, 100 })));
            Assert.That(file.SecondsAt(480), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(file.SecondsAt(960), Is.EqualTo(1.5).Within(1e-9));
            Assert.That(file.SecondsAt(1920), Is.EqualTo(2.75).Within(1e-9));
            Assert.That(file.TrackList, Is.EqualTo(new[] { ("Lead", 0), ("Low", 1) }));
        }

        [Test]
        public void TracksHaveTheirNameAndChannelAndTheConductorIsLeftOut() {
            var target = new StandardMidiFile(Song(
                Track(Name("Cmon"), new byte[] { 0, 0xFF, 0x51, 3, 7, 0xA1, 0x20 }),
                Track(Name("Vocal Main"), new byte[] { 0, 0xCD, 5 }, new byte[] { 0x83, 0x60, 0x9D, 60, 100 }),
                Track(Name("Drum"), new byte[] { 0, 0x99, 36, 100, 10, 38, 90 })));
            Assert.That(target.TrackList, Is.EqualTo(new[] { ("Vocal Main", 13), ("Drum", 9) }));
        }

        [Test]
        public void ATrackWithNoNameAndASystemMessageAreRead() {
            var target = new StandardMidiFile(Song(Track(new byte[] { 0, 0xF0, 3, 0x7E, 0x09, 0xF7 }, new byte[] { 0, 0xB2, 7, 100 })));
            Assert.That(target.TrackList, Is.EqualTo(new[] { ("", 2) }));
        }

        [Test]
        public void AJapaneseNameIsReadInBothForms() {
            var note = new byte[] { 0, 0x90, 60, 100 };
            var jis = new byte[] { 0x83, 0x78, 0x81, 0x5B, 0x83, 0x58 };   // the same word in Shift_JIS
            var target = new StandardMidiFile(Song(Track(Name("ベース"), note), Track(Name(jis), note)));
            Assert.That(target.TrackList.Select(x => x.name), Is.EqualTo(new[] { "ベース", "ベース" }));
        }

        [Test]
        public void AFileThatIsCutOffGivesWhatItHas() {
            var song = Song(Track(Name("Bass"), new byte[] { 0, 0x91, 40, 100 }), Track(Name("Lead"), new byte[] { 0, 0x92, 60, 100 }));
            Assert.That(new StandardMidiFile(song[..^9]).TrackList.First(), Is.EqualTo(("Bass", 1)));
        }

        [Test]
        public void AFileThatIsNoSongIsAFault() {
            Assert.That(() => new StandardMidiFile(Encoding.ASCII.GetBytes("RIFF and no song")), Throws.TypeOf<FormatException>());
        }
    }
}
