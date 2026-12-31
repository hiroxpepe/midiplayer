
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

using MidiPlayer;
using static MidiPlayerTest.TestFiles;

using MidiPlayer.FluidSynth;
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
        public void TheWayOutForTheSoundIsNotOpenedBeforeASongPlays() {
            // it was opened with the app: a noise was heard on the phone while the sound font was on its way.
            using var synth = new Synth();
            synth.OpenSoundFont(_font);
            Assert.That(synth.DriverTries, Is.EqualTo(0));
        }

        [Test]
        public void AMutedChannelIsSilentAtOnceAndComesBackWithItsNextNote() {
            var song = Write("two.mid", Song(Track(
                new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x87, 0x40, 0x81, 69, 0 },            // 0 to 1 second
                new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x87, 0x40, 0x81, 69, 0 },            // 1 to 2
                new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x87, 0x40, 0x81, 69, 0 })));         // 2 to 3
            _synth.OpenSoundFont(_font);
            _synth.Play(song);
            Assert.That(peakOf(seconds: 0.5), Is.GreaterThan(0.01f));
            _synth.SetMute(channel: 1, is_muted: true);
            peakOf(seconds: 0.02);
            Assert.That((dryPeakOf(seconds: 0.2), _synth.IsMuted(1), _synth.IsSounding(1)), Is.EqualTo((0f, true, false)));
            peakOf(seconds: 0.6);
            Assert.That((_synth.VoiceCount, _synth.TakeHit(1) > 0), Is.EqualTo((0, true)), "the first note alone was made");   // at 1.32
            _synth.SetMute(channel: 1, is_muted: false);
            Assert.That(peakOf(seconds: 0.3), Is.LessThan(0.002f), "not in the middle of a note");
            Assert.That(peakOf(seconds: 0.6), Is.GreaterThan(0.01f));
            File.Delete(song);
        }

        [Test]
        public void AMuteMakesNoClick() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.3);
            var step = stepOf(seconds: 0.05);
            _synth.SetMute(channel: 1, is_muted: true);
            Assert.That(stepOf(seconds: 0.05), Is.LessThan(step * 1.5f));
            _synth.SetMute(channel: 1, is_muted: false);
            Assert.That(stepOf(seconds: 0.05), Is.LessThan(step * 1.5f));
        }

        [Test]
        public void AMuteStaysOverAStop() {
            _synth.OpenSoundFont(_font);
            _synth.SetMute(channel: 1, is_muted: true);
            _synth.Play(_song);
            peakOf(seconds: 0.3);
            Assert.That((_synth.IsMuted(1), _synth.IsSounding(1)), Is.EqualTo((true, false)));
            _synth.Restore();
            Assert.That(_synth.IsMuted(1), Is.False);
        }

        [Test]
        public void TheVoicesOfTheSoundFontAreGivenInOrder() {
            Assert.That(_synth.Voices, Is.Empty);
            _synth.OpenSoundFont(_font);
            Assert.That(_synth.Voices.Select(x => (x.Bank, x.Program, x.Name)), Is.EqualTo(new[] { (0, 0, "Piano"), (0, 5, "Lead"), (128, 0, "Drums") }));
        }

        [Test]
        public void AVoiceOfThePlayerIsHeldAgainstTheSong() {
            var font = Write("three.sf2", SoundFont((0, 0, "Piano"), (0, 5, "Lead"), (0, 7, "Bell"), (8, 5, "Wide Lead"), (128, 0, "Drums")));
            // the song says a bank and a program at 0.5, a reset at 1, and a program at 1.5 seconds. FluidSynth 2.1 lets such a
            // reset pass and 2.3 obeys it, so what the song says is asked of a synth that plays it with no voice of the player.
            var song = Write("say.mid", Song(Track(
                new byte[] { 0, 0xC1, 5 }, new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x83, 0x60, 0x81, 69, 0 },
                new byte[] { 0, 0xB1, 0, 8 }, new byte[] { 0, 0xC1, 5 }, new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x83, 0x60, 0x81, 69, 0 },
                new byte[] { 0, 0xF0, 5, 0x7E, 0x7F, 9, 1, 0xF7 }, new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x83, 0x60, 0x81, 69, 0 },
                new byte[] { 0, 0xC1, 5 }, new byte[] { 0, 0x91, 69, 100 }, new byte[] { 0x83, 0x60, 0x81, 69, 0 })));
            _synth.OpenSoundFont(font);
            _synth.SetVoice(channel: 1, voice: _synth.Voices.First(x => x.Name == "Bell"));
            Assert.That((_synth.VoiceOf(1), _synth.IsChanged(1)), Is.EqualTo(("Bell", true)));
            _synth.Play(song);
            using var plain = new Synth(has_driver: false);
            plain.OpenSoundFont(font);
            plain.Play(song);
            var says = new List<string>();
            for (var i = 0; i < 4; i++) {
                peakOf(seconds: 0.25);
                for (var k = 0; k < 25; k++) { plain.Render(_left, _right); }
                says.Add(plain.VoiceOf(1));
                Assert.That((_synth.VoiceOf(1), presetOf(1), _synth.SongVoiceOf(1)), Is.EqualTo(("Bell", "Bell", says[i])));
                peakOf(seconds: 0.25);
                for (var k = 0; k < 25; k++) { plain.Render(_left, _right); }
            }
            Assert.That(says.Take(2), Is.EqualTo(new[] { "Lead", "Wide Lead" }));
            File.Delete(song);
            File.Delete(font);
        }

        [Test]
        public void AVoiceIsGivenBackToTheSong() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            peakOf(seconds: 0.05);
            _synth.SetVoice(channel: 1, voice: _synth.Voices[0]);
            _synth.SetVoice(channel: 9, voice: _synth.Voices[2]);
            peakOf(seconds: 0.2);
            Assert.That(presetOf(1), Is.EqualTo("Piano"));
            _synth.Restore();
            Assert.That((_synth.VoiceOf(1), _synth.IsChanged(1), _synth.VoiceOf(9)), Is.EqualTo(("Lead", false, "Drums")));
            _synth.Play(_song);
            peakOf(seconds: 0.2);
            Assert.That((presetOf(1), presetOf(9)), Is.EqualTo(("Lead", "Drums")));
        }

        [Test]
        public void AVoiceThatTheNewSoundFontDoesNotHaveIsLetGo() {
            var font = Write("small.sf2", SoundFont((0, 0, "Small Piano"), (128, 0, "Small Drums")));
            _synth.OpenSoundFont(_font);
            _synth.SetVoice(channel: 1, voice: _synth.Voices[1]);
            _synth.SetVoice(channel: 2, voice: _synth.Voices[0]);
            _synth.OpenSoundFont(font);
            Assert.That((_synth.IsChanged(1), _synth.IsChanged(2), _synth.VoiceOf(2)), Is.EqualTo((false, true, "Small Piano")));
            File.Delete(font);
        }

        [Test]
        public void NothingIsMadeOnTheHeapWhileThePlayerPlaysWithMutesAndVoices() {
            _synth.OpenSoundFont(_font);
            _synth.Play(_song);
            turn(0);
            turn(1);
            Assert.That(bytesOfTurns(), Is.EqualTo(0));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        long bytesOfTurns() {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 60; i++) { turn(i); }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        void turn(int i) {
            _synth.SetMute(channel: 9, is_muted: i % 2 == 0);
            _synth.SetVoice(channel: 1, voice: _synth.Voices[i % 2]);
            _synth.Render(_left, _right);
            look();
        }

        // what the synth itself has on the channel, and not what is said of it.
        string presetOf(int channel) => _synth.HeldVoiceOf(channel);

        // with no room and no chorus, which ring on after a mute.
        float dryPeakOf(double seconds) => (float) Math.Round(peakOf(seconds), 2);

        // the largest way from one sample to the next one.
        float stepOf(double seconds) {
            var (step, last) = (0f, _left[^1]);
            for (var i = 0; i < Math.Round(seconds * 100); i++) {
                _synth.Render(_left, _right);
                foreach (var x in _left) { (step, last) = (Math.Max(step, Math.Abs(x - last)), x); }
            }
            return step;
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
                _synth.TakeHit(i);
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
