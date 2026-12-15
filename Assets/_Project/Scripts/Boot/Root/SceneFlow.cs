using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Core.Common;
using Game.Gameplay.Cameras;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot.Root
{
    /// <summary>The only caller of the scene manager. The bootstrap scene stays; the play scene
    /// comes on top of it for as long as a run is wanted, and is the active scene while it is
    /// there, so what a run makes is made in it.</summary>
    public sealed class SceneFlow : ISceneFlow
    {
        readonly string _scene;
        readonly ILog _log;
        readonly Camera _menuCamera;
        readonly Scene _home;
        bool _busy;

        /// <param name="menuCamera">Shown while no play scene is, and put away while one is.</param>
        public SceneFlow(Scene home, Camera menuCamera, ILog log, string scene = PlaySceneRules.SceneName)
        {
            _home = home;
            _menuCamera = menuCamera;
            _log = log;
            _scene = scene;
        }

        public bool Busy => _busy;
        public PlaySceneAnchor Anchor { get; private set; }

        public async Task<OpStatus> LoadRunAsync()
        {
            if (_busy) return OpStatus.Unavailable;
            _busy = true;
            try
            {
                var scene = SceneManager.GetSceneByName(_scene);
                // started from the play scene itself in the editor, or loaded before: take it as it is
                if (!scene.isLoaded)
                {
                    var load = SceneManager.LoadSceneAsync(_scene, LoadSceneMode.Additive);
                    if (load == null)
                    {
                        _log.Failure(LogCategory.Content, _scene, "the scene is not in the build");
                        return OpStatus.Failed;
                    }
                    await Finished(load);
                    scene = SceneManager.GetSceneByName(_scene);
                }
                return Adopt(scene);
            }
            catch (Exception error)
            {
                _log.Failure(LogCategory.Content, _scene, error.ToString());
                return OpStatus.Failed;
            }
            finally { _busy = false; }
        }

        public async Task<OpStatus> ReloadRunAsync()
        {
            if (_busy) return OpStatus.Unavailable;
            if (Anchor == null) return OpStatus.Failed;
            // a frame, so what the last run destroyed is gone before the next is made
            await Awaitable.NextFrameAsync();
            return OpStatus.Succeeded;
        }

        public async Task<OpStatus> UnloadRunAsync()
        {
            if (_busy) return OpStatus.Unavailable;
            _busy = true;
            try
            {
                var scene = SceneManager.GetSceneByName(_scene);
                Anchor = null;
                if (scene.isLoaded)
                {
                    var unload = SceneManager.UnloadSceneAsync(scene);
                    if (unload != null) await Finished(unload);
                }
                if (_home.IsValid() && _home.isLoaded) SceneManager.SetActiveScene(_home);
                if (_menuCamera != null) _menuCamera.enabled = true;
                return OpStatus.Succeeded;
            }
            catch (Exception error)
            {
                _log.Failure(LogCategory.Content, _scene, error.ToString());
                return OpStatus.Failed;
            }
            finally { _busy = false; }
        }

        OpStatus Adopt(Scene scene)
        {
            if (!scene.isLoaded)
            {
                _log.Failure(LogCategory.Content, _scene, "the scene did not load");
                return OpStatus.Failed;
            }
            var roots = new List<GameObject>(scene.GetRootGameObjects());
            var problems = PlaySceneRules.Problems(roots);
            if (problems.Count > 0)
            {
                _log.Failure(LogCategory.Content, _scene, string.Join("; ", problems));
                return OpStatus.Failed;
            }
            foreach (var root in roots)
            {
                var anchor = root.GetComponentInChildren<PlaySceneAnchor>(true);
                if (anchor != null) Anchor = anchor;
            }
            SceneManager.SetActiveScene(scene);
            if (_menuCamera != null) _menuCamera.enabled = false;
            return OpStatus.Succeeded;
        }

        static Task Finished(AsyncOperation operation)
        {
            var source = new TaskCompletionSource<bool>();
            if (operation.isDone) source.SetResult(true);
            else operation.completed += _ => source.TrySetResult(true);
            return source.Task;
        }
    }
}
