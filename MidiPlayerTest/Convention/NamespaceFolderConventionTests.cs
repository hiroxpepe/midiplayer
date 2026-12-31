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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace MidiPlayerTest.Convention {
    /// <summary>
    /// Verifies that every source file's declared namespace matches its physical
    /// folder, under this repo's source-root convention.
    ///
    /// Convention, for each project of ConventionScan.TARGET_DIRS:
    ///   MidiPlayer.Droid/&lt;A&gt;/Foo.cs  ->  namespace MidiPlayer.Droid.&lt;A&gt;
    ///   - files directly in the folder of the project map to the name of that folder.
    ///   - COLLAPSE_FOLDERS: any folder at/under one of these collapses to that
    ///     folder's namespace, ignoring deeper sub-folders.
    ///
    /// PORTING: this rule uses ConventionScan.TARGET_DIRS for its root, so it
    /// follows whatever that file already points at in this repo.
    /// </summary>
    [TestFixture]
    [Category("Convention")]
    public class NamespaceFolderConventionTests
    {
        static readonly Regex NamespaceLine =
            new(@"^\s*namespace\s+([A-Za-z0-9_.]+)\s*(?:;|\{)?\s*$", RegexOptions.Compiled);

        /// <summary>A single folder-&gt;namespace convention to enforce over one source tree.</summary>
        sealed record ConventionRule(string RootDir, string RootNamespace, string[] CollapseFolders);

        // Each project has the namespace of its folder.
        static IEnumerable<ConventionRule> project_rules() =>
            ConventionScan.TARGET_DIRS.Select(dir => new ConventionRule(dir, dir, new string[] { }));

        // ── map a folder (relative to root) to the namespace it must declare ──
        static string expected_namespace(string rel_dir, ConventionRule rule)
        {
            rel_dir = rel_dir.Replace(Path.DirectorySeparatorChar, '/').Trim('/');
            if (rel_dir is "" or ".") return rule.RootNamespace;
            var parts = rel_dir.Split('/');
            if (rule.CollapseFolders.Contains(parts[0]))
                return rule.RootNamespace + "." + parts[0];
            return rule.RootNamespace + "." + string.Join(".", parts);
        }

        // ── first declared namespace in a file, or null ──
        static string? first_namespace(string path)
        {
            foreach (var line in File.ReadLines(path)) {
                var m = NamespaceLine.Match(line);
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        /// <summary>
        /// Walk the rule's source tree and return human-readable mismatch lines.
        /// Empty list == fully compliant. Files with no namespace are ignored (they
        /// are not folder-bound types); flip `strict` to flag them too.
        /// </summary>
        static List<string> scan_for_mismatches(string root_dir, ConventionRule rule, bool strict)
        {
            var mismatches = new List<string>();
            foreach (var path in Directory.EnumerateFiles(root_dir, "*.cs", SearchOption.AllDirectories)) {
                var rel = Path.GetRelativePath(root_dir, path).Replace(Path.DirectorySeparatorChar, '/');
                if (rel.StartsWith("bin/") || rel.Contains("/bin/") ||
                    rel.StartsWith("obj/") || rel.Contains("/obj/")) continue;

                var rel_dir = Path.GetDirectoryName(rel)?.Replace(Path.DirectorySeparatorChar, '/') ?? "";
                var expected = expected_namespace(rel_dir, rule);
                var actual = first_namespace(path);

                if (actual == null) {
                    if (strict)
                        mismatches.Add($"{rel}: (no namespace), expected '{expected}'");
                    continue;
                }
                if (actual != expected)
                    mismatches.Add($"{rel}: declares '{actual}', expected '{expected}'");
            }
            mismatches.Sort(StringComparer.Ordinal);
            return mismatches;
        }

        [TestCaseSource(nameof(project_rules))]
        public void Sources_NamespacesMatchFolders(object project)
        {
            var rule = (ConventionRule) project;
            var root = ConventionScan.find_dir(rule.RootDir);
            Assume.That(root, Is.Not.Empty, $"{rule.RootDir}/ source root not found from test dir.");

            var mismatches = scan_for_mismatches(root, rule, strict: false);

            Assert.That(mismatches, Is.Empty,
                "namespace/folder mismatches found:\n  " + string.Join("\n  ", mismatches));
        }

        [TestCaseSource(nameof(project_rules))]
        public void Sources_NoFileMissingNamespace(object project)
        {
            var rule = (ConventionRule) project;
            var root = ConventionScan.find_dir(rule.RootDir);
            Assume.That(root, Is.Not.Empty, $"{rule.RootDir}/ source root not found from test dir.");

            var missing = scan_for_mismatches(root, rule, strict: true)
                .Where(line => line.Contains("(no namespace)"))
                // AssemblyInfo.cs holds only assembly-level attributes; C#
                // itself puts those outside any namespace, so this file is
                // correct exactly as it is, by long-standing convention.
                .Where(line => !line.StartsWith("AssemblyInfo.cs:"))
                .ToList();

            Assert.That(missing, Is.Empty,
                "files without a namespace declaration:\n  " + string.Join("\n  ", missing));
        }
    }
}
