
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

using MidiPlayer;
using static MidiPlayerTest.TestFiles;

namespace MidiPlayerTest {
    [TestFixture]
    public class SynthTests {
#nullable enable

        string _font = "", _other = "", _song = "";
        Synth? _made;
        Synth _synth => _made!;
        readonly float[] _left = new float[441], _right = new float[441];   // 10 ms

        [SetUp]
        public void SetUp() {
            _font = Write("one.sf2", SoundFont((0, 0, "Piano"), (0, 5, "Lead"), (128, 0, "Drums")));
            _other = Write("two.sf2", SoundFont((0, 0, "Other Piano"), (0, 5, "Other Lead"), (128, 0, "Other Drums")));
            // channel 2 holds one note from 0.1 to 0.6 seconds; the drum has one at 0.
            _song = Write("song.mid", Song(
                Track(Name("Lead"), new byte[] { 0, 0xC1, 5 }, new byte[] { 96, 0x91, 69, 100 }, new byte[] { 0x83, 0x60, 0x81, 69, 0 }),
                Track(Name("Drum"), new byte[] { 0, 0x99, 60, 100 }, new byte[] { 48, 60, 0 })));
            _made = new Synth(has_driver: false);
        }

        [TearDown]
        public void TearDown() {
            _made?.Dispose();
            _made = null;
            foreach (var path in new[] { _font, _other, _song }) { File.Delete(path); }
        }

        [Test]
        public void ASongIsHeardAndEnds() {
            Assert.That(_synth.OpenSoundFont(_font), Is.True);
            Assert.That(_synth.Play(_song), Is.True);
            Assert.That(peakOf(seconds: 0.3), Is.GreaterThan(0.01f));
            Assert.That((_synth.IsPlaying, _synth.IsEnded), Is.EqualTo((true, false)));
            Assert.That(_synth.Tick, Is.InRange(200, 400));
            Assert.That(_synth.TotalTicks, Is.EqualTo(576));
            peakOf(seconds: 3);   // the library lets the last notes ring for up to 2 seconds before it says the end
            Assert.That((_synth.IsPlaying, _synth.IsEnded), Is.EqualTo((false, true)));
        }

        [Test]
        public void EachChannelSaysItsVoiceAndIfItSounds() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.02);
            Assert.That((_synth.IsSounding(1), _synth.IsSounding(9)), Is.EqualTo((false, true)));
            peakOf(seconds: 0.28);
            Assert.That((_synth.IsSounding(1), _synth.IsSounding(9)), Is.EqualTo((true, false)));
            Assert.That((_synth.VoiceOf(1), _synth.BankOf(1), _synth.ProgramOf(1)), Is.EqualTo(("Lead", 0, 5)));
            Assert.That((_synth.VoiceOf(9), _synth.BankOf(9)), Is.EqualTo(("Drums", 128)));
            peakOf(seconds: 0.4);
            Assert.That(_synth.IsSounding(1), Is.False);
        }

        [Test]
        public void ASoundFontCanBeChangedWhileASongPlays() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.3);
            var tick = _synth.Tick;
            Assert.That(_synth.OpenSoundFont(_other), Is.True);
            Assert.That(_synth.VoiceOf(1), Is.EqualTo("Other Lead"));
            Assert.That(_synth.SoundFontPath, Is.EqualTo(_other));
            Assert.That((_synth.IsPlaying, _synth.Tick), Is.EqualTo((true, tick)));
        }

        [Test]
        public void ANoteIsMadeOneTimeAlone() {
            // the player of 2022 gave each event to the synth two times: both notes were heard.
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.3);
            Assert.That(_synth.VoiceCount, Is.EqualTo(1));
        }

        [Test]
        public void AFileThatCanNotBeUsedIsSaidAndTheOldOneStays() {
            Assert.That(_synth.Play(_song), Is.False, "no sound font yet");
            _synth.OpenSoundFont(_font);
            Assert.That(_synth.OpenSoundFont(_song), Is.False);
            Assert.That(_synth.SoundFontPath, Is.EqualTo(_font));
            Assert.That(_synth.Play(_font), Is.False);
            Assert.That(_synth.Play(_song), Is.True);
        }

        [Test]
        public void AFileWithANameInJapaneseIsRead() {
            // the library alone does not find such a sound font on Windows. the mark is in no code page of Windows.
            var (font, song) = (Write("音源 ダンボール✓.sf2", File.ReadAllBytes(_font)), Write("曲✓.mid", File.ReadAllBytes(_song)));
            try {
                Assert.That((_synth.OpenSoundFont(font), _synth.Play(song)), Is.EqualTo((true, true)));
                Assert.That(peakOf(seconds: 0.3), Is.GreaterThan(0.01f));
                Assert.That(File.ReadAllBytes(font), Is.EqualTo(File.ReadAllBytes(_font)), "the file is as it was");
            } finally {
                File.Delete(font);
                File.Delete(song);
            }
        }

        [Test]
        public void ASoundFontThatIsCutOffIsSaid() {
            var font = Write("cut.sf2", File.ReadAllBytes(_font)[..600]);
            Assert.That(_synth.OpenSoundFont(font), Is.False);
            Assert.That(_synth.OpenSoundFont(font + "_not_there"), Is.False);
            Assert.That(_synth.OpenSoundFont(_font), Is.True);
            File.Delete(font);
        }

        [Test]
        public void ASongCanBeStoppedAndPlayedAgain() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.3);
            _synth.Stop();
            Assert.That((_synth.IsPlaying, _synth.IsEnded, _synth.IsSounding(1)), Is.EqualTo((false, false, false)));
            peakOf(seconds: 3);
            Assert.That(peakOf(seconds: 0.2), Is.LessThan(0.001f));
            _synth.Play(_song);
            Assert.That(peakOf(seconds: 0.3), Is.GreaterThan(0.01f));
        }

        [Test]
        public void NothingIsMadeOnTheHeapWhileASongPlays() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.05);
            look();
            Assert.That(bytesOfAPart(), Is.EqualTo(0));
        }

        // apart from the check, which puts the number in a box of 24 bytes: a Release build does that before it reads the number.
        [MethodImpl(MethodImplOptions.NoInlining)]
        long bytesOfAPart() {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 70; i++) {
                _synth.Render(_left, _right);
                look();
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        // what a window asks in each frame.
        void look() {
            for (var i = 0; i < Synth.CHANNEL_COUNT; i++) {
                _synth.IsSounding(i);
                _synth.VoiceOf(i);
            }
        }

        float peakOf(double seconds) {
            var peak = 0f;
            for (var i = 0; i < Math.Round(seconds * 100); i++) {
                _synth.Render(_left, _right);
                peak = Math.Max(peak, _left.Max(x => Math.Abs(x)));
            }
            return peak;
        }
    }
}
