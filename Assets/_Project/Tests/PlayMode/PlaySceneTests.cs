using System.Collections;
using Game.Boot.Root;
using Game.Core.Run;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>The scene that ships, on real frames. Anything logged as an error fails it.</summary>
    public sealed class PlaySceneTests
    {
        [UnityTest]
        public IEnumerator EveryLevelStartsFromThePlaySceneAndCanBeLeft()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Play.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            var harness = Object.FindFirstObjectByType<PlayHarness>();
            Assert.That(harness, Is.Not.Null);
            Assert.That(harness.Catalogue.levels.Count, Is.EqualTo(5));
            var faster = Time.timeScale;
            Time.timeScale = 10f;
            foreach (var level in harness.Catalogue.levels)
            {
                Assert.That(harness.Play(level), Is.True, level.id);
                for (var frame = 0; frame < 2000 && harness.Run.Phase != RunPhase.Active; frame++) yield return null;
                Assert.That(harness.Run.Phase, Is.EqualTo(RunPhase.Active), level.id);
                for (var tick = 0; tick < 25; tick++) yield return new WaitForFixedUpdate();
                harness.Leave();
                yield return null;
            }
            Time.timeScale = faster;
            yield return SceneManager.UnloadSceneAsync("Play");
        }
    }
}
