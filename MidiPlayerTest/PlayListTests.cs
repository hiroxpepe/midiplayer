
using System.IO;
using NUnit.Framework;

using MidiPlayer;

namespace MidiPlayerTest {
    [TestFixture]
    public class PlayListTests {
#nullable enable

        [Test]
        public void NextTest1() {
            PlayList target = new();
            target.Add("file1.mid");
            target.Add("file2.mid");
            target.Add("file3.mid");
            foreach (var name in new[] { "file1.mid", "file2.mid", "file3.mid", "file1.mid", "file2.mid" }) {
                Assert.That(target.Next, Is.EqualTo(name));
            }
            target.Add("file4.mid");
            foreach (var name in new[] { "file3.mid", "file4.mid", "file1.mid", "file2.mid", "file3.mid", "file4.mid" }) {
                Assert.That(target.Next, Is.EqualTo(name));
            }
        }

        [Test]
        public void LoadTakesTheFolderAndBeginsWithTheGivenSong() {
            var dir = Directory.CreateTempSubdirectory().FullName;
            foreach (var name in new[] { "b.MID", "c.midi", "a.mid", "z.txt" }) { File.WriteAllText(Path.Combine(dir, name), ""); }
            PlayList target = new();
            target.Add("old.mid");
            target.Load(Path.Combine(dir, "b.MID"));
            foreach (var name in new[] { "b.MID", "c.midi", "a.mid", "b.MID" }) {
                Assert.That(Path.GetFileName(target.Next), Is.EqualTo(name));
            }
            Directory.Delete(dir, recursive: true);
        }
    }
}
