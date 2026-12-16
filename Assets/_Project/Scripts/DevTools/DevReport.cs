using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Boot.Root;
using UnityEngine;

namespace Game.DevTools
{
    /// <summary>The facts a bug report needs, as plain text. Never carries a device identifier, the
    /// profile's contents, typed text or a file path of the player's.</summary>
    public static class DevReport
    {
        /// <summary>What the game is doing: flow state, run phase, energy, hits, holds, intent, pools.</summary>
        public static string State(AppRoot app) => Join(StateFacts(app));

        static List<(string, string)> StateFacts(AppRoot app)
        {
            var facts = new List<(string, string)> { ("app state", app.Flow.State.ToString()) };
            var run = app.Host.Current;
            if (run == null) facts.Add(("run", "none"));
            else
            {
                var intent = run.Ticker.Applied;
                facts.Add(("level", run.Level.name.Replace("(Clone)", "")));
                facts.Add(("run phase", run.Phase.ToString()));
                facts.Add(("energy", Number(run.Energy.Value)));
                facts.Add(("hits", run.Referee.HitCount.ToString()));
                facts.Add(("checkpoint", run.Referee.CheckpointIndex.ToString()));
                facts.Add(("tick", run.Ticker.Tick.ToString()));
                facts.Add(("intent", $"steer {Number(intent.Steer)} thrust {intent.Thrust} action {intent.ActionSerial}"));
                foreach (var spawner in run.Level.Spawners)
                    facts.Add(("pool " + spawner.name, $"live {spawner.Pool.Live} of {spawner.Pool.Capacity}, most {spawner.Pool.HighWater}, refused {spawner.Pool.Refusals}, recycled {spawner.Pool.Recycles}"));
            }
            var holds = string.Join(", ", app.Pause.Reasons.Select(one => one.ToString()));
            facts.Add(("pause holds", holds.Length > 0 ? holds : "none"));
            return facts;
        }

        static string Join(List<(string, string)> facts) => string.Concat(facts.Select(fact => fact.Item1 + ": " + fact.Item2 + "\n"));

        public static string Text(AppRoot app, FrameMeter frames)
        {
            var stamp = app.BuildStamp;
            var facts = new List<(string, string)>
            {
                ("build", Application.version),
                ("commit", stamp != null ? stamp.text.Trim() : "none"),
                ("variant", Application.isEditor ? "editor" : "development"),
            };
            facts.AddRange(StateFacts(app));
            facts.Add(("frame cap", Application.targetFrameRate.ToString()));
            facts.Add(("p95 ms / hitches / bytes per frame", Number(frames.P95Ms) + " / " + frames.Hitches + " / " + Number(frames.BytesPerFrame)));
            facts.Add(("tier reason", app.TierReason ?? "n/a"));
            var armed = DevPreferences.Armed(app.DataDirectory);
            facts.Add(("faults armed for next start", armed.Count > 0 ? string.Join("; ", armed) : "none"));
            facts.Add(("quality tier", app.Tier != null ? app.Tier.Level.ToString() : "not chosen"));
            facts.Add(("memory MB", (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)) + " allocated, " + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / (1024 * 1024)) + " reserved"));
            facts.Add(("listeners", app.Events.DescribeSubscribers()));
            facts.Add(("frames a second", Number(frames.Fps)));
            facts.Add(("slowest frame ms", Number(frames.WorstMs) + " now, " + Number(frames.WorstOfRunMs) + " this run"));
            return "Raft Together report\n" + Join(facts) + "log:\n" + string.Join("\n", app.RecentLog()) + "\n";
        }

        /// <summary>Where it was written, or empty when it could not be.</summary>
        public static string Write(AppRoot app, FrameMeter frames)
        {
            try
            {
                var folder = Path.Combine(app.DataDirectory, "reports");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"report-{System.DateTime.UtcNow:yyyyMMdd-HHmmss}.txt");
                File.WriteAllText(path, Text(app, frames));
                Trim(folder);
                return path;
            }
            catch (IOException)
            {
                return "";
            }
        }

        /// <summary>Only the newest reports are kept.</summary>
        public const int Kept = 10;

        static void Trim(string folder)
        {
            var files = Directory.GetFiles(folder, "report-*.txt").OrderBy(path => path).ToArray();
            for (var index = 0; index < files.Length - Kept; index++) File.Delete(files[index]);
        }

        static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
