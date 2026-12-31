
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

using MidiPlayer;
using MidiPlayer.Droid;
using static MidiPlayerTest.TestFiles;

using MidiPlayer.FluidSynth;
namespace MidiPlayerTest.Droid {
    [TestFixture]
    public class PlayScreenTests {
#nullable enable

        const float HEIGHT = 844, FOOT_Y = 800;
        const string LONG_NAME = "A Very Long Name Of A Lead";

        string _dir = "";
        Synth _synth = null!;
        SongDesk _desk = null!;
        Phone _phone = null!;
        PlayScreen _screen = null!;
        readonly Paper _paper = new();
        long _now;
        readonly float[] _left = new float[441], _right = new float[441];

        [SetUp]
        public void SetUp() {
            _dir = Directory.CreateTempSubdirectory().FullName;
            var font = Path.Combine(_dir, "one.sf2");
            var voices = Enumerable.Range(32, 8).Select(x => (0, x, $"Bass {x}")).Concat(Enumerable.Range(0, 20).Select(x => (x, 41, $"Viola {x}"))).Append((0, 0, "Piano")).Append((128, 0, "Kit A")).Append((128, 8, "Kit B")).ToArray();
            File.WriteAllBytes(font, SoundFont(voices));
            var song = Song(
                Track(Name(LONG_NAME), new byte[] { 0, 0xC0, 33 }, new byte[] { 0, 0x90, 69, 100 }, new byte[] { 0xCB, 0x00, 69, 0 }),   // 10 seconds
                Track(Name("Drum"), new byte[] { 0, 0x99, 50, 100 }, new byte[] { 0xCB, 0x00, 50, 0 }));
            foreach (var name in new[] { "a", "b", "c" }) { File.WriteAllBytes(Path.Combine(_dir, name + ".mid"), song); }
            _synth = new Synth(has_driver: false);
            _synth.OpenSoundFont(font);
            _desk = new SongDesk(_synth);
            _phone = new Phone { Songs = new[] { "a", "b", "c" }.Select(x => Path.Combine(_dir, x + ".mid")).ToArray(), SoundFonts = new[] { font } };
            _phone.Song = _phone.Songs[0];
            _screen = new PlayScreen(_synth, _desk, _phone);
            _screen.SetHeight(HEIGHT);
            _now = 1000;
            run(0.1);
        }

        [TearDown]
        public void TearDown() {
            _synth.Dispose();
            Directory.Delete(_dir, recursive: true);
        }

        [Test]
        public void PlayStopAndNextDoWhatTheySay() {
            tap("PLAY");
            Assert.That((_desk.IsWanted, _phone.IsPlaying, _paper.Has("a"), _paper.Has("1/3 one")), Is.EqualTo((true, true, true, true)));
            tap("NEXT");
            Assert.That((_phone.Song, _paper.Has("b")), Is.EqualTo((_phone.Songs[1], true)));
            tap("STOP");
            Assert.That((_desk.IsWanted, _phone.IsPlaying, _paper.Has("STOPPED")), Is.EqualTo((false, false, true)));
            tap("NEXT");
            Assert.That((_desk.IsWanted, _phone.Song), Is.EqualTo((true, _phone.Songs[2])));
            run(1.1);
            Assert.That(_paper.Has("0:01 / 0:10"), Is.True);
        }

        [Test]
        public void AMuteIsOneTouchAndIsGoneWithTheNextSong() {
            tap("PLAY");
            touch(345, 240);   // the first row
            Assert.That((_synth.IsMuted(0), _paper.Has("MUTE 1  ")), Is.EqualTo((true, true)));
            touch(345, 272);   // the second row has no track
            Assert.That(_synth.IsMuted(1), Is.False);
            tap("NEXT");
            Assert.That((_synth.IsMuted(0), _paper.Has("AS THE SONG SAYS")), Is.EqualTo((false, true)));
        }

        [Test]
        public void TwoFingersMuteTwoTracks() {
            tap("PLAY");
            _screen.Press(finger: 0, x: 345, y: 240);
            _screen.Press(finger: 1, x: 345, y: 230 + 9 * 33.4f + 12);
            Assert.That((_synth.IsMuted(0), _synth.IsMuted(9)), Is.EqualTo((true, true)));
        }

        [Test]
        public void AVoiceIsPickedAmongTheEightOfItsFamily() {
            tap("PLAY");
            run(0.1);
            touch(180, 240);
            Assert.That((_paper.Has("BASS"), _paper.Has("Bass 32"), _paper.Has("Bass 39")), Is.EqualTo((true, true, true)));
            tap("Bass 38");
            Assert.That((_synth.VoiceOf(0), _synth.IsChanged(0)), Is.EqualTo(("Bass 38", true)));
            touch(345, 300);   // to the strings
            Assert.That(_paper.Has("STRINGS"), Is.True);
            tap("CLOSE");
            Assert.That(_paper.Has("Bass 38"), Is.True);
            tap("RESET");
            run(0.1);
            Assert.That((_synth.IsChanged(0), _paper.Has("Bass 33")), Is.EqualTo((false, true)));
        }

        [Test]
        public void ADrumHasTheKitsAlone() {
            tap("PLAY");
            run(0.1);
            touch(180, 230 + 9 * 33.4f + 12);
            Assert.That((_paper.Has("DRUM KITS"), _paper.Has("Kit A"), _paper.Has("Kit B"), _paper.Has("Piano")), Is.EqualTo((true, true, true, false)));
        }

        [Test]
        public void TheDrumsOfAnotherBankAreNoBass() {
            // some sound fonts have their kits in bank 120 too, by the rule of GM2.
            var voices = new[] { new Voice(0, 32, "Bass"), new Voice(8, 33, "Wide Bass"), new Voice(120, 32, "Jazz Kit"), new Voice(128, 32, "Jazz Kit") };
            Assert.That(VoiceFamily.ListOf(voices, is_drum: false).Single().Voices.Select(x => x.Name), Is.EqualTo(new[] { "Bass", "Wide Bass" }));
            Assert.That(VoiceFamily.ListOf(voices, is_drum: true).Single().Voices.Select(x => x.Bank), Is.EqualTo(new[] { 128 }));
        }

        [Test]
        public void ALongListGoesWithTheFingerAndPicksNothing() {
            tap("PLAY");
            run(0.1);
            touch(180, 240);
            touch(345, 300);
            Assert.That((_paper.Has("Viola 0"), _paper.Has("Viola 19")), Is.EqualTo((true, false)));
            _screen.Press(finger: 0, x: 100, y: 700);
            for (var y = 700; y > -900; y -= 20) { _screen.Move(finger: 0, y: y); }
            _screen.Release(finger: 0);
            run(0.1);
            Assert.That((_paper.Has("Viola 0"), _paper.Has("Viola 19"), _synth.IsChanged(0)), Is.EqualTo((false, true, false)));
            tap("Viola 19");
            Assert.That((_synth.VoiceOf(0), _synth.BankOf(0)), Is.EqualTo(("Viola 19", 19)));
        }

        [Test]
        public void ASongOfTheListIsPlayedAndASoundFontIsAskedFor() {
            tap("SONGS");
            tap("c");
            Assert.That((_desk.IsWanted, _phone.Song), Is.EqualTo((true, _phone.Songs[2])));
            tap("SOUND");
            touch(150, 250);
            Assert.That(_phone.Asked, Is.EqualTo(_phone.SoundFonts[0]));
        }

        [Test]
        public void NoKeyWorksWhileASoundFontIsOnItsWay() {
            _phone.IsBusy = true;
            tap("PLAY");
            Assert.That((_desk.IsWanted, _paper.Has("LOADING")), Is.EqualTo((false, true)));
            _phone.IsBusy = false;
            tap("PLAY");
            Assert.That((_desk.IsWanted, _paper.Has("LOADING")), Is.EqualTo((true, false)));
        }

        [Test]
        public void ALongTextGoesLeftOneTimeAndStopsAtItsHead() {
            var text = new LongText(face: Face.Key, size: 10, room: 50);   // each letter is 5 wide
            text.Set("0123456789ABCDEF", now: 0);
            text.DrawStill(_paper, 0, 0, 0);
            Assert.That(_paper.Has("012345678…"), Is.True);
            Assert.That((text.Step(1100), text.IsMoving), Is.EqualTo((false, false)));
            Assert.That((text.Step(1300), text.IsMoving), Is.EqualTo((true, true)));
            _paper.Texts.Clear();
            text.DrawMoving(_paper, 0, 0, 0, now: 2200);
            Assert.That(_paper.Texts.Select(x => x.x), Is.EqualTo(new[] { -55f, 69f }).Within(0.01f));   // the head comes 44 after the end
            Assert.That((text.Set("0123456789ABCDEF", now: 2300), text.Step(2300)), Is.EqualTo((false, false)), "the same text goes on");
            Assert.That((text.Step(3500), text.IsMoving, text.Step(9000)), Is.EqualTo((true, false, false)));
        }

        [Test]
        public void NothingIsMadeOnTheHeapWhileASongPlaysAndANameGoesBy() {
            tap("PLAY");
            run(0.5);
            frames(2);
            Assert.That(bytesOfFrames(), Is.EqualTo(0));
            Assert.That(_screen.IsMoving, Is.True);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        long bytesOfFrames() {
            var before = GC.GetAllocatedBytesForCurrentThread();
            frames(100);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        void frames(int count) {
            for (var i = 0; i < count; i++) {
                _synth.Render(_left, _right);
                _now += 10;
                _screen.Look(_now);
                if (_screen.IsStillOld) { _screen.DrawStill(NO_PAPER); }
                _screen.DrawMoving(NO_PAPER);
            }
        }

        static readonly NoPaper NO_PAPER = new();

        void run(double seconds) {
            for (var i = 0; i < Math.Round(seconds * 20); i++) {
                for (var j = 0; j < 5; j++) { _synth.Render(_left, _right); }
                _now += 50;
                _screen.Look(_now);
            }
            _paper.Texts.Clear();
            _screen.DrawStill(_paper);
            _screen.DrawMoving(_paper);
        }

        void touch(float x, float y) {
            _screen.Press(finger: 0, x: x, y: y);
            _screen.Release(finger: 0);
            run(0.05);
        }

        // where the text is seen
        void tap(string text) {
            var (_, x, y) = _paper.Texts.Last(t => t.text == text);
            touch(x + 2, y - 3);
        }

        class Phone : IPhone {
            public bool IsBusy { get; set; }
            public string Song { get; set; } = "";
            public string[] Songs { get; set; } = Array.Empty<string>();
            public string[] SoundFonts { get; set; } = Array.Empty<string>();
            public string Asked = "";
            public bool IsPlaying;
            public void OpenSoundFont(string path) => Asked = path;
            public void OnPlay(bool is_playing) => IsPlaying = is_playing;
        }

        class NoPaper : IPaper {
            public virtual void Box(float x, float y, float width, float height, float round, uint color) { }
            public virtual void Arrow(float x, float y, float size, bool is_left, uint color) { }
            public virtual void Text(string text, float x, float y, Face face, float size, uint color) { }
            public float WidthOf(string text, Face face, float size) => text.Length * size / 2;
            public virtual void SetEdge(float x, float y, float width, float height) { }
            public virtual void ClearEdge() { }
        }

        class Paper : NoPaper {
            public readonly List<(string text, float x, float y)> Texts = new();
            public override void Text(string text, float x, float y, Face face, float size, uint color) => Texts.Add((text, x, y));
            public bool Has(string text) => Texts.Any(t => t.text == text);
        }
    }
}
