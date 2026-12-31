
using System;
using System.IO;
using NUnit.Framework;

using MidiPlayer;
using MidiPlayer.Droid;
using static MidiPlayerTest.TestFiles;

using MidiPlayer.FluidSynth;
namespace MidiPlayerTest.Droid {
    [TestFixture]
    public class SongDeskTests {
#nullable enable

        string _dir = "", _font = "";
        Synth _synth = null!;
        readonly float[] _left = new float[441], _right = new float[441];

        [SetUp]
        public void SetUp() {
            _dir = Directory.CreateTempSubdirectory().FullName;
            _font = Write("desk.sf2", SoundFont((0, 0, "Piano")));
            var song = Song(Track(Name("Lead"), new byte[] { 0, 0x90, 69, 100 }, new byte[] { 96, 69, 0 }), Track(Name("Low"), new byte[] { 0, 0x90, 50, 100 }, new byte[] { 96, 50, 0 }));
            File.WriteAllBytes(Path.Combine(_dir, "a.mid"), song);
            File.WriteAllText(Path.Combine(_dir, "b.mid"), "no song");
            File.WriteAllBytes(Path.Combine(_dir, "c.mid"), song);
            _synth = new Synth(has_driver: false);
            _synth.OpenSoundFont(_font);
        }

        [TearDown]
        public void TearDown() {
            _synth.Dispose();
            File.Delete(_font);
            Directory.Delete(_dir, recursive: true);
        }

        [Test]
        public void TheNextSongComesAtTheEndAndABadOneIsPassedOver() {
            var desk = new SongDesk(_synth);
            Assert.That(desk.Play(Path.Combine(_dir, "a.mid")), Is.True);
            Assert.That(desk.Names[0], Is.EqualTo("Lead, Low"));
            desk.Look();
            Assert.That(Path.GetFileName(desk.SongPath), Is.EqualTo("a.mid"));
            for (var i = 0; i < 300; i++) { _synth.Render(_left, _right); }
            desk.Look();
            Assert.That((Path.GetFileName(desk.SongPath), _synth.IsPlaying), Is.EqualTo(("c.mid", true)));
        }

        [Test]
        public void AfterStopNothingComes() {
            var desk = new SongDesk(_synth);
            desk.Play(Path.Combine(_dir, "a.mid"));
            desk.Stop();
            desk.Look();
            Assert.That((desk.IsWanted, desk.Next(), _synth.IsPlaying), Is.EqualTo((false, false, false)));
        }

        [Test]
        public void WhenNoSongCanBePlayedItStops() {
            var dir = Directory.CreateDirectory(Path.Combine(_dir, "bad")).FullName;
            File.WriteAllText(Path.Combine(dir, "x.mid"), "no song");
            var desk = new SongDesk(_synth);
            Assert.That((desk.Play(Path.Combine(dir, "x.mid")), desk.IsWanted), Is.EqualTo((false, false)));
        }
    }
}
