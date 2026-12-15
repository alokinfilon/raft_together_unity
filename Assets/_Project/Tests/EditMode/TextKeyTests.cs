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
    }
}
