using System.Collections.Generic;
using Game.Gameplay.Cameras;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Boot.Root
{
    /// <summary>What the play scene must and must not hold. The application checks it on every load,
    /// and a test checks the scene as it ships.</summary>
    public static class PlaySceneRules
    {
        public const string SceneName = "Play";

        /// <summary>Empty when the scene is as it should be.</summary>
        public static List<string> Problems(IEnumerable<GameObject> roots)
        {
            var found = new List<string>();
            int anchors = 0, cameras = 0;
            foreach (var root in roots)
            {
                anchors += root.GetComponentsInChildren<PlaySceneAnchor>(true).Length;
                cameras += root.GetComponentsInChildren<Camera>(true).Length;
                if (root.GetComponentInChildren<AppRoot>(true) != null) found.Add("holds the application root");
                if (root.GetComponentInChildren<EventSystem>(true) != null) found.Add("holds an event system");
                if (root.GetComponentInChildren<Canvas>(true) != null) found.Add("holds a canvas");
                if (root.GetComponentInChildren<AudioListener>(true) != null) found.Add("holds an audio listener");
            }
            if (anchors != 1) found.Add("has " + anchors + " anchors, not one");
            if (cameras != 1) found.Add("has " + cameras + " cameras, not one");
            foreach (var root in roots)
            {
                var anchor = root.GetComponentInChildren<PlaySceneAnchor>(true);
                if (anchor == null) continue;
                if (anchor.Follow == null) found.Add("the anchor has no camera");
                if (anchor.LevelSlot == null) found.Add("the anchor has no level slot");
                else if (anchor.LevelSlot.childCount != 0) found.Add("the level slot is not empty");
            }
            return found;
        }
    }
}
