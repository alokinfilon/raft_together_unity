using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phases 27 and 28: no currency for money and no advertising exist anywhere, until a
    /// decision record says otherwise (docs/decisions 0019 and 0020, default none). If one is ever
    /// approved, these tests change in the same commit as the record.</summary>
    public sealed class MonetizationAbsenceTests
    {
        const string Root = "Assets/_Project";
        static readonly Regex PackageNames = new Regex(
            @"purchasing|\.ads|unityads|admob|applovin|ironsource|unity\.services|firebase|appsflyer|adjust|facebook|billing|iap|mediation|analytics|advertis",
            RegexOptions.IgnoreCase);
        static readonly Regex TypeNames = new Regex(
            @"^I?(Wallet|Store|Purchase\w*|Billing\w*|Advert\w*|Interstitial\w*|Rewarded\w*|AdService|AdPlacement\w*|AdRequest\w*|Iap\w*|Offer\w*)$");
        static readonly Regex TextWords = new Regex(
            @"purchase|\bprice\b|real money|\bads?\b|advert|\bsponsor|subscri|billing|premium|\boffer\b|watch a video|remove ads",
            RegexOptions.IgnoreCase);

        // ---- packages and folders ----

        [Test]
        public void NoBillingAdvertisingOrAnalyticsPackageIsInTheManifestOrTheLock()
        {
            foreach (var file in new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
            {
                var names = Regex.Matches(File.ReadAllText(file), "\"([a-z0-9._-]+)\"\\s*:\\s*[\\{\"]")
                    .Cast<Match>().Select(match => match.Groups[1].Value)
                    .Where(name => name.Contains(".") && PackageNames.IsMatch(name)).ToArray();
                Assert.That(names, Is.Empty, file);
            }
        }

        [Test]
        public void TheManifestAndTheRegisterAgreeAndNothingIsVendoredUnderThirdParty()
        {
            Assert.That(Directory.Exists("Assets/ThirdParty"), Is.False, "no third-party code or assets are checked in");
            var register = File.ReadAllText("docs/third-party-register.md");
            var manifest = File.ReadAllText("Packages/manifest.json");
            foreach (Match match in Regex.Matches(manifest, "\"(com\\.[a-z0-9._-]+)\""))
            {
                var name = match.Groups[1].Value;
                var listed = name.StartsWith("com.unity.modules.") ? name.Substring("com.unity.modules.".Length) : name;
                Assert.That(register, Does.Contain(listed), name + " is in the manifest but not in the register");
            }
            Assert.That(register, Does.Contain("No third-party assets, fonts, sounds, analytics, advertising, billing or network add-ons"));
        }

        [Test]
        public void NoPluginInTheProjectBelongsToAnAdOrBillingVendor()
        {
            var found = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".aar") || path.EndsWith(".jar") || path.EndsWith(".so") || path.EndsWith(".androidlib"))
                .Where(path => PackageNames.IsMatch(Path.GetFileName(path))).ToArray();
            Assert.That(found, Is.Empty);
        }

        // ---- engine settings ----

        static string Enabled(string yaml, string section)
        {
            var start = yaml.IndexOf("  " + section + ":", StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), section + " not found in the connect settings");
            return Regex.Match(yaml.Substring(start), @"(m_Enabled|m_EnableCloudDiagnosticsReporting): (\d)").Groups[2].Value;
        }

        [Test]
        public void TheEnginesOwnAdPurchaseAnalyticsAndReportingServicesAreOff()
        {
            var yaml = File.ReadAllText("ProjectSettings/UnityConnectSettings.asset");
            Assert.That(Regex.Match(yaml, @"^  m_Enabled: (\d)", RegexOptions.Multiline).Groups[1].Value, Is.EqualTo("0"), "services");
            foreach (var section in new[] { "UnityPurchasingSettings", "UnityAnalyticsSettings", "UnityAdsSettings", "PerformanceReportingSettings" })
                Assert.That(Enabled(yaml, section), Is.EqualTo("0"), section);
            Assert.That(Enabled(yaml, "CrashReportingSettings"), Is.EqualTo("0"), "cloud diagnostics");
            StringAssert.DoesNotContain("m_AndroidGameId: 1", yaml);
            Assert.That(Regex.IsMatch(yaml, @"m_AndroidGameId: \S"), Is.False, "no ad game id");
        }

        // ---- our own code ----

        [Test]
        public void NoWalletStoreOrAdTypeExistsInOurAssemblies()
        {
            var found = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => assembly.GetName().Name.StartsWith("Game.") && !assembly.GetName().Name.StartsWith("Game.Tests"))
                .SelectMany(assembly =>
                {
                    try { return assembly.GetTypes(); }
                    catch (ReflectionTypeLoadException exception) { return exception.Types.Where(type => type != null); }
                })
                .Where(type => TypeNames.IsMatch(type.Name)).Select(type => type.FullName).ToArray();
            Assert.That(found, Is.Empty);
        }

        // ---- player-facing text ----

        static string[] Offending(string csv) =>
            csv.Split('\n').Skip(1).Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0)
                .Where(line => !line.StartsWith("privacy.") && TextWords.IsMatch(line)).ToArray(); // the privacy text may say there are no ads

        [Test]
        public void NoTextAsksForMoneyOrOffersAnAd() =>
            Assert.That(Offending(File.ReadAllText(Root + "/Data/Text/text.csv")), Is.Empty);

        [Test]
        public void TheTextCheckCatchesATemporaryAdKey()
        {
            var csv = "keys,en\nmenu.play,Play\nshop.buy,Buy\nad.reward,Watch a video for coins\nstore.price,Price\n";
            Assert.That(Offending(csv), Has.Length.EqualTo(2));
            Assert.That(Offending("keys,en\nmenu.play,Play\nshop.buy,Buy\n"), Is.Empty, "buying with earned coins is allowed");
        }
    }
}
