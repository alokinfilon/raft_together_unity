using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Run;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.DevTools
{
    /// <summary>One "dev" button (F10 on a computer) opening the tools: cheats during a run, a
    /// jump to any level, a report, and on the menu the save tools. A readout shows during a run,
    /// and what the game publishes is logged. The game stands still while the panel is open.</summary>
    public sealed class DevPanel : MonoBehaviour
    {
        const double HitEnergy = -10, PickupEnergy = 25;
        const float ReadoutSeconds = 0.25f;

        public readonly FrameMeter Frames = new FrameMeter();
        public bool IsOpen => _hold != null;
        /// <summary>What the last tool had to say.</summary>
        public string Status { get; private set; } = "";

        /// <summary>The switches behind the fault buttons; set by the hooks that wrapped the ports.</summary>
        public DevFaults Faults = new DevFaults();

        const int RecentKept = 24;
        const int ThreeFingerSeconds = 1;

        AppRoot _app;
        Transform _canvas;
        string _console = "";
        readonly string[] _recent = new string[RecentKept];
        int _recentNext, _recentCount;
        float _fingers;
        GameObject _panel;
        Text _readout;
        PauseHold _hold;
        SubscriptionBag _appBag, _runBag;
        Dictionary<string, int> _baseline;
        readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        int _entity = 1000;
        float _wait;
        bool _checkDue;

        // the root hands over once it is composed, so everything it exposes is there by now
        void Start()
        {
            _app = GetComponent<AppRoot>();
            var made = new GameObject("DevLayer", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            made.transform.SetParent(transform, false);
            var canvas = made.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = made.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _canvas = made.transform;

            var toggle = Ui.Button(_canvas, "dev", 32, new Vector2(150f, 100f), Toggle);
            toggle.SetText("dev");
            Ui.Pin((RectTransform)toggle.transform, new Vector2(0f, 1f), new Vector2(440f, -48f), new Vector2(150f, 100f));

            _readout = Ui.Label(_canvas, "Readout", 24);
            _readout.alignment = TextAnchor.UpperRight;
            _readout.raycastTarget = false;
            Ui.Pin(_readout.rectTransform, Vector2.one, new Vector2(-32f, -130f), new Vector2(360f, 320f));
            Ui.Outline(_readout, new Color(0f, 0f, 0f, 0.8f), 2f);

            _appBag = new SubscriptionBag();
            _appBag.Add(_app.Events.AppStateChanged.Subscribe(OnAppState));
            _appBag.Add(_app.Events.PauseChanged.Subscribe(value => Say("pause_changed " + value)));
            _appBag.Add(_app.Events.LifecycleChanged.Subscribe(value => Say("lifecycle_changed " + value)));
            _appBag.Add(_app.Events.ProfileSaved.Subscribe(value => Say("profile_saved " + value.Success)));
            _appBag.Add(_app.Events.SettingsChanged.Subscribe(value => Say("settings_changed " + value.Key)));
        }

        void OnDestroy()
        {
            _appBag?.Dispose();
            _runBag?.Dispose();
            _hold?.Dispose();
        }

        void Update()
        {
            if (_app == null || _app.Flow == null) return;
            Frames.Add(Time.unscaledDeltaTime);
            var keys = Keyboard.current;
            if (keys != null && keys.f10Key.wasPressedThisFrame) Toggle();
            if (ThreeFingerHold()) Toggle();
            if (_checkDue)
            {
                _checkDue = false;
                CheckListeners();
            }
            _wait -= Time.unscaledDeltaTime;
            if (_wait > 0f) return;
            _wait = ReadoutSeconds;
            _readout.text = Readout();
        }

        /// <summary>Three fingers down for a second: the gesture for a phone, where there is no key.</summary>
        bool ThreeFingerHold()
        {
            var screen = Touchscreen.current;
            var down = 0;
            if (screen != null)
                for (var index = 0; index < screen.touches.Count; index++)
                    if (screen.touches[index].press.isPressed) down++;
            if (down < 3) { _fingers = 0f; return false; }
            var before = _fingers;
            _fingers += Time.unscaledDeltaTime;
            return before < ThreeFingerSeconds && _fingers >= ThreeFingerSeconds;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Does what the button of that name does.</summary>
        public void Press(string label)
        {
            if (!IsOpen) Open();
            _actions[label]();
        }

        void Open()
        {
            _hold = _app.Pause.Acquire(PauseReason.DevTool);
            _actions.Clear();
            _readout.enabled = false; // it would lie over the buttons
            var root = Ui.Stretch(Ui.Node(_canvas, "DevPanel"));
            _panel = root.gameObject;
            Ui.Fill(root, "Back", new Color(0f, 0f, 0f, 0.8f), true);
            if (_console.Length > 0)
            {
                BuildConsole(root);
                return;
            }

            var grid = Ui.Stretch(Ui.Node(root, "Grid")).gameObject.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(48, 48, 180, 48);
            grid.cellSize = new Vector2(440f, 90f);
            grid.spacing = new Vector2(16f, 16f);
            void Add(string label, Action action)
            {
                _actions[label] = action;
                Ui.Button(grid.transform, "dev." + label, 30, grid.cellSize, action).SetText(label);
            }
            void AddFault(string label, Action turnOn) => Add(label, () =>
            {
                turnOn();
                Status = Faults.Describe();
                Say("fault: " + Faults.Describe());
                Refresh();
            });

            Add("residency", () =>
            {
                Status = ResidencyProbe.Describe();
                Say(Status);
                Refresh();
            });

            if (_app.Host.Current != null)
            {
                Add("free camera", () => InRun(run => FreeCamera.Toggle(run.View)));
                Add("cam forward", () => InRun(run => FreeCamera.Nudge(run.View, Vector3.forward)));
                Add("cam back", () => InRun(run => FreeCamera.Nudge(run.View, Vector3.back)));
                Add("cam up", () => InRun(run => FreeCamera.Nudge(run.View, Vector3.up)));
                Add("cam down", () => InRun(run => FreeCamera.Nudge(run.View, Vector3.down)));
                Add("win", () => InRun(run => run.Referee.Force(RunOutcome.Won)));
                Add("lose", () => InRun(run => run.Referee.Force(RunOutcome.Lost)));
                Add("hit", () => InRun(run => Report(run, ContactKind.Hazard, HitEnergy)));
                Add("out of bounds", () => InRun(run => Report(run, ContactKind.OutOfBounds)));
                Add("pickup", () => InRun(run => Report(run, ContactKind.Pickup, PickupEnergy)));
                Add("checkpoint", () => InRun(run => run.Referee.Report(new ContactReport(
                    ContactKind.Checkpoint, 0, 0, run.Referee.CheckpointIndex + 1))));
                Add("finish", () => InRun(run => Report(run, ContactKind.Finish)));
                Add("energy 0", () => InRun(run => run.Energy.Set(0)));
                Add("energy half", () => InRun(run => run.Energy.Set(run.Energy.Maximum / 2)));
                Add("energy full", () => InRun(run => run.Energy.Set(run.Energy.Maximum)));
                Add("state", () => Show(DevReport.State(_app)));
                Add("hide HUD", () => InRun(_ => _app.ToggleHud()));
            }
            Add("events", () => Show("Recent publications, newest last\n" + RecentEvents() + "\nListeners now\n" + _app.Events.DescribeSubscribers()
                + (_app.Host.Current != null ? "\nrun: " + _app.Host.Current.Events.SubscriberCount : "")));
            Add("log", () => Show(LastLines(30)));
            Add("low memory", () =>
            {
                _app.GetComponent<LifecycleRelay>().MemoryWarning();
                Say("low memory signalled");
                Refresh();
            });
            foreach (var level in _app.Catalogue.Levels)
            {
                var id = level.Id;
                Add("go to " + id, () => JumpTo(id));
            }
            if (_app.Flow.State == AppState.Menu)
            {
                Add("performance run", () =>
                {
                    Close();
                    gameObject.AddComponent<PerformanceRun>().Begin(_app);
                });
                Add("unlock all levels", UnlockAllLevels);
                Add("reset progress", () => { ProfileCheats.Reset(_app.Profile); Status = "progress reset"; Refresh(); });
                Add("erase progress now", () =>
                {
                    Status = _app.Profile.Reset() ? "progress erased" : "could not erase";
                    Refresh();
                });
                AddFault("load fails", () => Faults.Load = LoadFault.Fail);
                AddFault("load times out", () => Faults.Load = LoadFault.TimedOut);
                AddFault("load hangs", () => Faults.Load = LoadFault.Hang);
                AddFault("analytics throws", () => Faults.AnalyticsThrows = true);
                AddFault("analytics hangs", () => Faults.AnalyticsHangs = true);
                AddFault("crash reporter throws", () => Faults.CrashThrows = true);
                AddFault("faults off", () => Faults.Clear());
                Add("next start: consent hangs", () =>
                {
                    StageHang.Ask(_app.DataDirectory, "consent");
                    Status = "restart the game";
                    Refresh();
                });
                foreach (var fault in FaultingSaveStore.All)
                    Add("next start: " + fault, () =>
                    {
                        FaultingSaveStore.Ask(_app.DataDirectory, fault);
                        Status = "restart the game";
                        Refresh();
                    });
            }
            Add(_app.Texts != null && _app.Texts.Decorate != null ? "pseudo text off" : "pseudo text on", () =>
            {
                var file = Path.Combine(_app.DataDirectory, DevPreferences.PseudoFile);
                var on = _app.Texts.Decorate == null;
                _app.Texts.Decorate = on ? (Func<string, string>)PseudoLocale.Convert : null;
                if (on) File.WriteAllText(file, "on"); else File.Delete(file);
                Status = "pseudo text " + (on ? "on (kept for the next starts; open the screens again)" : "off");
                Refresh();
            });
            Add("clear armed faults", () =>
            {
                Faults.Clear();
                Status = DevPreferences.ClearAll(_app.DataDirectory) + " start-up fault(s) cleared";
                Refresh();
            });
            Add("write report", () =>
            {
                var path = DevReport.Write(_app, Frames);
                Status = path.Length > 0 ? Path.GetFileName(path) : "report failed";
                Refresh();
            });
            Add("close", Close);
            var armed = DevPreferences.Armed(_app.DataDirectory);
            if (armed.Count > 0) Ui.Label(grid.transform, "Armed", 24).text = "FAULTS ARMED for the next start: " + string.Join("; ", armed);
            if (Status.Length > 0) Ui.Label(grid.transform, "Status", 26).text = Status;
            // the button that opened the panel stays on top, to close it with
            _panel.transform.SetSiblingIndex(0);
        }

        void BuildConsole(RectTransform root)
        {
            var holder = Ui.Stretch(Ui.Node(root, "Console"));
            holder.offsetMin = new Vector2(48f, 170f);
            holder.offsetMax = new Vector2(-48f, -190f);
            var text = Ui.Label(holder, "ConsoleText", 24, null, TextAnchor.UpperLeft);
            Ui.Stretch(text.rectTransform);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.text = _console;
            Action back = () =>
            {
                _console = "";
                Refresh();
            };
            _actions["back"] = back;
            var button = Ui.Button(root, "dev.back", 30, new Vector2(300f, 90f), back);
            button.SetText("back");
            Ui.Pin((RectTransform)button.transform, new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(300f, 90f));
            _panel.transform.SetSiblingIndex(0);
        }

        void Show(string text)
        {
            _console = text;
            Refresh();
        }

        string RecentEvents()
        {
            var lines = new List<string>();
            var first = _recentCount < RecentKept ? 0 : _recentNext;
            for (var index = 0; index < _recentCount; index++) lines.Add(_recent[(first + index) % RecentKept]);
            return lines.Count > 0 ? string.Join("\n", lines) : "(none yet)";
        }

        string LastLines(int count)
        {
            var all = _app.RecentLog();
            return string.Join("\n", all.Skip(Math.Max(0, all.Length - count)));
        }

        /// <summary>Gives every level a recorded win through the same rule a real win goes through, so
        /// the profile owner stays the only writer.</summary>
        void UnlockAllLevels()
        {
            var ids = new List<string>();
            foreach (var level in _app.Catalogue.Levels) ids.Add(level.Id);
            ProfileCheats.UnlockAll(_app.Profile, ids);
            Status = "every level has a win";
            Refresh();
        }

        void Close()
        {
            _console = "";
            Teardown();
        }

        void Teardown()
        {
            if (_panel != null)
            {
                _panel.SetActive(false);
                Destroy(_panel);
                _panel = null;
            }
            _hold?.Dispose();
            _hold = null;
            _readout.enabled = true;
        }

        void Refresh()
        {
            Teardown();
            Open();
        }

        void InRun(Action<RunScope> action)
        {
            var run = _app.Host.Current;
            Close();
            if (run != null && !run.IsDisposed) action(run);
        }

        void Report(RunScope run, ContactKind kind, double energy = 0) =>
            run.Referee.Report(new ContactReport(kind, ++_entity, energy));

        /// <summary>Leaves any run, then starts the level. Locks do not apply: this is the
        /// development path.</summary>
        void JumpTo(string levelId)
        {
            Close();
            if (_app.Flow.State == AppState.InRun) _app.Flow.GoHome();
            _app.Flow.PlayLevel(levelId);
        }

        readonly FrameTiming[] _timings = new FrameTiming[1];

        /// <summary>Where the time goes, from the engine's frame timing; empty where the phone does not report it.</summary>
        string Timing()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) == 0) return "cpu/gpu n/a";
            return $"cpu {_timings[0].cpuFrameTime:0.0} ms, gpu {_timings[0].gpuFrameTime:0.0} ms";
        }

        string Readout()
        {
            var run = _app.Host.Current;
            if (run == null) return "";
            var intent = run.Ticker.Applied;
            var speed = run.Motor != null ? run.Motor.Velocity.magnitude : 0f;
            return $"{run.Phase}\ntick {run.Ticker.Tick}\n"
                + $"holds {string.Join(", ", _app.Pause.Reasons.Select(one => one.ToString()))}\n"
                + $"{Frames.Fps:0} fps, cap {Application.targetFrameRate}\n"
                + $"slowest {Frames.WorstMs:0} ms, run {Frames.WorstOfRunMs:0} ms\n"
                + $"p95 {Frames.P95Ms:0.0} ms, hitches {Frames.Hitches}, alloc {Frames.BytesPerFrame:0} B/frame\n"
                + $"tier {(_app.Tier != null ? _app.Tier.Level.ToString() : "n/a")}\n"
                + Timing() + "\n"
                + $"steer {intent.Steer:+0.00;-0.00} thrust {(intent.Thrust ? "ON" : "off")}\n"
                + $"speed {speed:0.0} m/s";
        }

        void OnAppState(AppState state)
        {
            Say("app_state_changed " + state);
            if (IsOpen) Close();
            _runBag?.Dispose();
            _runBag = null;
            var run = _app.Host.Current;
            if (state == AppState.InRun && run != null) Watch(run);
            // after everyone else has finished with this menu
            else if (state == AppState.Menu) _checkDue = true;
        }

        void Watch(RunScope run)
        {
            Frames.NewRun();
            _runBag = new SubscriptionBag();
            var events = run.Events;
            _runBag.Add(events.PhaseChanged.Subscribe(change => Say(run, $"phase_changed {change.From}>{change.To}")));
            _runBag.Add(events.HazardHit.Subscribe(hit => Say(run, $"hazard_hit entity {hit.EntityId}, hits {hit.HitCount}")));
            _runBag.Add(events.PickupCollected.Subscribe(info => Say(run, $"pickup_collected entity {info.EntityId}")));
            _runBag.Add(events.CheckpointReached.Subscribe(_ => Say(run, "checkpoint_reached " + run.Referee.CheckpointIndex)));
            _runBag.Add(events.RunFinished.Subscribe(result => Say(run, "run_finished " + result.Outcome)));
        }

        /// <summary>A screen or tool that forgets to stop listening shows as a number that grows.</summary>
        void CheckListeners()
        {
            var events = _app.Events;
            var now = new Dictionary<string, int>
            {
                { "app_state_changed", events.AppStateChanged.SubscriberCount },
                { "pause_changed", events.PauseChanged.SubscriberCount },
                { "lifecycle_changed", events.LifecycleChanged.SubscriberCount },
                { "profile_saved", events.ProfileSaved.SubscriberCount },
                { "settings_changed", events.SettingsChanged.SubscriberCount },
            };
            if (_baseline == null) _baseline = now;
            else
                foreach (var pair in now)
                    if (pair.Value != _baseline[pair.Key])
                        _app.Log.Write(LogCategory.Events, LogLevel.Warning,
                            $"Listeners of {pair.Key}: {_baseline[pair.Key]} at the first menu, {pair.Value} now");
        }

        void Say(RunScope run, string what) => Say($"tick {run.Ticker.Tick} {what}");

        void Say(string what)
        {
            _recent[_recentNext] = what;
            _recentNext = (_recentNext + 1) % RecentKept;
            if (_recentCount < RecentKept) _recentCount++;
            _app.Log.Write(LogCategory.Events, LogLevel.Info, what);
        }
    }
}
