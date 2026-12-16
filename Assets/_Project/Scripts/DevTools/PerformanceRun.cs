using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Run;
using UnityEngine;
using UnityEngine.Profiling;

namespace Game.DevTools
{
    /// <summary>A scripted pass through the game for measuring it: each level driven by the bot with
    /// the level's own data, then ten retries, then home. It writes one machine-readable record. Run it
    /// on the reference phone in a QA build, unplugged and cool; a record from the editor only shows
    /// that the run itself works.</summary>
    public sealed class PerformanceRun : MonoBehaviour
    {
        public int RetryCount = 10;
        public float SecondsPerLevel = 20f;
        /// <summary>0 means every level.</summary>
        public int MaxLevels;
        public bool Finished { get; private set; }
        /// <summary>Where the record went; empty if it could not be written.</summary>
        public string RecordPath { get; private set; } = "";

        AppRoot _app;
        IEnumerator _routine;

        public void Begin(AppRoot app)
        {
            _app = app;
            Finished = false;
            app.Dev.PlayAnyLevel = true; // the run plays every level, locked or not
            _routine = Run();
            StartCoroutine(_routine);
        }

        sealed class LevelRecord
        {
            public string Id;
            public double LoadSeconds;
            public FrameStats Frames = new FrameStats();
            public double BytesPerFrame;
            public string Outcome = "unfinished";
        }

        IEnumerator Run()
        {
            var levels = new List<LevelRecord>();
            var retries = new List<double>();
            var startMemory = Profiler.GetTotalAllocatedMemoryLong();
            var collector = _app.Host.Intent;
            var count = 0;
            foreach (var level in _app.Catalogue.Levels)
            {
                if (MaxLevels > 0 && count++ >= MaxLevels) break;
                var record = new LevelRecord { Id = level.Id };
                _app.Host.Intent = new BotIntentSource();
                var asked = Time.realtimeSinceStartup;
                _app.Flow.PlayLevel(level.Id);
                yield return Until(() => _app.Flow.State == AppState.InRun, 20f); // the load, not the countdown after it
                record.LoadSeconds = Time.realtimeSinceStartup - asked;
                yield return Until(() => Active(), 20f);
                if (!Active()) record.Outcome = "failed: never became active, state " + _app.Flow.State + (_app.Host.Current != null ? ", phase " + _app.Host.Current.Phase : "");
                if (Active()) yield return Measure(record);
                _app.Host.Intent = collector;
                if (_app.Flow.State == AppState.InRun) _app.Flow.GoHome();
                yield return Until(() => _app.Flow.State == AppState.Menu, 10f);
                levels.Add(record);
            }
            if (levels.Count > 0)
            {
                _app.Host.Intent = new BotIntentSource();
                _app.Flow.PlayLevel(levels[0].Id);
                yield return Until(() => Active(), 20f);
                for (var retry = 0; retry < RetryCount && Active(); retry++)
                {
                    var asked = Time.realtimeSinceStartup;
                    _app.Flow.Retry();
                    yield return null;
                    yield return Until(() => _app.Flow.State == AppState.InRun, 20f);
                    retries.Add(Time.realtimeSinceStartup - asked);
                    yield return Until(() => Active(), 20f);
                }
                _app.Host.Intent = collector;
                if (_app.Flow.State == AppState.InRun) _app.Flow.GoHome();
                yield return Until(() => _app.Flow.State == AppState.Menu, 10f);
            }
            RecordPath = Write(levels, retries, startMemory);
            Finished = true;
        }

        bool Active() => _app.Flow.State == AppState.InRun && _app.Host.Current != null
            && _app.Host.Current.Phase == RunPhase.Active;

        IEnumerator Measure(LevelRecord record)
        {
            var started = Time.realtimeSinceStartup;
            var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
            while (Active() && Time.realtimeSinceStartup - started < SecondsPerLevel)
            {
                record.Frames.Add(Time.unscaledDeltaTime * 1000f);
                yield return null;
            }
            record.BytesPerFrame = record.Frames.Count == 0 ? 0
                : (GC.GetAllocatedBytesForCurrentThread() - bytesBefore) / (double)record.Frames.Count;
            record.Outcome = Active() ? "timed" : _app.Host.Current != null ? _app.Host.Current.Phase.ToString() : "gone";
        }

        static IEnumerator Until(Func<bool> done, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        string Write(List<LevelRecord> levels, List<double> retries, long startMemory)
        {
            var text = new StringBuilder("{\n");
            var culture = CultureInfo.InvariantCulture;
            string N(double value) => value.ToString("0.###", culture);
            text.Append($"  \"utc\": \"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\",\n");
            text.Append($"  \"device\": \"{SystemInfo.deviceModel.Replace("\"", "")}\",\n");
            text.Append($"  \"tier\": \"{(_app.Tier != null ? _app.Tier.Level.ToString() : "none")}\",\n");
            text.Append($"  \"frameCap\": {Application.targetFrameRate},\n");
            text.Append("  \"bootStagesMs\": {");
            var first = true;
            if (_app.BootReport != null)
                foreach (var stage in _app.BootReport.Stages)
                {
                    text.Append((first ? "" : ", ") + $"\"{stage.Name}\": {N(stage.Milliseconds)}");
                    first = false;
                }
            text.Append("},\n  \"levels\": [\n");
            for (var index = 0; index < levels.Count; index++)
            {
                var one = levels[index];
                text.Append($"    {{\"id\": \"{one.Id}\", \"loadSeconds\": {N(one.LoadSeconds)}, \"frames\": {one.Frames.Count}, "
                    + $"\"p50Ms\": {N(one.Frames.Percentile(0.5))}, \"p95Ms\": {N(one.Frames.Percentile(0.95))}, "
                    + $"\"maxMs\": {N(one.Frames.MaxMilliseconds)}, \"hitches\": {one.Frames.Hitches}, "
                    + $"\"bytesPerFrame\": {N(one.BytesPerFrame)}, \"outcome\": \"{one.Outcome}\"}}"
                    + (index + 1 < levels.Count ? ",\n" : "\n"));
            }
            text.Append("  ],\n  \"retrySeconds\": [" + string.Join(", ", retries.ConvertAll(N)) + "],\n");
            text.Append($"  \"memoryMb\": {{\"allocatedAtStart\": {startMemory / (1024 * 1024)}, "
                + $"\"allocatedAtEnd\": {Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)}, "
                + $"\"reservedAtEnd\": {Profiler.GetTotalReservedMemoryLong() / (1024 * 1024)}}}\n}}\n");
            try
            {
                var folder = Path.Combine(_app.DataDirectory, "performance");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"run-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
                File.WriteAllText(path, text.ToString());
                return path;
            }
            catch (IOException)
            {
                return "";
            }
        }
    }
}
