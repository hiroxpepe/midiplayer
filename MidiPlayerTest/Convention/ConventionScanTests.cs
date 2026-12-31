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

#nullable enable

using NUnit.Framework;

namespace MidiPlayerTest.Convention {
    /// <summary>
    /// Which files the rules look at.
    /// </summary>
    [TestFixture]
    public class ConventionScanTests
    {
        [TestCase("C:/Projects/midiplayer/MidiPlayer.Droid/PlayScreen.cs", true)]
        [TestCase("C:/Projects/midiplayer/MidiPlayer.Droid/obj/Debug/App.g.cs", false)]
        [TestCase("C:/Projects/midiplayer/MidiPlayer.Check/bin/Debug/a.cs", false)]
        public void OwnFile_IsNoBuildOutput(string path, bool is_own)
        {
            Assert.That(ConventionScan.is_own_file(path), Is.EqualTo(is_own));
        }

        [Test]
        public void EachProject_IsFound()
        {
            foreach (var project in ConventionScan.TARGET_DIRS)
                Assert.That(ConventionScan.find_dir(project), Is.Not.Empty, project);
        }
    }
}
