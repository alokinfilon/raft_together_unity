using System.Linq;
using Game.Editor.Build;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 35: the three variants coexist on one phone, the release id carries no suffix, and a placeholder
    /// release cannot be uploaded. Once the owner chooses the id, `ThePlaceholderIsStillInUse` is expected to start
    /// failing: that is the moment to replace it with a check for the real id.</summary>
    public sealed class ReleaseIdentityTests
    {
        [Test]
        public void TheThreeVariantsHaveDistinctIds()
        {
            var ids = new[] { "dev", "qa", "release" }.Select(variant => BuildIdentity.Of(variant).id).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void OnlyDevAndQaCarryASuffixAndOnlyDevIsADevelopmentBuild()
        {
            Assert.That(BuildIdentity.Of("dev").id, Does.EndWith(".dev"));
            Assert.That(BuildIdentity.Of("qa").id, Does.EndWith(".qa"));
            var release = BuildIdentity.Of("release").id;
            Assert.That(release, Does.Not.EndWith(".dev").And.Not.EndWith(".qa"));
            Assert.That(BuildIdentity.Of("dev").options.HasFlag(UnityEditor.BuildOptions.Development), Is.True);
            Assert.That(BuildIdentity.Of("release").options.HasFlag(UnityEditor.BuildOptions.Development), Is.False);
        }

        [Test]
        public void APlaceholderReleaseOrAMissingKeyCannotBeUploaded()
        {
            var problems = BuildIdentity.UploadProblems("release", "");
            Assert.That(problems.Any(text => text.Contains("placeholder")));
            Assert.That(problems.Any(text => text.Contains("RAFT_KEYSTORE")));
            Assert.That(BuildIdentity.UploadProblems("qa", "key.jks"), Is.Not.Empty);
        }

        [Test]
        public void ThePlaceholderIsStillInUse() =>
            Assert.That(BuildIdentity.IsPlaceholder(BuildIdentity.Of("release").id), Is.True,
                "the owner has chosen a real id: replace this test with a check for that id and no placeholder");
    }
}
