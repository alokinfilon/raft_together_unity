using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.App;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Every text the code asks for by a fixed key is in the table, and no key is made twice.</summary>
    public sealed class TextKeyTests
    {
        const string Table = "Assets/_Project/Data/Text/text.csv";
        const string Scripts = "Assets/_Project/Scripts";
        static readonly Regex Asked = new Regex(@"\.Text\(""([a-z0-9_.]+)""|\bKey\s*=\s*""([a-z0-9_.]+)""");

        [Test]
        public void EveryFixedKeyTheCodeAsksForIsInTheTable()
        {
            var texts = new TextTable(File.ReadAllText(Table), new RecordingLog());
            var missing = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .SelectMany(path => Asked.Matches(File.ReadAllText(path)).Cast<Match>()
                    .Select(match => (path, key: match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)))
                .Where(found => texts.Text(found.key) == found.key)
                .Select(found => found.path + ": " + found.key).Distinct().ToList();
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void NoKeyIsInTheTableTwiceAndEveryKeyIsWellFormed()
        {
            var keys = File.ReadAllLines(Table).Skip(1).Where(line => line.Trim().Length > 0)
                .Select(line => line.Split(',')[0]).ToList();
            Assert.That(keys.Where(key => !Regex.IsMatch(key, @"^[a-z0-9_]+(\.[a-z0-9_]+)+$")), Is.Empty, "malformed");
            Assert.That(keys.GroupBy(key => key).Where(group => group.Count() > 1).Select(group => group.Key), Is.Empty, "twice");
        }

        // ---- phase 33: hard-coded text and the pseudo pass ----

        static readonly Regex Literal = new Regex(@"(\.text\s*=\s*""[^""]*[A-Za-z]{2}[^""]*""|SetText\(""[^""]*[A-Za-z]{2})");

        [Test]
        public void NoPlayerFacingTextIsWrittenInTheCodeOfTheScreens()
        {
            var found = Directory.GetFiles(Scripts + "/UI", "*.cs", SearchOption.AllDirectories)
                .SelectMany(path => Literal.Matches(File.ReadAllText(path)).Cast<Match>().Select(match => path + ": " + match.Value)).ToList();
            Assert.That(found, Is.Empty);
        }

        [Test]
        public void TheReportOfKeysNobodyAsksForIsWrittenAndTheTableHasNoEmptyText()
        {
            var lines = File.ReadAllLines(Table).Skip(1).Where(line => line.Trim().Length > 0).ToList();
            var texts = new TextTable(File.ReadAllText(Table), new RecordingLog());
            var code = string.Concat(Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText))
                + string.Concat(Directory.GetFiles("Assets/_Project/Data", "*.asset", SearchOption.AllDirectories).Select(File.ReadAllText));
            var unused = lines.Select(line => line.Split(',')[0]).Where(key => !code.Contains(key) && !code.Contains(key.Substring(0, key.LastIndexOf('.')) + ".")).ToList();
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/unused-text-keys.txt", unused);
            Assert.That(lines.Where(line => line.Split(',').Length < 2 || line.Split(',')[1].Trim().Length == 0), Is.Empty, "a key with no text");
        }

        [Test]
        public void ThePseudoLanguageIsLongerAccentedBracketedAndKeepsFormatSlots()
        {
            var text = PseudoLocale.Convert("Best time {0} seconds");
            Assert.That(text, Does.StartWith("[").And.EndsWith("]"));
            Assert.That(text, Does.Contain("{0}"));
            Assert.That(text.Length, Is.GreaterThan("Best time {0} seconds".Length * 1.3));
            Assert.That(text, Does.Not.Contain("Best"), "the vowels are accented");
            var table = new TextTable("keys,en\nplay.title,Play now\n", new RecordingLog()) { Decorate = PseudoLocale.Convert };
            Assert.That(table.Text("play.title"), Is.EqualTo(PseudoLocale.Convert("Play now")));
        }
    }
}
