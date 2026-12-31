
using System;
using System.Linq;
using NUnit.Framework;

using MidiPlayer.Check;

namespace MidiPlayerTest.Check {
    [TestFixture]
    public class SoundCompareTests {
#nullable enable

        const int SONG_RATE = 44100;
        const int PC_RATE = 48000;

        [Test]
        public void TheSameSongIsGoodWithADelayAnotherRateAndAnotherVolume() {
            var result = SoundCompare.Of(heard: heardOf(seconds_before: 0.73, volume: 0.25), heard_rate: PC_RATE, song: songOf(SONG_RATE), song_rate: SONG_RATE);
            Assert.That(result.IsGood, Is.True, result.Reason);
            Assert.That(result.DelayMilliseconds, Is.EqualTo(730).Within(20));
            Assert.That(result.GainDB, Is.EqualTo(-12).Within(0.5));
            Assert.That(result.GapMilliseconds, Is.EqualTo(0));
        }

        [Test]
        public void ASongThatIsSlowIsBadAndTheDelaysSayIt() {
            var song = heardOf(seconds_before: 0.5, volume: 1);
            var slow = Enumerable.Range(0, song.Length).Select(i => song[(int) (i * 0.98)]).ToArray();
            var result = SoundCompare.Of(slow, PC_RATE, songOf(SONG_RATE), SONG_RATE);
            Assert.That(result.IsGood, Is.False, result.ToString());
            Assert.That(result.PartDelaysMilliseconds, Is.Ordered);
            Assert.That(result.PartDelaysMilliseconds.Last() - result.PartDelaysMilliseconds.First(), Is.GreaterThan(40));
        }

        [Test]
        public void ASongUnderAnotherOneIsBad() {
            var (heard, other) = (heardOf(seconds_before: 0.5, volume: 1), heardOf(seconds_before: 0.5, volume: 1).Reverse().ToArray());
            Assert.That(SoundCompare.Of(heard.Zip(other, (x, y) => x + y).ToArray(), PC_RATE, songOf(SONG_RATE), SONG_RATE).IsGood, Is.False);
        }

        [Test]
        public void NothingHeardIsBad() {
            var result = SoundCompare.Of(new float[PC_RATE * 6], PC_RATE, songOf(SONG_RATE), SONG_RATE);
            Assert.That((result.IsGood, result.Reason), Is.EqualTo((false, "no sound came out")));
            Assert.That(SoundCompare.Of(Array.Empty<float>(), PC_RATE, songOf(SONG_RATE), SONG_RATE).Reason, Is.EqualTo("no sound came out"));
        }

        [Test]
        public void ABreakInTheSoundIsBad() {
            var heard = heardOf(seconds_before: 0.5, volume: 1);
            Array.Clear(heard, (int) (PC_RATE * 2.02), (int) (PC_RATE * 0.06));
            var result = SoundCompare.Of(heard, PC_RATE, songOf(SONG_RATE), SONG_RATE);
            Assert.That(result.IsGood, Is.False);
            Assert.That(result.GapMilliseconds, Is.EqualTo(60).Within(20));
        }

        [Test]
        public void AnotherSongIsBad() {
            var heard = heardOf(seconds_before: 0.5, volume: 1);
            Array.Reverse(heard);
            Assert.That(SoundCompare.Of(heard, PC_RATE, songOf(SONG_RATE), SONG_RATE).IsGood, Is.False);
        }

        [Test]
        public void ASoundWithNoHighPartIsBad() {
            var heard = heardOf(seconds_before: 0.5, volume: 1);
            for (var i = 1; i < heard.Length; i++) { heard[i] = heard[i - 1] + 0.03f * (heard[i] - heard[i - 1]); }
            var result = SoundCompare.Of(heard, PC_RATE, songOf(SONG_RATE), SONG_RATE);
            Assert.That((result.IsGood, result.BandsDB.Last() < -6), Is.EqualTo((false, true)));
        }

        [Test]
        public void ASoundOverTheTopIsBad() {
            var heard = heardOf(seconds_before: 0.5, volume: 4).Select(x => Math.Clamp(x, -1f, 1f)).ToArray();
            Assert.That(SoundCompare.Of(heard, PC_RATE, songOf(SONG_RATE), SONG_RATE).IsGood, Is.False);
        }

        // notes of many lengths and volumes, each with three parts from low to high.
        static float[] songOf(int rate) {
            var song = new float[rate * 5];
            var random = new Random(5);
            for (var at = 0.0; at < 4.7;) {
                var length = 0.1 + random.NextDouble() * 0.3;
                var volume = 0.05 + random.NextDouble() * 0.2;
                var tone = 110 * Math.Pow(2, random.Next(24) / 12.0);
                for (var i = (int) (at * rate); i < Math.Min((at + length) * rate, song.Length); i++) {
                    var t = i / (double) rate - at;
                    song[i] = (float) (volume * Math.Exp(-3 * t) * (Math.Sin(2 * Math.PI * tone * t) + 0.5 * Math.Sin(2 * Math.PI * tone * 7 * t) + 0.4 * Math.Sin(2 * Math.PI * (5000 + tone) * t)));
                }
                at += length;
            }
            return song;
        }

        static float[] heardOf(double seconds_before, double volume) =>
            new float[(int) (PC_RATE * seconds_before)].Concat(songOf(PC_RATE).Select(x => (float) (x * volume))).Concat(new float[PC_RATE / 2]).ToArray();
    }
}
