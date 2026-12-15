using System;
using System.Collections;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Content;
using Game.Gameplay.Run;
using Game.Gameplay.Vehicle;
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
        /// <summary>The materials of the effects of every run.</summary>
        public Material ParticleMaterial, RippleMaterial;
        public FollowCamera Follow;
        /// <summary>Asked when a run is composed: how many crew mates ride, and how the raft is dressed.</summary>
        public Func<int> CrewSize;
        public Func<RaftLook> Look;
        public ILog Log;
        /// <summary>Given to every run as the first listener for its result.</summary>
        public Action<RunResult> OnFinished;
        /// <summary>Told how far a load has come, 0 to 1.</summary>
        public Action<float> OnProgress;

        /// <summary>Null while no run exists.</summary>
        public RunScope Current { get; private set; }

        /// <summary>How long a load may take before it is given up, counted in real time since the
        /// game stands still while it runs.</summary>
        public float loadDeadlineSeconds = 20f;

        LevelDefinition _level;
        Coroutine _loading;
        Deadline _deadline;
        Action<OpStatus> _done;

        public void Load(string levelId, Action<OpStatus> done)
        {
            // after "next" the finished run is still standing
            DisposeRun();
            _done = done;
            _level = Catalogue == null ? null : Catalogue.levels.Find(one => one != null && one.id == levelId);
            StartLoading();
        }

        public void Reload(Action<OpStatus> done)
        {
            _done = done;
            DisposeRun();
            StartLoading();
        }

        void StartLoading()
        {
            _deadline = new Deadline(loadDeadlineSeconds);
            _loading = StartCoroutine(LoadThenCompose());
        }

        void Update()
        {
            if (_loading == null || _deadline == null || !_deadline.Advance(Time.unscaledDeltaTime)) return;
            // no answer in time: stop waiting, drop what was half made, and say so
            StopCoroutine(_loading);
            Log.Failure(LogCategory.Content, _level != null ? _level.id : "level", "load timed out");
            DisposeRun();
            Finish(OpStatus.TimedOut);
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
            OnProgress?.Invoke(0.7f);
            Finish(Compose() ? OpStatus.Succeeded : OpStatus.Failed);
        }

        bool Compose()
        {
            try
            {
                Current = RunComposer.Compose(new RunRequest
                {
                    Level = _level,
                    ParticleMaterial = ParticleMaterial,
                    RippleMaterial = RippleMaterial,
                    Intent = Intent,
                    CrewSize = CrewSize != null ? CrewSize() : 0,
                    Look = Look != null ? Look() : RaftLook.Plain,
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
            _deadline = null;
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
