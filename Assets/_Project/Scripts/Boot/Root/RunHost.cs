using System;
using System.Collections;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Run;
using Game.Systems.Input;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>The only loader and unloader of levels, and the holder of the current run. Only the
    /// level being played is in memory, and it is kept across retries.</summary>
    public sealed class RunHost : MonoBehaviour, IRunHost
    {
        public GameCatalogue Catalogue;
        public IntentCollector Intent;
        public FollowCamera Follow;
        public ILog Log;
        /// <summary>Given to every run as the first listener for its result.</summary>
        public Action<RunResult> OnFinished;
        /// <summary>Told how far a load has come, 0 to 1.</summary>
        public Action<float> OnProgress;

        /// <summary>Null while no run exists.</summary>
        public RunScope Current { get; private set; }

        LevelDefinition _level;
        LevelRoot _prefab;
        Coroutine _loading;
        Action<OpStatus> _done;

        public void Load(string levelId, Action<OpStatus> done)
        {
            // after "next" the finished run is still standing
            DisposeRun();
            _done = done;
            _level = Catalogue == null ? null : Catalogue.levels.Find(one => one != null && one.id == levelId);
            _prefab = null;
            _loading = StartCoroutine(LoadThenCompose());
        }

        public void Reload(Action<OpStatus> done)
        {
            _done = done;
            DisposeRun();
            _loading = StartCoroutine(LoadThenCompose());
        }

        public void CancelLoad()
        {
            if (_loading == null) return;
            StopCoroutine(_loading);
            Finish(OpStatus.Cancelled);
        }

        public void Begin() => Current?.Begin();

        public void Leave()
        {
            if (Current == null) return;
            Current.Ticker.Stop();
            Current.Machine.TryMove(RunPhase.Leaving);
        }

        public void Unload()
        {
            DisposeRun();
            _level = null;
            _prefab = null;
            Resources.UnloadUnusedAssets();
        }

        IEnumerator LoadThenCompose()
        {
            OnProgress?.Invoke(0f);
            // a frame for the cover to show, and for the last run to be gone
            yield return null;
            if (_level == null)
            {
                Log.Failure(LogCategory.Content, "level", "not in the catalogue");
                Finish(OpStatus.Failed);
                yield break;
            }
            if (_prefab == null)
            {
                var request = Resources.LoadAsync<GameObject>(_level.prefabPath);
                yield return request;
                _prefab = request.asset is GameObject found ? found.GetComponent<LevelRoot>() : null;
            }
            OnProgress?.Invoke(0.7f);
            Finish(Compose() ? OpStatus.Succeeded : OpStatus.Failed);
        }

        bool Compose()
        {
            if (_prefab == null)
            {
                Log.Failure(LogCategory.Content, _level.id, "no level prefab");
                return false;
            }
            try
            {
                Current = RunComposer.Compose(new RunRequest
                {
                    Level = _level,
                    Prefab = _prefab,
                    Intent = Intent,
                    Camera = Follow,
                    Log = Log,
                    OnFinished = OnFinished,
                });
            }
            catch (Exception thrown)
            {
                Log.Failure(LogCategory.Run, _level.id, thrown.ToString());
                Current = null;
            }
            return Current != null;
        }

        void Finish(OpStatus status)
        {
            _loading = null;
            var done = _done;
            _done = null;
            if (status == OpStatus.Succeeded) OnProgress?.Invoke(1f);
            done?.Invoke(status);
        }

        void DisposeRun()
        {
            Current?.Dispose();
            Current = null;
        }

        void OnDestroy() => DisposeRun();
    }
}
