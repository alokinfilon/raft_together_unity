using Game.Core.Ports;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Remote values: the shipped answer with nothing set, and a bad answer never gets through.</summary>
    public sealed class RemoteConfigTests
    {
        sealed class Says : IRemoteConfig
        {
            readonly int _answer;
            public Says(int answer) { _answer = answer; }
            public int GetInt(string key, int fallback) => _answer;
            public bool GetBool(string key, bool fallback) => fallback;
        }

        [Test]
        public void WithNothingSetTheShippedAnswerComes() =>
            Assert.That(RemoteKeys.LoadDeadlineSeconds(new DefaultRemoteConfig()), Is.EqualTo(RemoteKeys.LoadDeadlineDefault));

        [TestCase(15, 15)]
        [TestCase(3, 3)]
        [TestCase(30, 30)]
        [TestCase(2, 10)]
        [TestCase(31, 10)]
        [TestCase(-5, 10)]
        [TestCase(int.MaxValue, 10)]
        public void AnAnswerOutsideItsRangeIsReplacedByTheShippedOne(int said, int expected) =>
            Assert.That(RemoteKeys.LoadDeadlineSeconds(new Says(said)), Is.EqualTo(expected));

        [Test]
        public void NoConfigAtAllIsTheShippedAnswer() =>
            Assert.That(RemoteKeys.LoadDeadlineSeconds(null), Is.EqualTo(RemoteKeys.LoadDeadlineDefault));
    }
}
