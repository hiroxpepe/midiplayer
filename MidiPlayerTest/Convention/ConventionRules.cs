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

using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MidiPlayerTest.Convention {
    /// <summary>
    /// The rules themselves. Pure: takes a source string, returns violation strings.
    /// No filesystem, no paths, no compilation. That is what makes them testable with
    /// mock code snippets.
    ///
    /// Naming rules
    ///   1. private / mutable-static fields  -> _snake_case
    ///   2. const / static-readonly fields   -> UPPER_SNAKE
    ///   3. locals, foreach vars, parameters -> snake_case
    ///   4. exposed methods / properties     -> PascalCase
    ///   5. private methods / properties     -> camelCase
    ///   6. enum members                     -> PascalCase
    ///   7. spelling: expand abbreviations, upper-case true acronyms
    ///
    /// Order rule
    ///   StyleCop element kind, then accessibility, then static-before-instance.
    ///
    /// PORTING: only EXPAND / UPPER are repo specific.
    /// </summary>
    static class ConventionRules
    {
        static readonly Regex SNAKE = new(@"^[a-z][a-z0-9_]*$", RegexOptions.Compiled);
        static readonly Regex SNAKE_FIELD = new(@"^_[a-z][a-z0-9_]*$", RegexOptions.Compiled);
        static readonly Regex UPPER_SNAKE = new(@"^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled);
        static readonly Regex PASCAL = new(@"^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);
        static readonly Regex CAMEL = new(@"^[a-z][A-Za-z0-9]*$", RegexOptions.Compiled);

        // A name is spelled from known words. The word lists hold the words this
        // project accepts. PORTING: only the word lists are repo specific.
        //   plain_words   — Basic English plus the plain code words of this repo
        //   project_words — the made-up names of this repo (webio, crown, ...)
        //   unit_marks    — unit marks kept in print form (hz, db, ms, ...)
        static readonly HashSet<string> BASIC_WORDS = load_words("basic_words.md");
        static readonly HashSet<string> LANG_WORDS = load_words("lang_words.md");
        static readonly HashSet<string> PLAIN_WORDS = load_words("standard_words.md");
        static readonly HashSet<string> DRAFT_WORDS = load_words("draft_words.md");
        static readonly HashSet<string> PROJECT_WORDS = load_words("project_words.md");
        static readonly HashSet<string> UNIT_WORDS = load_words("unit_words.md");
        static readonly HashSet<string> LETTER_WORDS = load_words("letter_words.md");
        static readonly HashSet<string> SINGLE_WORDS = load_words("single_words.md");
        // Methods a framework calls by name (Unity messages like OnEnable). Their
        // names are fixed by the framework, so the casing check skips them. The file
        // is optional: a plain dotnet project has none, so the set is empty and the
        // check behaves as before.
        static readonly HashSet<string> UNITY_METHODS = load_words("unity_methods.md");
        static readonly HashSet<string> TECH_TERMS = load_tech_terms();
        static readonly HashSet<string> NAMING_EXCEPTIONS = load_naming_exceptions();

        // The tech-terms list is the same one the documents use. Each entry is a
        // line "**term** — sense", so the term is the text in the first bold span.
        static HashSet<string> load_tech_terms()
        {
            var here = Path.GetDirectoryName(typeof(ConventionRules).Assembly.Location) ?? ".";
            for (var dir = here; dir != null; dir = Path.GetDirectoryName(dir)) {
                var path = Path.Combine(dir, "docs", "standard", "tech_terms.md");
                if (File.Exists(path)) {
                    var set = new HashSet<string>();
                    foreach (var line in File.ReadAllLines(path)) {
                        var m = Regex.Match(line, @"^\*\*([A-Za-z][A-Za-z0-9 ]*)\*\*");
                        if (m.Success)
                            foreach (var w in m.Groups[1].Value.Split(' '))
                                if (w.Length > 0) set.Add(w.ToLowerInvariant());
                    }
                    return set;
                }
            }
            return new HashSet<string>();
        }

        static HashSet<string> load_words(string file_name)
        {
            var here = Path.GetDirectoryName(typeof(ConventionRules).Assembly.Location) ?? ".";
            // Walk up to the test project folder, where the vocabulary folder sits.
            for (var dir = here; dir != null; dir = Path.GetDirectoryName(dir)) {
                var path = Path.Combine(dir, "vocabulary", file_name);
                if (File.Exists(path))
                    return new HashSet<string>(
                        File.ReadAllLines(path)
                            .Where(line => line.StartsWith("+ "))
                            .SelectMany(line => line.Substring(2).Trim().ToLowerInvariant()
                                .Split(' ', StringSplitOptions.RemoveEmptyEntries))
                            .Where(w => w.Length > 0));
            }
            return new HashSet<string>();
        }

        // Each line is one exact "TypeName.member_name" entry — case-sensitive,
        // never split or lower-cased, unlike the word lists above, since this
        // names a specific member rather than an English word part.
        static HashSet<string> load_naming_exceptions()
        {
            var here = Path.GetDirectoryName(typeof(ConventionRules).Assembly.Location) ?? ".";
            for (var dir = here; dir != null; dir = Path.GetDirectoryName(dir)) {
                var path = Path.Combine(dir, "vocabulary", "naming_exceptions.md");
                if (File.Exists(path))
                    return new HashSet<string>(
                        File.ReadAllLines(path)
                            .Where(line => line.StartsWith("+ "))
                            .Select(line => line.Substring(2).Trim())
                            .Where(w => w.Length > 0));
            }
            return new HashSet<string>();
        }

        // Split a name into its word parts, keeping the original case of each part:
        // "buildTabCount" -> build, Tab, Count; "NodeID" -> Node, ID;
        // "CrownGoURLs" -> Crown, Go, URL, s; "read_answer" -> read, answer.
        static IEnumerable<string> word_parts(string identifier)
        {
            var trimmed = identifier.Trim('_');
            // A run of caps that ends in a lone lower 's' is a plural letter word
            // (URLs -> URL + s), so the caps run stops before that 's' — but
            // only when the run is a real, multi-letter acronym. A single
            // capital letter (the "A" in "As", the "V" in "Vs") is not an
            // acronym; it is the first letter of an ordinary word, so it must
            // never be peeled off this way — that was the bug: "ExportsNodeAs
            // Subgraph" split into "As" + "Subgraph" was instead reading "As"
            // as "A" + "s", the fake acronym "A" plus a fake plural marker.
            foreach (Match m in Regex.Matches(trimmed,
                    @"B?[0-9]+F(?![a-zA-Z0-9])" +
                    @"|(?=[0-9A-F]{6}(?![A-Za-z0-9]))(?=[0-9A-F]*[0-9])[0-9A-F]{6}" +
                    @"|[0-9]+(?:KB|MB|GB|TB|KHZ|MHZ|GHZ|HZ|MS|K)(?![A-Za-z0-9])" +
                    @"|[0-9]+[A-Z]+(?![a-z])|[A-Z]{2,}(?=s(?![a-z]))|[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+"))
                yield return m.Value;
        }

        // A 6-character hex color literal (E2246B, FFFFFF): all hex digits, at
        // least one actual digit so a plain word like "ABCDEF" still goes through
        // the ordinary all-caps acronym path instead of this one.
        static bool is_hex_color(string part) =>
            part.Length == 6 && part.All(c => "0123456789ABCDEF".Contains(c)) && part.Any(char.IsDigit);

        // A digit run followed by a known size/frequency unit suffix (100K, 1KB,
        // 60Hz already splits into 60+Hz on its own): the unit is fixed by
        // convention, not a project word, so no registration is needed.
        static readonly string[] UNIT_SUFFIXES = { "KB", "MB", "GB", "TB", "KHZ", "MHZ", "GHZ", "HZ", "MS", "K" };
        static bool is_digit_with_unit_suffix(string part) {
            if (!char.IsDigit(part[0])) return false;
            foreach (var suffix in UNIT_SUFFIXES) {
                if (part.EndsWith(suffix, StringComparison.Ordinal)) {
                    var digits = part.Substring(0, part.Length - suffix.Length);
                    if (digits.Length > 0 && digits.All(char.IsDigit)) return true;
                }
            }
            return false;
        }

        static bool known_word(string part)
        {
            var lower = part.ToLowerInvariant();
            return BASIC_WORDS.Contains(lower) || LANG_WORDS.Contains(lower) || PLAIN_WORDS.Contains(lower) || DRAFT_WORDS.Contains(lower) || PROJECT_WORDS.Contains(lower)
                || UNIT_WORDS.Contains(lower) || TECH_TERMS.Contains(lower)
                || part.All(char.IsDigit)
                || is_hex_color(part) || is_digit_with_unit_suffix(part);
        }

        // An all-caps letter word (ID, API, JSON): two or more letters, all upper
        // case, in the raw name. This is the print form of a letter word, so it is
        // accepted as is. A part like "Id" is not all caps, so it is not accepted
        // here — it must be spelled "ID" or be a known plain word.
        static bool is_all_caps_letter_word(string part) =>
            part.Length >= 2 && part.All(char.IsUpper);

        // ---- naming ----------------------------------------------------------

        internal static List<string> find_naming_violations(string code, string label)
        {
            var found = new List<string>();
            var root = CSharpSyntaxTree.ParseText(code).GetRoot();

            foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>()) {
                bool is_const = has(field.Modifiers, "const");
                bool is_static_readonly = has(field.Modifiers, "static") && has(field.Modifiers, "readonly");
                foreach (var variable in field.Declaration.Variables) {
                    var id = variable.Identifier.ValueText;
                    if (is_const || is_static_readonly) {
                        if (!UPPER_SNAKE.IsMatch(id))
                            found.Add($"{label}:{line(variable)}: const '{id}' must be UPPER_SNAKE");
                    } else if (exposed(field.Modifiers)) {
                        if (is_naming_exception(variable, id)) continue;
                        // An exposed mutable field on a [Serializable] type is a
                        // JSON-mapping field, and one on a [StructLayout] type is a
                        // mirror of an outside (native) structure: snake_case is its
                        // external form. Anywhere else an exposed field is PascalCase.
                        if (in_serializable_type(variable) || in_interop_struct(variable)) {
                            if (!PASCAL.IsMatch(id) && !SNAKE.IsMatch(id))
                                found.Add($"{label}:{line(variable)}: outside-shape field '{id}' must be snake_case or PascalCase");
                        } else if (!PASCAL.IsMatch(id)) {
                            found.Add($"{label}:{line(variable)}: field '{id}' must be PascalCase");
                        }
                    } else {
                        if (!SNAKE_FIELD.IsMatch(id))
                            found.Add($"{label}:{line(variable)}: field '{id}' must be _snake_case");
                    }
                }
            }

            foreach (var declarator in root.DescendantNodes().OfType<VariableDeclaratorSyntax>()) {
                if (declarator.Parent?.Parent is FieldDeclarationSyntax) continue;
                // Event field declarations are members, not locals; they are checked
                // by the dedicated event loop below with the exposed/PascalCase rule.
                if (declarator.Parent?.Parent is EventFieldDeclarationSyntax) continue;
                var id = declarator.Identifier.ValueText;
                // A local declared with the const keyword is a genuine compile-time
                // constant, the same as a const field — UPPER_SNAKE, not snake_case.
                bool is_local_const = declarator.Parent?.Parent is LocalDeclarationStatementSyntax local_decl
                    && has(local_decl.Modifiers, "const");
                if (is_local_const) {
                    if (!UPPER_SNAKE.IsMatch(id))
                        found.Add($"{label}:{line(declarator)}: local const '{id}' must be UPPER_SNAKE");
                } else if (!SNAKE.IsMatch(id)) {
                    found.Add($"{label}:{line(declarator)}: local '{id}' must be snake_case");
                }
            }

            foreach (var ev in root.DescendantNodes().OfType<EventFieldDeclarationSyntax>()) {
                if (has(ev.Modifiers, "override")) continue;
                foreach (var variable in ev.Declaration.Variables) {
                    check_casing(found, label, variable, variable.Identifier.ValueText, ev.Modifiers, "event");
                    check_participle(found, label, variable, variable.Identifier.ValueText);
                }
            }

            foreach (var ev in root.DescendantNodes().OfType<EventDeclarationSyntax>()) {
                if (has(ev.Modifiers, "override")) continue;
                if (ev.ExplicitInterfaceSpecifier != null) continue;
                check_casing(found, label, ev, ev.Identifier.ValueText, ev.Modifiers, "event");
                check_participle(found, label, ev, ev.Identifier.ValueText);
            }

            foreach (var each in root.DescendantNodes().OfType<ForEachStatementSyntax>()) {
                var id = each.Identifier.ValueText;
                // A plain "_" is the C# discard token, not a real name — it
                // carries no spelling of its own, so the snake_case rule
                // does not apply to it.
                if (id != "_" && !SNAKE.IsMatch(id))
                    found.Add($"{label}:{line(each)}: foreach var '{id}' must be snake_case");
            }

            foreach (var parameter in root.DescendantNodes().OfType<ParameterSyntax>()) {
                var id = parameter.Identifier.ValueText;
                if (id.Length == 0) continue;
                if (in_overriding_member(parameter)) continue;
                if (in_extern_member(parameter)) continue;
                if (is_bare_naming_exception(id)) continue;
                if (!SNAKE.IsMatch(id))
                    found.Add($"{label}:{line(parameter)}: parameter '{id}' must be snake_case");
            }

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>()) {
                if (has(method.Modifiers, "override")) continue;
                if (has(method.Modifiers, "extern")) continue;
                if (method.ExplicitInterfaceSpecifier != null) continue;
                if (method.Parent is InterfaceDeclarationSyntax) continue;
                if (UNITY_METHODS.Contains(method.Identifier.ValueText.ToLowerInvariant())) continue;
                check_casing(found, label, method, method.Identifier.ValueText, method.Modifiers, "method");
            }

            foreach (var property in root.DescendantNodes().OfType<PropertyDeclarationSyntax>()) {
                if (has(property.Modifiers, "override")) continue;
                if (property.ExplicitInterfaceSpecifier != null) continue;
                if (property.Parent is InterfaceDeclarationSyntax) continue;
                // A public property on a [Serializable] type is a JSON-mapping
                // property: its name is the external JSON key, so snake_case is
                // correct and PascalCase is not required. See tech_terms JSON entry.
                if (exposed(property.Modifiers) && in_serializable_type(property)) {
                    var pid = property.Identifier.ValueText;
                    if (!PASCAL.IsMatch(pid) && !SNAKE.IsMatch(pid))
                        found.Add($"{label}:{line(property)}: json property '{pid}' must be snake_case or PascalCase");
                    continue;
                }
                check_casing(found, label, property, property.Identifier.ValueText, property.Modifiers, "property");
            }

            foreach (var member in root.DescendantNodes().OfType<EnumMemberDeclarationSyntax>()) {
                var id = member.Identifier.ValueText;
                if (is_naming_exception(member, id)) continue;
                if (!PASCAL.IsMatch(id))
                    found.Add($"{label}:{line(member)}: enum member '{id}' must be PascalCase");
            }

            // Type names (class, struct, interface, enum, record) are always
            // PascalCase. The print rule holds here too: a letter word in a type
            // name is all caps (JSON, not Json), held to by the spelling pass below.
            foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()) {
                var id = type.Identifier.ValueText;
                if (is_bare_naming_exception(id)) continue;
                if (!PASCAL.IsMatch(id))
                    found.Add($"{label}:{line(type)}: type '{id}' must be PascalCase");
            }

            // A member with no access modifier is already private by C# default,
            // so writing the keyword out is redundant noise. Say it once here
            // instead of on every field, method, and property.
            foreach (var member in root.DescendantNodes().OfType<MemberDeclarationSyntax>()) {
                if (has(modifiers_of(member), "private"))
                    found.Add($"{label}:{line(member)}: '{name_of(member)}' must omit the redundant 'private' keyword");
            }

            // Namespace names are PascalCase in every dotted segment (MidiPlayer.Core,
            // not animo.core). The spelling pass below also holds for each segment.
            foreach (var ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>()) {
                foreach (var seg in ns.Name.ToString().Split('.')) {
                    if (!PASCAL.IsMatch(seg))
                        found.Add($"{label}:{line(ns)}: namespace segment '{seg}' must be PascalCase");
                }
            }

            // Spelling applies only to names WE declare. Names that come from outside
            // (platform and SDK members) are not ours to rename, so call sites and
            // member accesses are not scanned.
            //
            // A name is spelled from known words: each word part is a plain word, a
            // project word, or a unit mark; or it is an all-caps letter word. A part
            // that is none of these is a short form or a hard word, and is flagged.
            foreach (var (id, at, node) in declared_names(root)) {
                if (is_naming_exception(node, id) || is_bare_naming_exception(id)) continue;
                var parts = word_parts(id).ToList();
                for (var pi = 0; pi < parts.Count; pi++) {
                    var part = parts[pi];
                    // A lone 's' right after a letter word is the plural marker
                    // (URLs -> URL, s), so it is not a one-letter name.
                    if (part == "s" && pi > 0 && parts[pi - 1].All(char.IsUpper)) continue;
                    part = strip_trailing_digits(part);
                    if (part.Length == 1) {
                        if (char.IsDigit(part[0])) continue;
                        if (!SINGLE_WORDS.Contains(part.ToLowerInvariant()))
                            found.Add($"{label}:{at}: '{id}' has the one-letter name '{part}', use a full word");
                        continue;
                    }
                    // A letter word must be in its all-caps print form. 'Id' (only
                    // capitalized) must be 'ID'. A lower-case 'id' inside a
                    // snake_case name is fine, so only a capitalized-not-all-caps
                    // part is held here.
                    var lower = part.ToLowerInvariant();
                    if (LETTER_WORDS.Contains(lower) && !part.All(char.IsUpper) && char.IsUpper(part[0])) {
                        found.Add($"{label}:{at}: '{id}' has the letter word '{part}', use '{lower.ToUpperInvariant()}'");
                        continue;
                    }
                    if (known_word(part)) continue;
                    if (is_all_caps_letter_word(part)) continue;
                    found.Add($"{label}:{at}: '{id}' has the unknown word part '{part}', use a full plain word");
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        // Identifiers introduced by this file: types, members, locals, parameters.
        // Overrides and explicit interface implementations are excluded because their
        // names are fixed by the external type they come from.
        static IEnumerable<(string id, int at, SyntaxNode node)> declared_names(SyntaxNode root)
        {
            foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                yield return (type.Identifier.ValueText, line(type), type);

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>()) {
                if (has(method.Modifiers, "override") || has(method.Modifiers, "extern")) continue;
                if (method.ExplicitInterfaceSpecifier != null) continue;
                if (UNITY_METHODS.Contains(method.Identifier.ValueText.ToLowerInvariant())) continue;
                yield return (method.Identifier.ValueText, line(method), method);
            }

            foreach (var property in root.DescendantNodes().OfType<PropertyDeclarationSyntax>()) {
                if (has(property.Modifiers, "override") || property.ExplicitInterfaceSpecifier != null) continue;
                yield return (property.Identifier.ValueText, line(property), property);
            }

            foreach (var declarator in root.DescendantNodes().OfType<VariableDeclaratorSyntax>())
                yield return (declarator.Identifier.ValueText, line(declarator), declarator);

            foreach (var ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
                foreach (var seg in ns.Name.ToString().Split('.'))
                    yield return (seg, line(ns), ns);

            foreach (var each in root.DescendantNodes().OfType<ForEachStatementSyntax>())
                yield return (each.Identifier.ValueText, line(each), each);

            foreach (var parameter in root.DescendantNodes().OfType<ParameterSyntax>()) {
                if (parameter.Identifier.ValueText.Length == 0) continue;
                if (in_overriding_member(parameter)) continue;
                if (in_extern_member(parameter)) continue;
                yield return (parameter.Identifier.ValueText, line(parameter), parameter);
            }

            foreach (var member in root.DescendantNodes().OfType<EnumMemberDeclarationSyntax>())
                yield return (member.Identifier.ValueText, line(member), member);
        }

        // The nearest enclosing type's own name, so a member can be looked up
        // in NAMING_EXCEPTIONS as "TypeName.member_name" — the exact member,
        // never just the short name, so an unrelated member elsewhere that
        // happens to share it is never accidentally covered too.
        static string? enclosing_type_name(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent)
                if (current is BaseTypeDeclarationSyntax type)
                    return type.Identifier.ValueText;
            return null;
        }

        static bool is_naming_exception(SyntaxNode node, string member_name)
        {
            var type_name = enclosing_type_name(node);
            return type_name != null && NAMING_EXCEPTIONS.Contains($"{type_name}.{member_name}");
        }

        // For a type name or a parameter, there is no meaningful enclosing
        // "TypeName.member" pair — a type name IS the type, and a parameter
        // like the discard "_" recurs identically across many unrelated
        // methods. Such entries are listed plain, with no dot, in
        // naming_exceptions.md.
        static bool is_bare_naming_exception(string name) => NAMING_EXCEPTIONS.Contains(name);

        static void check_casing(List<string> found, string label, SyntaxNode node,
            string id, SyntaxTokenList modifiers, string kind)
        {
            bool want_pascal = exposed(modifiers);
            // An exception applies to the member regardless of which case it
            // would otherwise be held to — a private member that must stay
            // camelCase can be excused exactly the same way an exposed one is.
            if (is_naming_exception(node, id)) return;
            bool ok = want_pascal ? PASCAL.IsMatch(id) : CAMEL.IsMatch(id);
            if (!ok)
                found.Add($"{label}:{line(node)}: {kind} '{id}' must be {(want_pascal ? "PascalCase" : "camelCase")}");
        }

        // ---- file name ------------------------------------------------------

        // The file name (without .cs) must follow the same print rule as a type
        // name: no short forms, letter words in all caps. A file holding type JSON
        // is JSON.cs, not Json.cs.
        // A trailing run of digits on a word part is an index or count, not
        // part of its spelling ("a0", "bw12", "pattern8") — strip it before
        // judging the word itself. A part that is nothing BUT digits is left
        // alone here (handled by its own digit-only path in each caller).
        // An event name's last word must be a past participle (a single,
        // completed happening — "Requested", "Started") or a present
        // participle (an ongoing state — "Playbacking"), never the plain verb
        // a command would use ("RequestTransition"). Checked as a plain
        // suffix on the last word: "-ed" or "-ing". This is a shape check,
        // not a true grammar check, and is only ever applied to the last
        // word part of the identifier.
        //
        // Deliberately narrower than check_casing's signature: this rule has
        // exactly one caller kind (an event), so it takes no `modifiers` or
        // `kind` label. If a future member kind ever needs the same rule,
        // widen the signature then — matching check_casing's shape today,
        // before a second caller exists, would only be guessing at a shape
        // no real second use has confirmed yet.
        static void check_participle(List<string> found, string label, SyntaxNode node, string id)
        {
            if (is_naming_exception(node, id)) return;
            var parts = word_parts(id).ToList();
            if (parts.Count == 0) return;
            var last = parts[parts.Count - 1].ToLowerInvariant();
            if (last.EndsWith("ed") || last.EndsWith("ing")) return;
            found.Add($"{label}:{line(node)}: event '{id}' must end in a past or present participle");
        }

        static string strip_trailing_digits(string part)
        {
            int end = part.Length;
            while (end > 0 && char.IsDigit(part[end - 1])) end--;
            return end > 0 && end < part.Length ? part.Substring(0, end) : part;
        }

        internal static List<string> find_filename_violations(string file_name)
        {
            var found = new List<string>();
            var stem = file_name.EndsWith(".cs") ? file_name.Substring(0, file_name.Length - 3) : file_name;
            foreach (var raw_part in word_parts(stem)) {
                var part = strip_trailing_digits(raw_part);
                if (part.Length == 1) {
                    if (!SINGLE_WORDS.Contains(part.ToLowerInvariant()))
                        found.Add($"{file_name}: file name has the one-letter name '{part}', use a full word");
                    continue;
                }
                if (known_word(part)) continue;
                if (is_all_caps_letter_word(part)) continue;
                found.Add($"{file_name}: file name has the unknown word part '{part}', use a full plain word");
            }
            return found;
        }

        // ---- order -----------------------------------------------------------

        internal static List<string> find_order_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();

            foreach (var type in unit.DescendantNodes().OfType<TypeDeclarationSyntax>()) {
                if (type is InterfaceDeclarationSyntax) continue;
                var members = type.Members;
                if (members.Count < 2) continue;
                (int, int, int, int) high = (-1, -1, -1, -1);
                foreach (var member in members) {
                    var key = key_of(member);
                    if (key.CompareTo(high) < 0) {
                        var at = tree.GetLineSpan(member.Span).StartLinePosition.Line + 1;
                        found.Add($"{label}:{at}: '{type.Identifier.Text}.{name_of(member)}' is out of StyleCop order");
                    }
                    if (key.CompareTo(high) > 0) high = key;
                }
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        // A type, a method body, or a control-flow block must open its brace on
        // the same line as the line before it — `void run() {`, not `void run()`
        // then `{` alone on the next line.
        internal static List<string> find_brace_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();

            void check(SyntaxToken open_brace)
            {
                var prev = open_brace.GetPreviousToken();
                if (prev.IsKind(SyntaxKind.None)) return;
                var brace_line = tree.GetLineSpan(open_brace.Span).StartLinePosition.Line;
                var prev_line = tree.GetLineSpan(prev.Span).StartLinePosition.Line;
                if (brace_line != prev_line)
                    found.Add($"{label}:{brace_line + 1}: opening brace must join the line above, not stand alone");
            }

            foreach (var block in unit.DescendantNodes().OfType<BlockSyntax>())
                check(block.OpenBraceToken);

            foreach (var type in unit.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                check(type.OpenBraceToken);

            foreach (var ns in unit.DescendantNodes().OfType<NamespaceDeclarationSyntax>())
                check(ns.OpenBraceToken);

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        // A file's using directives fall into three groups, in this order:
        // System, then Unity or any other third-party OSS library, then this
        // project's own namespace. Within that, the file need not be
        // alphabetical — only the group order is held to.
        internal static List<string> find_using_order_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();

            var own_ns = unit.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
            var own_root = own_ns?.Name.ToString().Split('.')[0];

            int group_of(string name)
            {
                var root = name.Split('.')[0];
                if (root == "System") return 0;
                if (own_root != null && root == own_root) return 2;
                return 1;
            }

            int high = -1;
            var static_seen_for_root = new HashSet<string>();
            var finished_roots = new HashSet<string>();
            string? current_root = null;
            UsingDirectiveSyntax? previous = null;
            foreach (var u in unit.DescendantNodes().OfType<UsingDirectiveSyntax>()) {
                if (u.Alias != null) continue; // an alias's own name is ours to choose; no external root to group by
                var name = u.Name?.ToString() ?? "";
                var group = group_of(name);
                if (group < high) {
                    var at = tree.GetLineSpan(u.Span).StartLinePosition.Line + 1;
                    found.Add($"{label}:{at}: using '{name}' is out of group order (system, then third-party, then own code)");
                }
                if (group > high) high = group;

                var root = name.Split('.')[0];

                // Every using drawn from one root (UnityEngine, UniRx, ...)
                // stays in one run held whole, with no other root between — once a different root has
                // begun, an earlier root reappearing later means that root's
                // lines were left spread apart instead of kept together.
                if (root != current_root) {
                    if (current_root != null) finished_roots.Add(current_root);
                    if (finished_roots.Contains(root)) {
                        var at = tree.GetLineSpan(u.Span).StartLinePosition.Line + 1;
                        found.Add($"{label}:{at}: using '{name}' is separated from its own root's other usings");
                    }
                    current_root = root;
                }

                // Within one ROOT namespace (UnityEngine, Sample, ...), a
                // plain `using X;` always sorts before any `using static
                // X.Y;` drawn from that same root — the type itself is the
                // root's main entry, its static members are a further
                // detail, listed only once the plain form is in. Two
                // different roots sharing the same group (UnityEngine and
                // UniRx are both "third-party") are unrelated to each other
                // here, so a plain using from a fresh root never trips on a
                // static left behind by an earlier root in the same group.
                bool is_static = u.StaticKeyword.IsKind(SyntaxKind.StaticKeyword);
                if (is_static) {
                    static_seen_for_root.Add(root);
                } else if (static_seen_for_root.Contains(root)) {
                    var at = tree.GetLineSpan(u.Span).StartLinePosition.Line + 1;
                    found.Add($"{label}:{at}: using '{name}' must come before 'using static' in its group");
                }

                // The using block is one continuous run — grouping is by order
                // alone, never by a blank line between one using and the next.
                // A comment or a #if/#endif line between two usings is a real
                // annotation, not the pattern this rule targets, so only a
                // truly empty line in the gap counts.
                if (previous != null) {
                    var prev_line = tree.GetLineSpan(previous.Span).EndLinePosition.Line;
                    var this_line = tree.GetLineSpan(u.Span).StartLinePosition.Line;
                    var source_lines = code.Replace("\r\n", "\n").Split('\n');
                    bool has_blank = false;
                    for (var li = prev_line + 1; li < this_line; li++)
                        if (li < source_lines.Length && source_lines[li].Trim().Length == 0)
                            has_blank = true;
                    if (has_blank)
                        found.Add($"{label}:{this_line + 1}: using '{name}' has a blank line before it inside the using block");
                }
                previous = u;
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        // A single check that computes the whole correct order in one pass —
        // group, then each root in its first-appearance order within that
        // group, then plain before static within each root — and reports the
        // full expected block whenever the actual order differs from it.
        // The three narrower checks above catch specific mistakes with a
        // precise reason; this one exists so a fix is a single paste, not a
        // line-by-line hunt, and so it catches any combination those three
        // might miss between them.
        internal static List<string> find_using_sort_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();

            var own_ns = unit.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
            var own_root = own_ns?.Name.ToString().Split('.')[0];

            int group_of(string name)
            {
                var root = name.Split('.')[0];
                if (root == "System") return 0;
                if (own_root != null && root == own_root) return 2;
                return 1;
            }

            var all = unit.DescendantNodes().OfType<UsingDirectiveSyntax>().ToList();
            if (all.Count == 0) return found;

            // Aliases are ours to place, not sorted by a root — each one
            // stays fixed to whatever directive immediately followed it
            // in the original file, and rides along with that directive
            // when the rest of the block gets reordered.
            var non_alias = all.Where(u => u.Alias == null).ToList();
            if (non_alias.Count < 2) return found;

            var root_order = new List<string>();
            var root_group = new Dictionary<string, int>();
            foreach (var u in non_alias) {
                var name = u.Name?.ToString() ?? "";
                var root = name.Split('.')[0];
                if (!root_group.ContainsKey(root)) {
                    root_group[root] = group_of(name);
                    root_order.Add(root);
                }
            }
            var sorted_roots = root_order
                .Select((root, idx) => (root, idx))
                .OrderBy(t => root_group[t.root])
                .ThenBy(t => t.idx)
                .Select(t => t.root)
                .ToList();

            var expected = new List<UsingDirectiveSyntax>();
            foreach (var root in sorted_roots) {
                var of_root = non_alias.Where(u => (u.Name?.ToString() ?? "").Split('.')[0] == root).ToList();
                expected.AddRange(of_root.Where(u => !u.StaticKeyword.IsKind(SyntaxKind.StaticKeyword)));
                expected.AddRange(of_root.Where(u => u.StaticKeyword.IsKind(SyntaxKind.StaticKeyword)));
            }

            bool same = non_alias.Count == expected.Count;
            if (same)
                for (var i = 0; i < non_alias.Count; i++)
                    if (!ReferenceEquals(non_alias[i], expected[i])) { same = false; break; }
            if (same) return found;

            // Replay the original list, substituting each non-alias slot
            // with its correctly-sorted counterpart so every alias keeps
            // trailing the same directive it followed before.
            var expected_queue = new Queue<UsingDirectiveSyntax>(expected);
            var final_order = all.Select(u => u.Alias != null ? u : expected_queue.Dequeue()).ToList();

            var block = string.Join("\n", final_order.Select(u => u.ToString().Trim()));
            var first_line = tree.GetLineSpan(all[0].Span).StartLinePosition.Line + 1;
            found.Add($"{label}:{first_line}: using block is out of order, expected:\n{block}");
            return found;
        }

        // The line right after the namespace declaration — whether the
        // block-scoped "namespace X {" or the file-scoped "namespace X;" form —
        // is never blank. Whatever comes first, usually a section-header
        // comment, sits directly against the namespace line. On the other side,
        // if a using directive comes right before the namespace declaration,
        // exactly a blank line separates the two — the using block and the
        // namespace are visually distinct, unlike the namespace and its own
        // first line. The same "no blank line right after the opening brace"
        // rule holds for every type declaration too — class, interface, struct,
        // record, enum — at any nesting depth, inner classes included.
        internal static List<string> find_namespace_gap_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();
            var source_lines = code.Replace("\r\n", "\n").Split('\n');

            void check_no_blank_after(int brace_line, string what)
            {
                var next_line = brace_line + 1;
                if (next_line < source_lines.Length && source_lines[next_line].Trim().Length == 0) {
                    var at = next_line + 1;
                    found.Add($"{label}:{at}: blank line right after the {what} declaration");
                }
            }

            foreach (var ns in unit.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>()) {
                var start_line = tree.GetLineSpan(ns.Span).StartLinePosition.Line;
                var prev_line = start_line - 1;
                if (prev_line >= 0 && source_lines[prev_line].Trim().StartsWith("using ")) {
                    found.Add($"{label}:{start_line + 1}: namespace needs a blank line above it, after the using block");
                }

                // For a block-scoped namespace, the declaration line is the one
                // with the opening brace; the next line is whatever sits inside.
                var decl_line = tree.GetLineSpan(ns.Name.Span).EndLinePosition.Line;
                check_no_blank_after(decl_line, "namespace");
            }

            foreach (var type in unit.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()) {
                var brace_line = tree.GetLineSpan(type.Identifier.Span).EndLinePosition.Line;
                // The identifier's own line may not be the brace line if a base
                // list or type parameters follow (class Foo : Bar { on one more
                // line) — walk forward to the line that actually opens the body.
                for (var li = brace_line; li < source_lines.Length; li++) {
                    if (source_lines[li].Contains("{")) { brace_line = li; break; }
                }
                // A one-line declaration (enum Foo { A, B } complete on a
                // single line) has no real "inside" to check — the closing
                // brace sits on the same line as the opening one.
                if (source_lines[brace_line].Contains("}")) continue;
                check_no_blank_after(brace_line, "type");
            }
            return found;
        }

        // A namespace is always the block-scoped form — `namespace X { ... }`
        // — never the C# 10 file-scoped form `namespace X;`. Block-scoped is
        // the only form Unity's own C# compiler accepts (Unity defaults to
        // C# 9, and file-scoped needs C# 10), so this repository's own dotnet
        // test projects and any pure-.NET repo in the family use the same
        // block-scoped form too, rather than splitting the convention by
        // which compiler happens to read a given file.
        internal static List<string> find_namespace_form_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var unit = tree.GetCompilationUnitRoot();
            foreach (var ns in unit.DescendantNodes().OfType<FileScopedNamespaceDeclarationSyntax>()) {
                var at = tree.GetLineSpan(ns.Span).StartLinePosition.Line + 1;
                found.Add($"{label}:{at}: namespace '{ns.Name}' uses the file-scoped form, use the block-scoped 'namespace X {{ ... }}' form instead");
            }
            return found;
        }

        // Every source file opens with the notice of the GNU General Public License,
        // a blank line, `#nullable enable`, and another blank line — before
        // anything else, including using directives. This is the one rule that is
        // not that of the family: this repository is under version 2 of that license.
        internal static readonly string[] LICENSE_NOTICE = {
            "/*",
            " * This program is free software: you can redistribute it and/or modify",
            " * it under the terms of the GNU General Public License as published by",
            " * the Free Software Foundation, either version 2 of the License, or",
            " * (at your option) any later version.",
            " * ",
            " * This program is distributed in the hope that it will be useful,",
            " * but WITHOUT ANY WARRANTY; without even the implied warranty of",
            " * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the",
            " * GNU General Public License for more details.",
            " * ",
            " * You should have received a copy of the GNU General Public License",
            " * along with this program.  If not, see <https://www.gnu.org/licenses/>.",
            " */",
        };

        internal static List<string> find_header_violations(string code, string label)
        {
            var found = new List<string>();
            var lines = code.Replace("\r\n", "\n").Split('\n');
            string at(int i) => i < lines.Length ? lines[i] : "";

            var end = LICENSE_NOTICE.Length;
            for (var i = 0; i < end; i++)
                if (at(i) != LICENSE_NOTICE[i])
                    found.Add($"{label}:{i + 1}: header line {i + 1} must be that of the license notice");
            if (at(end) != "")
                found.Add($"{label}:{end + 1}: header line {end + 1} must be blank");
            if (at(end + 1) != "#nullable enable")
                found.Add($"{label}:{end + 2}: header line {end + 2} must be '#nullable enable'");
            if (at(end + 2) != "")
                found.Add($"{label}:{end + 3}: header line {end + 3} must be blank");

            // The header's own line is the only place `#nullable enable`
            // belongs — a second one further down (often left behind by a
            // copy-pasted class body) is dead weight, not a second directive.
            int extra_count = 0;
            for (var i = end + 2; i < lines.Length; i++)
                if (lines[i].Trim() == "#nullable enable") extra_count++;
            if (extra_count > 0)
                found.Add($"{label}: has {extra_count} extra '#nullable enable' line(s) beyond the header, remove them");

            return found;
        }

        // A section-header divider's right edge always lands on column 103, and
        // its label — when it is close to the fixed `[access] [static] Kind
        // [hint]` vocabulary — must spell that vocabulary exactly. A label that
        // does not match any Kind pattern at all is free-form and left alone:
        // the match is strict, never a loose keyword search, so descriptive
        // text like "Persona own-field merge" is never forced into a shape it
        // was never trying to be.
        static readonly (string kind, string modifiers, string hint)[] SECTION_KINDS = {
            ("Fields", "public|private|protected|internal", ""),
            ("Constructor", "", ""),
            ("Destructor", "", ""),
            ("Delegate", "public|private|protected|internal", ""),
            ("Properties", "public|private|protected|internal", "noun, adjective"),
            ("Methods", "public|private|protected|internal", "verb"),
            ("Classes", "inner|public|private|protected|internal", ""),
            ("Events", "public|private|protected|internal", "verb, verb phrase"),
            ("Const", "", "nouns"),
            ("Enums", "public|private|protected|internal", "noun"),
            ("Interfaces", "public|private|protected|internal", ""),
            ("Indexers", "public|private|protected|internal", "noun, adjective"),
        };

        internal static readonly (string kind, string modifiers, string hint)[] SECTION_KINDS_FOR_TEST = SECTION_KINDS;

        // Whether a label is even trying to be one of the fixed Kind words —
        // loosely, so a wording variant like "Private constants" is still
        // recognized as an attempt at "Const [nouns]" and made to match it, rather
        // than silently treated as free-form. Matching is deliberately looser
        // than the canonical form it is checked against: any access word (even
        // one a given Kind's canonical form never shows, like "Private" on
        // Const) is accepted as a word that may come first here, and "Const" accepts
        // its plural too. What is actually shown in the canonical form is a
        // separate, stricter decision made in canonical_label_for.
        internal static bool is_kind_attempt(string label_text)
        {
            const string any_access = "public|private|protected|internal";
            return SECTION_KINDS.Any(sk => {
                var kind_word = sk.kind == "Const" ? "Const|Constants" : sk.kind;
                // Classes is the one kind whose label can stack two modifier
                // words (an access word, then "inner", for a nested type) —
                // every other kind takes at most one modifier word.
                var mod_group = sk.kind == "Classes"
                    ? $@"(?:({any_access})\s+)?(?:(inner)\s+)?"
                    : $@"(?:({any_access})\s+)?";
                var static_group = sk.kind == "Classes" ? "" : @"(?:(static)\s+)?";
                // A bracket suffix is always tolerated for matching purposes,
                // even on a Kind whose canonical form never has one (Fields,
                // Constructor, ...) — a wrong or extra hint is still a wording
                // attempt at that Kind, and gets stripped when made to match it.
                var hint_group = @"(?:\s*\[([a-z ,]+)\])?";
                return Regex.IsMatch(label_text, $@"^(?i:{mod_group}{static_group}(?:{kind_word}){hint_group})$");
            });
        }

        // No more than one blank line in a row, anywhere in the file. Two blank
        // lines read the same as one to a human, so the second is just noise —
        // and it is cheap to check without any syntax awareness at all.
        // A field or property either has no doc comment or is documented
        // (a /// summary sits right above it). Two members with no doc comment, in a row,
        // pack together with no blank line — there is nothing to set apart.
        // Everywhere else — a section-header divider next to a member, or a
        // documented member next to anything — a blank line separates the
        // two, since a divider label and a doc comment both mark a
        // deliberate visual break.
        internal static List<string> find_member_spacing_violations(string code, string label)
        {
            var found = new List<string>();
            var tree = CSharpSyntaxTree.ParseText(code);
            var root = tree.GetCompilationUnitRoot();
            var lines = code.Replace("\r\n", "\n").Split('\n');

            bool is_divider(string line) {
                var t = line.Trim();
                return t.Length >= 10 && t.All(c => c == '/');
            }

            bool has_doc_comment(MemberDeclarationSyntax member) =>
                member.GetLeadingTrivia().Any(t =>
                    t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia));

            // Is this member the very first thing inside its enclosing type or
            // namespace (i.e. the line right above it is that container's own
            // opening brace)? A documented member sitting right there must NOT
            // be asked for a blank line above — the namespace/type-gap rule
            // already keeps out a blank line right after an opening brace, and
            // these two rules must never contradict each other.
            int? container_open_brace_line(MemberDeclarationSyntax m) => m.Parent switch {
                BaseTypeDeclarationSyntax t when t is TypeDeclarationSyntax td => tree.GetLineSpan(td.OpenBraceToken.Span).StartLinePosition.Line,
                NamespaceDeclarationSyntax ns => tree.GetLineSpan(ns.OpenBraceToken.Span).StartLinePosition.Line,
                _ => null
            };

            bool blank_at(int i) => i >= 0 && i < lines.Length && lines[i].Trim().Length == 0;

            var targets = root.DescendantNodes()
                .Where(n => n is FieldDeclarationSyntax || n is PropertyDeclarationSyntax)
                .Cast<MemberDeclarationSyntax>()
                .OrderBy(m => m.Span.Start)
                .ToList();

            MemberDeclarationSyntax? previous = null;
            bool previous_documented = false;
            foreach (var member in targets) {
                bool documented = has_doc_comment(member);
                // The line right above this member's own text (its doc comment
                // if any, else its declaration) — attributes count as part of
                // the member's own first line, not something to look above.
                var first_line = tree.GetLineSpan(
                    (documented ? member.GetLeadingTrivia()
                        .First(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)).Span
                     : member.Span)).StartLinePosition.Line;
                var above = first_line - 1;
                bool right_after_own_open = container_open_brace_line(member) == above;

                if (above >= 0 && !blank_at(above) && !is_divider(lines[above]) && !right_after_own_open) {
                    // The line right above is real code, not a blank and not a
                    // divider — it must be another member. A blank is only
                    // optional when NEITHER side is documented.
                    if (documented)
                        found.Add($"{label}:{first_line + 1}: documented member needs a blank line above it");
                    // else: two members with no doc comment, right beside each other, is fine as-is (packed).
                } else if (above >= 0 && blank_at(above) && !documented) {
                    // A blank line sits right above a member with no doc comment. A blank
                    // right after a section header is legitimate (the header
                    // rule requires it) — only a blank between this member
                    // and ANOTHER member with no doc comment right above it is unearned,
                    // since two members with no doc comment must pack together.
                    var before_blank = above - 1;
                    bool prev_is_bare_member = previous != null && !previous_documented
                        && tree.GetLineSpan(previous.Span).EndLinePosition.Line == before_blank;
                    if (prev_is_bare_member)
                        found.Add($"{label}:{above + 1}: blank line between two members with no doc comment, they should pack together");
                }

                var last_line = tree.GetLineSpan(member.Span).EndLinePosition.Line;
                var below = last_line + 1;
                // A closing brace right below means this member is the last
                // one in its type — there is no "next member" to separate
                // from, so no blank line is needed there either.
                var below_trim = below < lines.Length ? lines[below].Trim() : "";
                if (below < lines.Length && !blank_at(below) && !is_divider(lines[below]) && below_trim.Length > 0 && below_trim[0] != '}') {
                    if (documented)
                        found.Add($"{label}:{last_line + 2}: documented member needs a blank line below it");
                } else if (below < lines.Length && blank_at(below) && !documented) {
                    // A blank line sits right below a member with no doc comment, right
                    // before the type's own closing brace — that separator
                    // is never needed there, the same way it is not needed
                    // right after the opening brace.
                    var after_blank = below + 1;
                    var after_trim = after_blank < lines.Length ? lines[after_blank].Trim() : "";
                    if (after_trim.Length > 0 && after_trim[0] == '}')
                        found.Add($"{label}:{below + 1}: blank line right before the closing brace is not needed");
                }
                previous = member;
                previous_documented = documented;
            }
            return found;
        }

        internal static List<string> find_blank_line_violations(string code, string label)
        {
            var found = new List<string>();
            var lines = code.Replace("\r\n", "\n").Split('\n');
            int run = 0;
            for (int i = 0; i < lines.Length; i++) {
                if (lines[i].Trim() == "") {
                    run++;
                    if (run == 2)
                        found.Add($"{label}:{i + 1}: two or more blank lines in a row, keep only one");
                } else {
                    run = 0;
                }
            }
            return found;
        }

        internal static List<string> find_section_header_violations(string code, string label)
        {
            var found = new List<string>();
            var lines = code.Replace("\r\n", "\n").Split('\n');
            var tree = CSharpSyntaxTree.ParseText(code);
            var root = tree.GetCompilationUnitRoot();

            // Map each source line to the member whose declaration starts there
            // (if any), so a divider's line number can be matched to the real
            // member that follows it. EnumMemberDeclarationSyntax (an enum's
            // individual values, e.g. Low/High) is excluded: it is also a
            // MemberDeclarationSyntax and can share a line with its enclosing
            // enum, which would otherwise overwrite the real entry. The owning
            // parent is kept as-is (not cast to a specific type) so that both
            // "nested inside a class" and "sitting directly in a namespace"
            // are correctly told apart from their sibling containers.
            var member_at_line = new Dictionary<int, MemberDeclarationSyntax>();
            var owner_at_line = new Dictionary<int, SyntaxNode?>();
            foreach (var m in root.DescendantNodes().OfType<MemberDeclarationSyntax>()) {
                if (m is EnumMemberDeclarationSyntax) continue;
                var ln = tree.GetLineSpan(m.Span).StartLinePosition.Line;
                member_at_line[ln] = m;
                owner_at_line[ln] = m.Parent;
            }

            // one_kind_of: what this member counts as for the label vocabulary,
            // or null if it has no place in the fixed vocabulary at all (a
            // destructor, an indexer outside the fixed set, ...) — those are
            // left alone. is_nested tells a class/enum/interface/etc. declared
            // directly in a namespace (where only public/internal are valid,
            // and there is no "inner" concept) apart from one nested inside
            // another type (where the left-out default is private, like any
            // other member, and "inner" names the nesting).
            (string kind, string access, bool is_static, bool is_nested)? one_kind_of(MemberDeclarationSyntax member)
            {
                var modifiers = modifiers_of(member);
                var is_type_decl = member is BaseTypeDeclarationSyntax;
                var is_nested = member.Parent is TypeDeclarationSyntax;
                var access = has(modifiers, "public") ? "public"
                    : has(modifiers, "protected") ? "protected"
                    : has(modifiers, "internal") ? "internal"
                    : is_type_decl && !is_nested ? "internal" // the true C# default for a top-level type
                    : "private";
                var is_static = has(modifiers, "static");
                return member switch {
                    FieldDeclarationSyntax f when has(f.Modifiers, "const") => ("Const", access, false, is_nested),
                    FieldDeclarationSyntax => ("Fields", access, is_static, is_nested),
                    ConstructorDeclarationSyntax => ("Constructor", access, is_static, is_nested),
                    DestructorDeclarationSyntax => ("Destructor", access, false, is_nested),
                    DelegateDeclarationSyntax => ("Delegate", access, is_static, is_nested),
                    PropertyDeclarationSyntax => ("Properties", access, is_static, is_nested),
                    MethodDeclarationSyntax => ("Methods", access, is_static, is_nested),
                    EventDeclarationSyntax or EventFieldDeclarationSyntax => ("Events", access, is_static, is_nested),
                    ClassDeclarationSyntax or StructDeclarationSyntax or RecordDeclarationSyntax => ("Classes", access, is_static, is_nested),
                    EnumDeclarationSyntax => ("Enums", access, is_static, is_nested),
                    InterfaceDeclarationSyntax => ("Interfaces", access, is_static, is_nested),
                    IndexerDeclarationSyntax => ("Indexers", access, is_static, is_nested),
                    _ => null
                };
            }

            string? canonical_label_for((string kind, string access, bool is_static, bool is_nested) k)
            {
                var entry = SECTION_KINDS.FirstOrDefault(s => s.kind == k.kind);
                if (entry.kind == null) return null;
                var parts = new List<string>();
                // Methods and Events always spell out the access level, even
                // private — a class most times mixes public and private methods,
                // so the label must say which. Fields/Properties/Classes omit
                // it for the default access (private when nested inside another
                // type; internal when sitting directly in a namespace, since
                // that is the true C# default there — private is not valid on
                // a namespace-level type), matching the left-out `private`
                // keyword rule. "inner" only makes sense for a type nested
                // inside another type, never for one declared in a namespace.
                var default_access = k.is_nested ? "private" : "internal";
                var always_shows_access = k.kind == "Methods" || k.kind == "Events";
                var omit_access = !always_shows_access && k.access == default_access && !k.is_static;
                if (entry.modifiers != "" && !omit_access)
                    parts.Add(k.access);
                if (k.kind != "Classes" && k.is_static) parts.Add("static");
                if (k.kind == "Classes" && k.is_nested) parts.Add("inner");
                parts.Add(k.kind);
                return string.Join(" ", parts) + (entry.hint == "" ? "" : $" [{entry.hint}]");
            }

            for (int i = 0; i < lines.Length; i++) {
                var trimmed = lines[i].Trim();
                if (trimmed.Length < 10 || trimmed.Any(c => c != '/')) continue;

                // A blank line must sit above the divider, unless the divider
                // is the very first thing after a type/namespace's opening
                // brace — right under `public class Foo {`, no blank is
                // wanted or needed.
                if (i > 0) {
                    var prev_line = lines[i - 1].TrimEnd();
                    var prev_trim = prev_line.Trim();
                    if (prev_trim != "" && !prev_trim.EndsWith("{"))
                        found.Add($"{label}:{i + 1}: section divider needs a blank line above it");
                }

                var indent = lines[i].Length - lines[i].TrimStart(' ').Length;
                var slash_count = trimmed.Length;
                if (indent + slash_count != 103)
                    found.Add($"{label}:{i + 1}: section divider must land on column 103 (indent {indent} + slashes {slash_count} = {indent + slash_count})");

                if (i + 1 >= lines.Length || !lines[i + 1].TrimStart().StartsWith("//")) {
                    found.Add($"{label}:{i + 2}: section divider must be followed by a `//` label");
                    continue;
                }
                var section_label = lines[i + 1].Trim().Substring(2).Trim();

                // Is the label even trying to be one of the fixed Kind words?
                // If not, it is free-form — protected, never checked against
                // the real members below, per the strict-match design.
                if (!is_kind_attempt(section_label)) continue;

                // Find the block of members this label actually covers: from the
                // first member after the label to the member right before the
                // next divider (or the end of the enclosing container —
                // whether that is a type or the namespace itself).
                var members_here = new List<MemberDeclarationSyntax>();
                SyntaxNode? section_owner = null;
                for (int line = i + 2; line < lines.Length; line++) {
                    var t = lines[line].Trim();
                    if (t.Length >= 10 && t.All(c => c == '/')) break; // next divider
                    if (member_at_line.TryGetValue(line, out var m)) {
                        var owner = owner_at_line[line];
                        if (section_owner == null) section_owner = owner;
                        else if (owner != section_owner) break; // crossed into a sibling/enclosing container
                        members_here.Add(m);
                    }
                }
                if (members_here.Count == 0) continue;

                var kinds = members_here.Select(one_kind_of).ToList();
                if (kinds.Any(k => k == null)) continue; // a kind outside the fixed vocabulary sits here — leave it alone
                var distinct = kinds.Select(k => k!.Value).Distinct().ToList();
                if (distinct.Count > 1) {
                    found.Add($"{label}:{i + 2}: section mixes more than one member kind under one label");
                    continue;
                }
                var expected = canonical_label_for(distinct[0]);
                if (expected != null && section_label != expected)
                    found.Add($"{label}:{i + 2}: section label '{section_label}' must be '{expected}'");
            }

            // A free-form label next to an individual member (e.g. "Step 2:
            // EffectiveNeeds") does not exempt that member's kind/access/static
            // run from also having its own Kind-labeled divider somewhere above
            // it — the two serve different purposes and neither substitutes
            // for the other. Walk every run of same-kind members, one after another,
            // and make sure a genuine Kind label covers it, even if a
            // free-form divider sits physically closer to the member.
            bool is_kind_label(string text) => is_kind_attempt(text);

            IEnumerable<SyntaxList<MemberDeclarationSyntax>> containers =
                root.DescendantNodes().OfType<TypeDeclarationSyntax>().Select(t => t.Members)
                .Concat(root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().Select(n => n.Members));

            foreach (var members in containers) {
                (string, string, bool, bool)? prev_kind = null;
                foreach (var member in members) {
                    var k = one_kind_of(member);
                    if (k == null) { prev_kind = null; continue; }
                    if (k.Equals(prev_kind)) continue;
                    prev_kind = k;

                    var member_line = tree.GetLineSpan(member.Span).StartLinePosition.Line;
                    bool has_kind_divider = false;
                    for (int back = member_line - 1; back >= 0; back--) {
                        var t = lines[back].Trim();
                        if (t.Length >= 10 && t.All(c => c == '/')) {
                            if (back + 1 < lines.Length) {
                                var lbl = lines[back + 1].Trim();
                                if (lbl.StartsWith("//") && is_kind_label(lbl.Substring(2).Trim())) {
                                    has_kind_divider = true;
                                    break;
                                }
                            }
                            continue; // this divider was not a Kind match — keep looking further back
                        }
                        if (t.Length > 0 && !t.StartsWith("//") && !t.StartsWith("///")) break; // real code — stop
                    }
                    if (!has_kind_divider) {
                        var expected = canonical_label_for(k.Value);
                        if (expected != null)
                            found.Add($"{label}:{member_line + 1}: members here need a section header ('{expected}')");
                    }
                }
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        static (int kind, int sub, int acc, int stat) key_of(MemberDeclarationSyntax member)
        {
            int kind = kind_rank(member);
            bool is_field = member is FieldDeclarationSyntax;
            int sub = is_field ? field_sub((FieldDeclarationSyntax)member) : 0;
            var modifiers = modifiers_of(member);
            // A field is read as internal state — the plain, private, instance
            // shape is the normal case and comes first; protected is the
            // deliberate exception, called out afterward. static against instance
            // for a field is handled by field_sub above. A method is read as
            // the API surface, so it runs the other way: public and static
            // (the type's own tools) lead, private comes last.
            int stat = has(modifiers, "static") ? 0 : 1;
            int acc = is_field
                ? 5 - accessibility_rank(modifiers)
                : accessibility_rank(modifiers);
            return (kind, sub, acc, stat);
        }

        static int kind_rank(MemberDeclarationSyntax member) => member switch {
            FieldDeclarationSyntax => 0,
            ConstructorDeclarationSyntax => 1,
            DestructorDeclarationSyntax => 2,
            DelegateDeclarationSyntax => 3,
            EventDeclarationSyntax => 4,
            EventFieldDeclarationSyntax => 4,
            EnumDeclarationSyntax => 5,
            InterfaceDeclarationSyntax => 6,
            PropertyDeclarationSyntax => 7,
            IndexerDeclarationSyntax => 8,
            MethodDeclarationSyntax => 9,
            OperatorDeclarationSyntax => 9,
            ConversionOperatorDeclarationSyntax => 9,
            StructDeclarationSyntax => 10,
            ClassDeclarationSyntax => 11,
            RecordDeclarationSyntax => 11,
            _ => 9
        };

        static int field_sub(FieldDeclarationSyntax field)
        {
            // const stays first regardless — it is neither the "normal
            // instance state" case nor the "type-level tool" case, just a
            // literal. Between the other two, a field is read as instance
            // state first, static second — the opposite of the method
            // reading order, matched by key_of's stat inversion below.
            if (has(field.Modifiers, "const")) return 0;
            if (has(field.Modifiers, "static")) return 2;
            return 1;
        }

        static int accessibility_rank(SyntaxTokenList modifiers)
        {
            bool is_public = has(modifiers, "public");
            bool is_internal = has(modifiers, "internal");
            bool is_protected = has(modifiers, "protected");
            bool is_private = has(modifiers, "private");
            if (is_public) return 0;
            if (is_protected && is_internal) return 1;
            if (is_internal) return 2;
            if (is_protected && is_private) return 3;
            if (is_protected) return 4;
            return 5;
        }

        static SyntaxTokenList modifiers_of(MemberDeclarationSyntax member) => member switch {
            BaseFieldDeclarationSyntax f => f.Modifiers,
            BaseMethodDeclarationSyntax m => m.Modifiers,
            BasePropertyDeclarationSyntax p => p.Modifiers,
            BaseTypeDeclarationSyntax t => t.Modifiers,
            DelegateDeclarationSyntax d => d.Modifiers,
            _ => default
        };

        static string name_of(MemberDeclarationSyntax member) => member switch {
            MethodDeclarationSyntax m => m.Identifier.Text + "()",
            PropertyDeclarationSyntax p => p.Identifier.Text,
            FieldDeclarationSyntax f => string.Join(",", f.Declaration.Variables.Select(v => v.Identifier.Text)),
            ConstructorDeclarationSyntax => "<ctor>",
            _ => member.Kind().ToString()
        };

        // ---- shared ----------------------------------------------------------

        static bool has(SyntaxTokenList modifiers, string text) => modifiers.Any(m => m.Text == text);

        static bool exposed(SyntaxTokenList modifiers) =>
            has(modifiers, "public") || has(modifiers, "internal") || has(modifiers, "protected");

        // True when the node sits inside a type marked [Serializable] or
        // [UnityEngine.Scripting.Preserve]. Both mark a type as a JSON-mapping
        // DTO: [Serializable] is Unity's own marker; [Preserve] guards a type
        // that relies on reflection-based JSON libraries (e.g. Newtonsoft.Json)
        // against being stripped by IL2CPP/AOT, which serves the same role
        // when a project doesn't use [Serializable] for that purpose. Either
        // way, the type's public property names are external JSON keys and
        // are allowed to stay snake_case.
        static bool in_serializable_type(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent) {
                if (current is TypeDeclarationSyntax type) {
                    foreach (var list in type.AttributeLists)
                        foreach (var attr in list.Attributes) {
                            var name = attr.Name.ToString();
                            if (name == "Serializable" || name == "System.Serializable"
                                || name == "Preserve" || name == "UnityEngine.Scripting.Preserve")
                                return true;
                        }
                }
            }
            return false;
        }

        // True when the node sits inside a type marked [StructLayout]. Such a type
        // is a mirror of an outside (Win32 / native) data structure, so its field
        // names carry that structure's shape and are allowed to stay snake_case,
        // the same way a JSON DTO's keys are.
        static bool in_interop_struct(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent) {
                if (current is TypeDeclarationSyntax type) {
                    foreach (var list in type.AttributeLists)
                        foreach (var attr in list.Attributes) {
                            var name = attr.Name.ToString();
                            if (name == "StructLayout" || name == "System.Runtime.InteropServices.StructLayout")
                                return true;
                        }
                }
            }
            return false;
        }

        static bool in_overriding_member(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent) {
                if (current is MethodDeclarationSyntax m)
                    return has(m.Modifiers, "override") || m.ExplicitInterfaceSpecifier != null;
                if (current is BasePropertyDeclarationSyntax p)
                    return has(p.Modifiers, "override");
            }
            return false;
        }

        static bool in_extern_member(SyntaxNode node)
        {
            for (var current = node.Parent; current != null; current = current.Parent) {
                if (current is MethodDeclarationSyntax m)
                    return has(m.Modifiers, "extern");
            }
            return false;
        }

        // Matches only as a camelCase hump, so 'Io' hits ReadIoPort but not Region.
        static bool is_hump(string identifier, string token)
        {
            for (int i = 0; i + token.Length <= identifier.Length; i++) {
                if (string.CompareOrdinal(identifier, i, token, 0, token.Length) != 0) continue;
                bool left_ok = i == 0 || char.IsLower(identifier[i - 1]) || char.IsDigit(identifier[i - 1]) || identifier[i - 1] == '_';
                int after = i + token.Length;
                bool right_ok = after == identifier.Length || char.IsUpper(identifier[after]) || char.IsDigit(identifier[after]) || identifier[after] == '_';
                if (left_ok && right_ok) return true;
            }
            return false;
        }

        static int line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

        static int line_of_token(SyntaxToken token) => token.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
    }
}
