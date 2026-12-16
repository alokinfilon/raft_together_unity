using System;
using System.Threading.Tasks;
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
    /// <summary>Builds and holds the current run, in the play scene the scene flow provides. The
    /// level being played is kept across retries, and the scene with it; going home takes both
    /// away. A load that is given up on and finishes later is discarded.</summary>
    public sealed class RunHost : MonoBehaviour, IRunHost
    {
        public GameCatalogue Catalogue;
        public ISceneFlow Scenes;
        public Game.Core.Intent.IIntentSource Intent;
        /// <summary>The materials of the effects of every run.</summary>
        public Material ParticleMaterial, RippleMaterial;
        /// <summary>Asked when a run is composed: how many crew mates ride, and how the raft is dressed.</summary>
        public Func<int> CrewSize;
        public Func<RaftLook> Look;
        /// <summary>Asked when a run is composed: the share of each effect burst to make.</summary>
        public Func<float> ParticleScale;
        public Func<float> DecorationDensity;
        /// <summary>Asked when a run is composed: whether the player wants a calmer screen.</summary>
        public Func<bool> ReduceMotion;
        /// <summary>How long the camera may spend on the finishing shot.</summary>
        public float FinishShotSeconds = 1.2f;
#if UNITY_EDITOR || GAME_DEV
        /// <summary>Development only: trial tuning applied to each run's rules.</summary>
        public Func<RunRules, RunRules> RulesAdjust;
#endif
        public ILog Log;
        public IEventObserver Observer;
        /// <summary>Given to every run as the first listener for its result.</summary>
        public Action<RunResult> OnFinished;
        /// <summary>Told how far a load has come, 0 to 1.</summary>
        public Action<float> OnProgress;

        /// <summary>Null while no run exists.</summary>
        public RunScope Current { get; private set; }
        /// <summary>The level being played or loaded; empty when none.</summary>
        public string LevelId => _level != null ? _level.Id : "";

        /// <summary>How long a load may take before it is given up, counted in real time since the
        /// game stands still while it runs.</summary>
        public float loadDeadlineSeconds = 10f;
        /// <summary>How long going home waits for a load that was given up on to end.</summary>
        public float unloadWaitSeconds = 10f;

        LevelDefinition _level;
        Deadline _deadline;
        Action<OpStatus> _done;
        bool _loading;
        float _loadStarted;
        /// <summary>Every request takes the next number; an answer for an older one is dropped.</summary>
        int _ticket;

        public void Load(string levelId, Action<OpStatus> done)
        {
            // after "next" the finished run is still standing
            DisposeRun();
            _done = done;
            _level = Catalogue == null ? null : Catalogue.Level(levelId);
            StartLoading(false);
        }

        public void Reload(Action<OpStatus> done)
        {
            _done = done;
            DisposeRun();
            StartLoading(true);
        }

        void StartLoading(bool again)
        {
            _deadline = new Deadline(loadDeadlineSeconds);
            _loading = true;
            _loadStarted = Time.realtimeSinceStartup;
            _ = LoadThenComposeAsync(++_ticket, again);
        }

        void Update()
        {
            if (!_loading || _deadline == null || !_deadline.Advance(Time.unscaledDeltaTime)) return;
            // no answer in time: stop waiting, drop what was half made, and say so
            _ticket++;
            Log.Failure(LogCategory.Content, _level != null ? _level.Id : "level", "load timed out");
            DisposeRun();
            Finish(OpStatus.TimedOut);
        }

        public void CancelLoad()
        {
            if (!_loading) return;
            _ticket++;
            Finish(OpStatus.Cancelled);
        }

        public void Begin() => Current?.Begin();

        public void Leave()
        {
            Current?.Leave();
        }

        public void Unload(Action done)
        {
            _ticket++;
            _loading = false;
            DisposeRun();
            _level = null;
            _ = UnloadSceneAsync(done);
        }

        async Task UnloadSceneAsync(Action done)
        {
            try
            {
                // a load that was given up on may still be going: the scene is taken once it ends
                var patience = new Deadline(unloadWaitSeconds);
                while (await Scenes.UnloadRunAsync() == OpStatus.Unavailable)
                {
                    if (patience.Advance(Time.unscaledDeltaTime)) break;
                    await Awaitable.NextFrameAsync();
                }
                var unloadStarted = Time.realtimeSinceStartup;
                Resources.UnloadUnusedAssets();
                Step("unload unused assets", unloadStarted);
            }
            catch (Exception error) { Log.Failure(LogCategory.Content, "unload", error.ToString()); }
            done?.Invoke();
        }

        async Task LoadThenComposeAsync(int ticket, bool again)
        {
            try
            {
                OnProgress?.Invoke(0f);
                // a frame for the cover to show, and for the last run to be gone
                await Awaitable.NextFrameAsync();
                if (ticket != _ticket) return;
                if (_level == null)
                {
                    Log.Failure(LogCategory.Content, "level", "not in the catalogue");
                    Finish(OpStatus.Failed);
                    return;
                }
                var status = again ? await Scenes.ReloadRunAsync() : await Scenes.LoadRunAsync();
                // given up on while it was loading: whatever it made is discarded
                if (ticket != _ticket) return;
                if (status != OpStatus.Succeeded)
                {
                    Finish(status);
                    return;
                }
                OnProgress?.Invoke(0.7f);
                Finish(Compose() ? OpStatus.Succeeded : OpStatus.Failed);
            }
            catch (Exception error)
            {
                Log.Failure(LogCategory.Run, _level != null ? _level.Id : "level", error.ToString());
                if (ticket == _ticket) Finish(OpStatus.Failed);
            }
        }

        bool Compose()
        {
            var composeStarted = Time.realtimeSinceStartup;
#if UNITY_EDITOR || GAME_DEV
            if (Current != null) Log.Failure(LogCategory.Run, _level.Id, "a second run is being made while one exists");
#endif
            var anchor = Scenes.Anchor;
            if (anchor == null)
            {
                Log.Failure(LogCategory.Run, _level.Id, "no play scene to build in");
                return false;
            }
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
                    ParticleScale = ParticleScale != null ? ParticleScale() : 1f,
                    DecorationDensity = DecorationDensity != null ? DecorationDensity() : 1f,
                    ReduceMotion = ReduceMotion != null && ReduceMotion(),
                    FinishShotSeconds = FinishShotSeconds,
#if UNITY_EDITOR || GAME_DEV
                    RulesAdjust = RulesAdjust,
#endif
                    Camera = anchor.Follow,
                    LevelSlot = anchor.LevelSlot,
                    Log = Log,
                    OnFinished = OnFinished,
                    Observer = Observer,
                });
            }
            catch (Exception thrown)
            {
                Log.Failure(LogCategory.Run, _level.Id, thrown.ToString());
                Current = null;
            }
            Step("compose run", composeStarted);
            return Current != null;
        }

        void Finish(OpStatus status)
        {
            if (_loading) Log.Write(LogCategory.Perf, LogLevel.Info,
                (_level != null ? _level.Id : "level") + " load " + status + " in "
                + ((Time.realtimeSinceStartup - _loadStarted) * 1000f).ToString("F0") + " ms");
            _loading = false;
            _deadline = null;
            var done = _done;
            _done = null;
            if (status == OpStatus.Succeeded) OnProgress?.Invoke(1f);
            done?.Invoke(status);
        }

        void DisposeRun()
        {
            if (Current == null) return;
            var at = Time.realtimeSinceStartup;
            Current.Dispose();
            Current = null;
            Step("dispose run", at);
        }

        /// <summary>One line per step of a level change: how long it took and, in a development build,
        /// how much memory the engine holds after it.</summary>
        void Step(string what, float startedAt)
        {
            var text = what + " " + ((Time.realtimeSinceStartup - startedAt) * 1000f).ToString("F0") + " ms";
#if UNITY_EDITOR || GAME_DEV
            text += ", " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)) + " MB allocated";
#endif
            Log.Write(LogCategory.Perf, LogLevel.Info, text);
        }

        void OnDestroy() => DisposeRun();
    }
}
