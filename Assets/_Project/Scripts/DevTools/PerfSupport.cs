using System.Collections;
using System.Globalization;
using System.IO;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using UnityEngine;

namespace Game.DevTools
{
    /// <summary>Two jobs for the measuring scripts. It writes one parseable line each for cold start, level
    /// load and retry (<c>PERF name=value ...</c>), and it starts the scripted performance run when a request
    /// file has been put in the app's data folder (<c>perf-request.txt</c>, pushed by Tools/perf-run.ps1).
    /// Time spent waiting for a consent answer is not counted in the start.</summary>
    public sealed class PerfSupport : MonoBehaviour
    {
        public const string RequestFile = "perf-request.txt";
        public const string Marker = "PERF ";

        AppRoot _app;
        readonly SubscriptionBag _bag = new SubscriptionBag();
        AppState _before = AppState.Booting;
        float _loadStarted;
        bool _retry, _started;

        public static string Line(string name, string detail, double milliseconds) =>
            Marker + name + (detail.Length > 0 ? " " + detail : "") + " ms=" + milliseconds.ToString("0", CultureInfo.InvariantCulture);

        public void Begin(AppRoot app)
        {
            _app = app;
            _bag.Add(app.Events.AppStateChanged.Subscribe(OnState));
            _bag.Add(app.Events.LowMemory.Subscribe(level => Emit(Marker + "low_memory level=" + level)));
            app.SuspendMilliseconds += ms => Emit(Marker + "suspend ms=" + ms.ToString("0.0", CultureInfo.InvariantCulture));
            _before = app.Flow.State;
            if (_before == AppState.Menu) OnState(AppState.Menu); // composed after the menu was reached
            StartCoroutine(WatchForRequest());
        }

        void OnDestroy() => _bag.Dispose();

        /// <summary>The log, and a file beside the records, because a phone may hide the app's own log lines.</summary>
        void Emit(string line)
        {
            _app.Log.Write(LogCategory.Perf, LogLevel.Info, line);
            try
            {
                var folder = Path.Combine(_app.DataDirectory, "performance");
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "perf-lines.txt"), line + "\n");
            }
            catch (IOException) { }
        }

        void OnState(AppState now)
        {
            var at = Time.realtimeSinceStartup;
            if (now == AppState.Menu && !_started)
            {
                _started = true;
                Emit(Line("cold_start", "", at * 1000.0));
            }
            else if (now == AppState.LoadingLevel)
            {
                _loadStarted = at;
                _retry = _before == AppState.Unloading;
            }
            else if (now == AppState.InRun && _before == AppState.LoadingLevel)
            {
                Emit(Line(_retry ? "retry" : "level_load", "level=" + _app.Flow.LevelId, (at - _loadStarted) * 1000.0));
            }
            _before = now;
        }

        IEnumerator WatchForRequest()
        {
            while (_app != null && _app.Flow.State != AppState.Menu) yield return new WaitForSecondsRealtime(0.5f);
            var path = Path.Combine(_app.DataDirectory, RequestFile);
            if (!File.Exists(path)) yield break;
            try { File.Delete(path); } catch (IOException) { yield break; }
            Emit(Marker + "run_requested");
            gameObject.AddComponent<PerformanceRun>().Begin(_app);
        }
    }
}
