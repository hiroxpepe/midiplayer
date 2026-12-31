
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;

namespace MidiPlayerTest.Droid {
    [TestFixture]
    public class IconTests {
#nullable enable

        static readonly XNamespace ANDROID = "http://schemas.android.com/apk/res/android";

        [Test]
        public void TheIconIsMadeOfItsTwoLayers() {
            foreach (var name in new[] { "ic_launcher.xml", "ic_launcher_round.xml" }) {
                var icon = open(name);
                Assert.That((string?) icon.Element("background")!.Attribute(ANDROID + "drawable"), Is.EqualTo("@color/ic_launcher_background"));
                Assert.That((string?) icon.Element("foreground")!.Attribute(ANDROID + "drawable"), Is.EqualTo("@drawable/ic_launcher_front"));
            }
            Assert.That(open("ic_launcher_background.xml").Element("color")!.Value, Is.EqualTo("#FFAB3D"));
        }

        [Test]
        public void TheThreeBarsAreInsideTheSmallestShapeOfAPhone() {
            var icon = open("ic_launcher_front.xml");
            Assert.That((float) icon.Attribute(ANDROID + "viewportWidth")!, Is.EqualTo(432));
            var bars = icon.Elements("path").ToArray();
            Assert.That(bars.Select(x => (string?) x.Attribute(ANDROID + "fillColor")), Is.EqualTo(new[] { "#1E1F21", "#1E1F21", "#FFFFFF" }));
            foreach (var bar in bars) {
                var numbers = ((string) bar.Attribute(ANDROID + "pathData")!).Split(new[] { 'M', 'L', 'Q', 'Z', ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                for (var i = 0; i < numbers.Length; i += 2) {
                    Assert.That(Math.Sqrt(Math.Pow(numbers[i] - 216, 2) + Math.Pow(numbers[i + 1] - 216, 2)), Is.LessThan(144), "a circle of 288 is what each phone shows");
                }
            }
        }

        static XElement open(string name) {
            return XElement.Load(Path.Combine(AppContext.BaseDirectory, "icon", name));
        }
    }
}
