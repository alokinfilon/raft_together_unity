using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 33: every unit id U-01..U-18 and game id G-01..G-16 is listed in docs/test-ids.md and each
    /// test it names exists. Removing or renaming a listed test fails this one.</summary>
    public sealed class TestIdCoverageTests
    {
        const string Page = "docs/test-ids.md";
        static readonly string[] Sources = { "Assets/_Project/Tests/EditMode", "Assets/_Project/Tests/PlayMode" };

        static Dictionary<string, string> Rows() =>
            File.ReadAllLines(Page).Select(line => Regex.Match(line, @"^\| ([UG]-\d\d) \|.*"))
                .Where(match => match.Success).ToDictionary(match => match.Groups[1].Value, match => match.Value);

        static List<(string name, string text)> TestFiles() =>
            Sources.SelectMany(folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                .Select(path => (Path.GetFileNameWithoutExtension(path), File.ReadAllText(path))).ToList();

        [Test]
        public void EveryIdIsListed()
        {
            var rows = Rows();
            var wanted = Enumerable.Range(1, 18).Select(number => "U-" + number.ToString("00"))
                .Concat(Enumerable.Range(1, 16).Select(number => "G-" + number.ToString("00")));
            Assert.That(wanted.Where(id => !rows.ContainsKey(id)), Is.Empty, "ids missing from " + Page);
        }

        [Test]
        public void EveryTestNamedInTheListExists()
        {
            var files = TestFiles();
            var missing = new List<string>();
            foreach (var row in Rows())
                foreach (Match token in Regex.Matches(row.Value, "`([^`]+)`"))
                {
                    var name = token.Groups[1].Value.Replace("()", "");
                    if (name.Contains("...") || name.Contains(" ")) continue;
                    var parts = name.Split('.');
                    if (parts.Length == 2)
                    {
                        var file = files.FirstOrDefault(one => one.name == parts[0]);
                        if (file.text == null || !Regex.IsMatch(file.text, @"\b" + Regex.Escape(parts[1]) + @"\b")) missing.Add(row.Key + ": " + name);
                    }
                    else if (!files.Any(one => one.name == name || Regex.IsMatch(one.text, @"\b" + Regex.Escape(name) + @"\s*\(")))
                        missing.Add(row.Key + ": " + name);
                }
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void TheCheckFailsWhenAListedTestIsGone()
        {
            var files = TestFiles();
            Assert.That(files.Any(one => one.name == "RunRulesTests" && Regex.IsMatch(one.text, @"\bEveryLegalMoveSucceedsAndIsPublished\b")), Is.True);
            Assert.That(files.Any(one => one.name == "RunRulesTests" && Regex.IsMatch(one.text, @"\bANameThatWasRemoved\b")), Is.False);
        }
    }
}
