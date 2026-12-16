using System;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;

namespace Game.Core.App
{
    /// <summary>What a screen may ask of the application. A command that is not allowed now is refused.</summary>
    public interface IAppCommands
    {
        void PlayLevel(string levelId);
        void Retry();
        void Next();
        void GoHome();
    }

    /// <summary>Whoever loads levels and holds the current run.</summary>
    public interface IRunHost
    {
        /// <summary>done is called once, now or later.</summary>
        void Load(string levelId, Action<OpStatus> done);
        /// <summary>A new attempt at the loaded level.</summary>
        void Reload(Action<OpStatus> done);
        /// <summary>Gives up on a load in progress; it then ends as Cancelled.</summary>
        void CancelLoad();
        void Begin();
        /// <summary>The run stops being played, before it is taken down.</summary>
        void Leave();
        /// <summary>Takes the run and what it was made in away; done is called once, now or later.</summary>
        void Unload(Action done);
    }

    /// <summary>The only writer of the application state.</summary>
    public sealed class AppFlow : IAppCommands
    {
        public const string LoadFailedKey = "error.load_failed";

        public AppState State { get; private set; } = AppState.Booting;
        /// <summary>Set when returning to the menu after a failure.</summary>
        public string MenuMessageKey { get; private set; } = "";
        /// <summary>Shows a finished run.</summary>
        public Action<RunResult> PresentResult;
        /// <summary>Where results are kept.</summary>
        public IProfileRepository Profile;
        /// <summary>Whether a level may be started from the menu. Left empty, any level may be.</summary>
        public Func<string, bool> CanPlay;

        readonly IRunHost _host;
        readonly IPauseService _pause;
        readonly AppEvents _events;
        /// <summary>The level after a given one; empty after the last.</summary>
        readonly Func<string, string> _following;
        readonly ILog _log;
        string _levelId = "";
        /// <summary>The level being played or loaded; empty before the first.</summary>
        public string LevelId => _levelId;
        RunId _applied;
        PauseHold _loading;

        public AppFlow(IRunHost host, IPauseService pause, AppEvents events, Func<string, string> following, ILog log)
        {
            _host = host;
            _pause = pause;
            _events = events;
            _following = following;
            _log = log;
        }

        public void EnterMenu()
        {
            if (State != AppState.Booting) Refuse(nameof(EnterMenu));
            else Move(AppState.Menu);
        }

        public void PlayLevel(string levelId)
        {
            if (State != AppState.Menu)
            {
                Refuse(nameof(PlayLevel));
                return;
            }
            if (CanPlay != null && !CanPlay(levelId))
            {
                _log?.Write(LogCategory.Flow, LogLevel.Warning, "PlayLevel refused: " + (string.IsNullOrEmpty(levelId) ? "(no id)" : levelId) + " is locked or unknown");
                return;
            }
            _levelId = levelId;
            Load();
        }

        /// <summary>Disposes the run and composes a new one.</summary>
        public void Retry()
        {
            if (State != AppState.InRun)
            {
                Refuse(nameof(Retry));
                return;
            }
            Move(AppState.Unloading);
            Move(AppState.LoadingLevel);
            _host.Reload(Finished);
        }

        /// <summary>The level after this one; after the last, the menu.</summary>
        public void Next()
        {
            if (State != AppState.InRun)
            {
                Refuse(nameof(Next));
                return;
            }
            var following = _following(_levelId);
            if (string.IsNullOrEmpty(following))
            {
                GoHome();
                return;
            }
            _levelId = following;
            Move(AppState.Unloading);
            Load();
        }

        public void GoHome()
        {
            if (State != AppState.InRun)
            {
                Refuse(nameof(GoHome));
                return;
            }
            Move(AppState.Unloading);
            _host.Unload(() =>
            {
                MenuMessageKey = "";
                Move(AppState.Menu);
            });
        }

        public void CancelLoad()
        {
            if (State == AppState.LoadingLevel) _host.CancelLoad();
        }

        /// <summary>A run's result is applied once, and written before anyone is shown it.</summary>
        public void ApplyResult(RunResult result)
        {
            if (result.RunId.Equals(_applied)) return;
            _applied = result.RunId;
            if (Profile != null && Profile.ApplyRunResult(result)) Profile.Commit(CommitReason.RunEnd);
            _log.Write(LogCategory.Flow, LogLevel.Info,
                $"Run {result.Outcome} after {result.Seconds:0.0} s, {result.HitCount} hits");
            PresentResult?.Invoke(result);
        }

        void Load()
        {
            MenuMessageKey = "";
            Move(AppState.LoadingLevel);
            _host.Load(_levelId, Finished);
        }

        void Finished(OpStatus status)
        {
            if (State != AppState.LoadingLevel) return;
            if (status == OpStatus.Succeeded)
            {
                Move(AppState.InRun);
                return;
            }
            if (status != OpStatus.Cancelled)
            {
                _log.Write(LogCategory.Flow, LogLevel.Warning, $"Load of {_levelId} ended as {status}");
                _events.LoadFailed.Publish(new LoadFailure(_levelId, status));
            }
            // taking the half-made run away counts as unloading, and cannot be cancelled
            Move(AppState.Unloading);
            var message = status == OpStatus.Cancelled ? "" : LoadFailedKey;
            _host.Unload(() =>
            {
                MenuMessageKey = message;
                Move(AppState.Menu);
            });
        }

        /// <summary>The game stays paused while loading and unloading.</summary>
        void Move(AppState next)
        {
            State = next;
            if (next == AppState.LoadingLevel || next == AppState.Unloading)
            {
                if (_loading == null) _loading = _pause.Acquire(PauseReason.Loading);
                if (next == AppState.Unloading) _host.Leave();
            }
            else
            {
                if (next == AppState.InRun) _host.Begin();
                _loading?.Dispose();
                _loading = null;
            }
            _events.AppStateChanged.Publish(next);
        }

        void Refuse(string request) =>
            _log.Write(LogCategory.Flow, LogLevel.Warning, $"Refused {request} while {State}");
    }
}
