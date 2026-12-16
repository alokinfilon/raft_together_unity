using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game.Editor.Validators
{
    /// <summary>Phase 31: the backup rules are present, say what decision 0008 says, and agree with each
    /// other. The save and the settings travel; the consent answer, temporary files and the quarantine
    /// folder do not; cleartext traffic is off.</summary>
    public static class AndroidConfigValidator
    {
        public const string Library = "Assets/Plugins/Android/RaftBackup.androidlib";
        public static readonly string[] Travels = { "profile.sav", "profile.bak", "settings.json" };
        public static readonly string[] Stays = { "profile.tmp", "consent.dat", "quarantine" };

        public static List<string> Check(string library = Library)
        {
            var found = new List<string>();
            string Read(string relative)
            {
                var path = Path.Combine(library, relative);
                if (File.Exists(path)) return File.ReadAllText(path);
                found.Add("missing " + path.Replace('\\', '/'));
                return "";
            }
            var manifest = Read("AndroidManifest.xml");
            var full = Read("res/xml/raft_backup_rules.xml");
            var extraction = Read("res/xml/raft_data_extraction_rules.xml");
            if (manifest.Length > 0)
            {
                if (!manifest.Contains("android:allowBackup=\"true\"")) found.Add("backup is not allowed in the manifest");
                if (!manifest.Contains("android:usesCleartextTraffic=\"false\"")) found.Add("cleartext traffic is not switched off");
                if (!manifest.Contains("@xml/raft_backup_rules")) found.Add("the manifest does not point at the backup rules");
                if (!manifest.Contains("@xml/raft_data_extraction_rules")) found.Add("the manifest does not point at the data extraction rules");
                if (Regex.IsMatch(manifest, "android:debuggable=\"true\"")) found.Add("the library marks the app debuggable");
            }
            Rules(found, "backup rules", Includes(full), Excludes(full));
            foreach (var section in new[] { "cloud-backup", "device-transfer" })
            {
                var block = Regex.Match(extraction, "<" + section + ">(.*?)</" + section + ">", RegexOptions.Singleline);
                if (!block.Success) { found.Add("the data extraction rules have no " + section + " section"); continue; }
                Rules(found, section, Includes(block.Value), Excludes(block.Value));
                if (!Includes(block.Value).SetEquals(Includes(full)))
                    found.Add(section + " does not include the same files as the backup rules");
            }
            return found;
        }

        static HashSet<string> Includes(string xml) =>
            new HashSet<string>(Regex.Matches(xml, "<include [^>]*path=\"([^\"]+)\"").Cast<Match>().Select(match => match.Groups[1].Value));

        static HashSet<string> Excludes(string xml) =>
            new HashSet<string>(Regex.Matches(xml, "<exclude [^>]*path=\"([^\"]+)\"").Cast<Match>().Select(match => match.Groups[1].Value));

        static void Rules(List<string> found, string what, HashSet<string> included, HashSet<string> excluded)
        {
            foreach (var name in Travels)
                if (!included.Contains(name) || excluded.Contains(name)) found.Add(what + ": " + name + " must be included");
            foreach (var name in Stays)
                if (included.Any(path => path.Contains(name))) found.Add(what + ": " + name + " must not be included");
        }
    }
}
