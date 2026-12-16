using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using Game.Systems.Audio;
using Game.Systems.Input;
using Game.Systems.Persistence;
using Game.Systems.Platform;
using Game.UI;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.Boot.Root
{
    /// <summary>The composition root: the only place that names concrete classes. It builds, wires
    /// and starts; decisions live in the flows.</summary>
    public sealed class AppRoot : MonoBehaviour
    {
#if UNITY_EDITOR || GAME_DEV
        /// <summary>What the development tools and tests set before this root composes itself, which
        /// it does in its Start. Not present in a release build.</summary>
        public DevAccess Dev { get; } = new DevAccess();
#endif

        // Everything the game shows or reads is reached from here: nothing is loaded by name.
        // The old public field names are kept for the scene, which still holds them.
        [SerializeField, FormerlySerializedAs("menuCamera")] Camera _menuCamera;
        [SerializeField, FormerlySerializedAs("catalogue")] GameCatalogue _catalogue;
        [SerializeField, FormerlySerializedAs("texts")] TextAsset _textAsset;
        [SerializeField, FormerlySerializedAs("inputActions")] UnityEngine.InputSystem.InputActionAsset _inputActions;
        [SerializeField, FormerlySerializedAs("backdrop")] Texture2D _backdrop;
        [SerializeField, FormerlySerializedAs("markDone")] Texture2D _markDone;
        [SerializeField, FormerlySerializedAs("markLocked")] Texture2D _markLocked;
        [SerializeField, FormerlySerializedAs("placeholderThumbnail")] Texture2D _placeholderThumbnail;
        [SerializeField, FormerlySerializedAs("particleMaterial")] Material _particleMaterial;
        [SerializeField, FormerlySerializedAs("rippleMaterial")] Material _rippleMaterial;
        [SerializeField, FormerlySerializedAs("buildStamp")] TextAsset _buildStamp;
        [SerializeField, FormerlySerializedAs("resumeCountdownSeconds")] float _resumeCountdownSeconds = 1.5f;
        [SerializeField, FormerlySerializedAs("resultDelaySeconds")] float _resultDelaySeconds = 1.5f;

        /// <summary>Shown while no play scene is, and the home of the audio listener.</summary>
        public Camera MenuCamera => _menuCamera;
        public TextAsset TextTableAsset => _textAsset;
        public UnityEngine.InputSystem.InputActionAsset InputActions => _inputActions;
        /// <summary>Pictures of the screens. The placeholder stands in for a level without a picture.</summary>
        public Texture2D Backdrop => _backdrop;
        public Texture2D MarkDone => _markDone;
        public Texture2D MarkLocked => _markLocked;
        public Texture2D PlaceholderThumbnail => _placeholderThumbnail;
        public Material ParticleMaterial => _particleMaterial;
        public Material RippleMaterial => _rippleMaterial;
        /// <summary>The commit a build was made from, written by the build script.</summary>
        public TextAsset BuildStamp => _buildStamp;
        /// <summary>The count before a paused run goes on; 0 means none.</summary>
        public float ResumeCountdownSeconds => _resumeCountdownSeconds;
        /// <summary>Between the end of a run and its result screen.</summary>
        public float ResultDelaySeconds { get => _resultDelaySeconds; set => _resultDelaySeconds = value; }

        public AppFlow Flow { get; private set; }
        public ScreenRouter Router { get; private set; }
        public ScreenPrompts Prompts { get; private set; }
        public IPauseService Pause { get; private set; }
        public IProfileRepository Profile { get; private set; }
        public ISettingsStore Settings { get; private set; }
        public RunHost Host { get; private set; }
        public AudioService Audio { get; private set; }
        /// <summary>The scenes of a run; the only caller of the scene manager.</summary>
        public ISceneFlow Scenes { get; private set; }
        public IConsentService Consent { get; private set; }
        public IAnalytics Analytics { get; private set; }
        public ICrashReporter Crash { get; private set; }
        public IRemoteConfig Remote { get; private set; }
        public IHaptics Haptics { get; private set; }
        /// <summary>How each stage of the last start went and how long it took.</summary>
        public BootReport BootReport { get; private set; }
        /// <summary>The quality tier in force; null until the platform stage has run.</summary>
        public TextTable Texts => _texts;
        /// <summary>Version and the commit it was built from, shown on the settings screen.</summary>
        public string VersionLine => Application.version + (_buildStamp != null && _buildStamp.text.Trim().Length > 0 && _buildStamp.text.Trim() != "none" ? " (" + _buildStamp.text.Trim() + ")" : "");
        public QualityTier Tier => _policy?.Tier;
        public string TierReason => _policy?.TierReason;
        public AppEvents Events => _events;
        public ILog Log => _log;
        /// <summary>The lines kept in memory, oldest first, for the development console and report.</summary>
        public string[] RecentLog() => _log.Recent();
        /// <summary>Where this start of the game keeps its files.</summary>
        public string DataDirectory { get; private set; }
        AudioDirector _sounds;
        RunHaptics _buzz;
        public GameCatalogue Catalogue { get; private set; }
        /// <summary>What is for sale, what is owned and what is worn.</summary>
        public ShopService Shop { get; private set; }
        /// <summary>The crew that rides with the player when crew is on.</summary>
        public const int CrewMates = 3;
        /// <summary>Closes the game. Replaceable, so a test can watch it.</summary>
        public Action Quit = CloseGame;

        readonly UnityLogSink _log = new UnityLogSink();
        readonly SystemClock _clock = new SystemClock();
        AppEvents _events;
        DeviceControls _controls;
        TextTable _texts;
        readonly Game.Core.Tutorial.TutorialGate _tutorialGate = new Game.Core.Tutorial.TutorialGate();
        LevelOrder _order;
        SuspendHandler _suspend;
        /// <summary>The leave-the-app work (hold, release input, commit) should fit in this.</summary>
        public const double SuspendBudgetMs = 100;
        /// <summary>Told how long each suspend took; for the measuring tools.</summary>
        public Action<double> SuspendMilliseconds;
        LifecycleRelay _lifecycle;
        PlatformPolicy _policy;
        MemoryResponder _memory;
        AppAnalyticsMapper _analyticsMapper;
        AppPresenter _presenter;
        LoadingCover _cover;
        Hud _hud;
        PauseScreen _pauseScreen;
        ResultScreen _resultScreen;
        ProfileNotices _notices;
        GameObject _bootError;
        bool _crashKeysBound;
        bool _started, _shellBuilt, _booting;
        AppScope _scope;
        BootSequence _boot;

        /// <summary>Everything is built here, in Start, so whatever must be set first (by the
        /// development tools and tests, through <see cref="Dev"/>) has a moment to be set. Building
        /// only wires objects together; anything that reads, writes or can fail is a boot stage.</summary>
        void Compose()
        {
            Diagnostics.Assign(_log);
            _scope = new AppScope(_log);
            _events = _scope.Add(new AppEvents(_log));
#if UNITY_EDITOR || GAME_DEV
            _events.Observe(new EventLogObserver(_log));
#endif
            Pause = _scope.Add(new PauseService(EnginePause.Apply, _events, _log));
            var folder = Application.persistentDataPath;
#if UNITY_EDITOR || GAME_DEV
            if (!string.IsNullOrEmpty(Dev.DataFolder)) folder = Dev.DataFolder;
#endif
            Settings = new JsonSettingsStore(Path.Combine(folder, "settings.json"), _events, _log);
            DataDirectory = folder;
            ISaveStore store = new FileSaveStore(folder, _clock);
            var serializer = new JsonProfileSerializer();
#if UNITY_EDITOR || GAME_DEV
            Dev.Folder = folder;
            Dev.Serializer = serializer;
            store = Dev.Apply(store);
#endif
            Profile = new ProfileRepository(store, serializer,
                new ProfileMigrator(), _clock, _events, _log);
            _texts = new TextTable(_textAsset != null ? _textAsset.text : "", _log);
#if UNITY_EDITOR || GAME_DEV
            if (Dev.PseudoText) _texts.Decorate = PseudoLocale.Convert;
#endif
            Catalogue = _catalogue;
            Shop = new ShopService(ShopItems(), Profile, _log);
            _controls = gameObject.AddComponent<DeviceControls>();
            _controls.Use(_inputActions, _log);
            _controls.Cancelled += () => { if (_started) Back(); };
            _controls.Collector.Tune(() => (float)Settings.Get(SettingKeys.SteerDeadZone),
                () => (float)Settings.Get(SettingKeys.SteerCurve), () => (float)Settings.Get(SettingKeys.Sensitivity));

            var entries = new List<LevelEntry>();
            if (Catalogue != null)
                foreach (var level in Catalogue.Levels) entries.Add(new LevelEntry(level.Id, level.AlwaysOpen));
            _order = new LevelOrder(entries, Profile);

            Scenes = new SceneFlow(gameObject.scene, _menuCamera, _log);
            Host = gameObject.AddComponent<RunHost>();
            Host.Catalogue = Catalogue;
            Host.Scenes = Scenes;
            Host.Intent = _controls.Collector;
            Host.ParticleMaterial = _particleMaterial;
            Host.RippleMaterial = _rippleMaterial;
            Host.CrewSize = () => Settings.Get(SettingKeys.CrewOn) ? CrewMates : 0;
            Host.Look = WornLook;
            Host.ParticleScale = () => _policy != null ? _policy.Tier.ParticleScale : 1f;
            Host.DecorationDensity = () => _policy != null ? _policy.Tier.DecorationDensity : 1f;
            Host.ReduceMotion = () => Settings != null && Settings.Get(SettingKeys.ReduceShake);
            Host.FinishShotSeconds = Mathf.Max(0f, _resultDelaySeconds * 0.9f);
            Host.Log = _log;
#if UNITY_EDITOR || GAME_DEV
            Host.RulesAdjust = rules => Dev.RulesAdjust != null ? Dev.RulesAdjust(rules) : rules;
#endif
#if UNITY_EDITOR || GAME_DEV
            Host.Observer = new EventLogObserver(_log);
#endif
#if UNITY_EDITOR || GAME_DEV
            Flow = new AppFlow(Dev.Apply<IRunHost>(Host), Pause, _events, _order.Following, _log) { Profile = Profile };
#else
            Flow = new AppFlow(Host, Pause, _events, _order.Following, _log) { Profile = Profile };
#endif
            _presenter = _scope.Add(new AppPresenter(Flow, Pause, Host, Profile, _order, _events));
            Flow.PresentResult = _presenter.PresentResult;
            Flow.CanPlay = CanPlayLevel;
            Host.OnFinished = Flow.ApplyResult;

            _lifecycle = gameObject.AddComponent<LifecycleRelay>();
            _suspend = new SuspendHandler(Pause, () => Flow.State == AppState.InRun, _presenter.OpenPause, ReleaseInput,
                () => SaveNow(CommitReason.Suspend));
            _lifecycle.Handler = state =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                _suspend.Handle(state);
                if (state != LifecycleState.Background) return;
                var ms = watch.Elapsed.TotalMilliseconds;
                _log.Write(LogCategory.Perf, ms > SuspendBudgetMs ? LogLevel.Warning : LogLevel.Info,
                    "suspend took " + ms.ToString("F1") + " ms (budget " + SuspendBudgetMs + ")");
                SuspendMilliseconds?.Invoke(ms);
            };

            _scope.Add(_events.SettingsChanged.Subscribe(OnSettingsChanged));
            // back from the background: what the settings say is put on again
            _scope.Add(_events.LifecycleChanged.Subscribe(state =>
            {
                if (state == LifecycleState.Foreground) ApplyMute();
            }));

#if UNITY_EDITOR || GAME_DEV
            _boot = new BootSequence(Dev.Hold(Stages()), _log);
#else
            _boot = new BootSequence(Stages(), _log);
#endif
#if UNITY_EDITOR || GAME_DEV
            // what was asked for before this point has been taken; asking later would do nothing
            Dev.Seal();
#endif
        }

        /// <summary>In order. Only the shell and the profile are required: without the first there is
        /// nothing to show an error on, without the second there is nothing to play with.</summary>
        IReadOnlyList<IBootStage> Stages() => new IBootStage[]
        {
            new DelegateStage("diagnostics", false, () => _log.Write(LogCategory.Boot, LogLevel.Info,
                "Starting " + Application.productName + " " + Application.version)),
            new DelegateStage("shell", true, BuildShell),
            new DelegateStage("settings", false, OpenSettings),
            new DelegateStage("platform", false, StartPlatformPolicy),
            new DelegateStage("profile", true, LoadProfile),
            new DelegateStage("consent", false, ResolveConsent, () => Consent = new ConsentService("")),
            new DelegateStage("services", false, MakeServices, MakeServices),
            new DelegateStage("crash reporter", false, StartCrashReporterAsync),
            new DelegateStage("lifecycle", false, WatchLifecycle),
        };

        /// <summary>The screens, the sound and what shows a load. Done once, however often the start
        /// is tried.</summary>
        void BuildShell()
        {
            if (_shellBuilt) return;
            BuildInterface();
            _scope.Add(Router);
            Host.OnProgress = _cover.Progress;
            Audio = _scope.Add(new AudioService(transform, _log));
            _sounds = _scope.Add(new AudioDirector(Audio, Pause));
            Haptics = new GatedHaptics(MakeBuzzer(), () => Settings == null || Settings.Get(SettingKeys.Vibration),
                () => Time.unscaledTimeAsDouble);
            _buzz = new RunHaptics(Haptics);
            // the first screen of all comes while the app is still starting, without a click
            _scope.Add(Router.ScreenChanged.Subscribe(top =>
            {
                if (top != null && Flow.State != AppState.Booting) _sounds.OnScreenShown();
            }));
            _presenter.Attach(new AppShell
            {
                Router = Router, Prompts = Prompts, Hud = _hud, Cover = _cover, PauseScreen = _pauseScreen,
                ResultScreen = _resultScreen, Notices = _notices, Sounds = _sounds, Buzz = _buzz, Settings = Settings,
                ResultDelaySeconds = _resultDelaySeconds, StartCoroutine = routine => StartCoroutine(routine),
                TutorialFor = TutorialOf, TutorialGate = _tutorialGate, Texts = _texts,
            });
            _shellBuilt = true;
        }

        Game.Gameplay.Content.TutorialDefinition TutorialOf(string levelId)
        {
            var level = Catalogue != null ? Catalogue.Level(levelId) : null;
            return level != null ? level.Tutorial : null;
        }

        /// <summary>The first level that carries a tutorial, played with its prompts again.</summary>
        void ReplayTutorial()
        {
            if (Catalogue == null || Flow.State != AppState.Menu) return;
            foreach (var level in Catalogue.Levels)
            {
                if (level.Tutorial == null || !_order.IsOpen(level.Id)) continue;
                _tutorialGate.RequestReplay(level.Tutorial.Id);
                Flow.PlayLevel(level.Id);
                return;
            }
        }

        void OpenSettings()
        {
            Settings.Open();
            ApplyMute();
            ApplyVolumes();
        }

        /// <summary>An unknown id is never played. A locked level is played only in a development build that asks for it.</summary>
        bool CanPlayLevel(string levelId)
        {
            if (!_order.Contains(levelId)) return false;
            if (_order.IsOpen(levelId)) return true;
#if UNITY_EDITOR || GAME_DEV
            return Dev.PlayAnyLevel;
#else
            return false;
#endif
        }

        void StartPlatformPolicy()
        {
            if (_policy == null) _policy = _scope.Add(new PlatformPolicy(_events, Pause, Settings, null, new AndroidPowerProbe(), _log,
                TierSource.From(Catalogue != null ? Catalogue.Tiers : null, _log),
                () => TierSource.Exceptions(Catalogue != null ? Catalogue.DeviceExceptions : null)));
        }

        /// <summary>Only a file that cannot be read stops the start, damaged data does not.</summary>
        void LoadProfile()
        {
            if (Profile.Status != ProfileStatus.NotLoaded && Profile.Status != ProfileStatus.Unavailable) return;
            var status = ProfileStatus.Unavailable;
            for (var attempt = 0; attempt < 3 && status == ProfileStatus.Unavailable; attempt++)
                status = Profile.Load();
            if (status == ProfileStatus.Unavailable) throw new IOException("The profile cannot be read");
        }

        /// <summary>What the player has allowed, before anything that could use it. Nothing allowed
        /// is the answer for a missing or unreadable record.</summary>
        void ResolveConsent() => Consent = new ConsentService(Path.Combine(DataDirectory, "consent.json"));

        /// <summary>Every adapter that leaves the device sits behind consent, or is a stand-in that
        /// does nothing. A real analytics, crash or remote-config service replaces one line here.</summary>
        void MakeServices()
        {
            if (Consent == null) Consent = new ConsentService("");
            IAnalytics vendor = new NullAnalytics();
            ICrashReporter reporter = new NullCrashReporter();
#if UNITY_EDITOR || GAME_DEV
            vendor = Dev.Apply(vendor);
            reporter = Dev.Apply(reporter);
#endif
            Analytics = new ConsentGatedAnalytics(vendor, Consent, _log);
            _analyticsMapper = _scope.Add(new AppAnalyticsMapper(_events, Analytics, () => Host.Current, () => Host.LevelId,
                () => _clock.SinceStart, name => AnalyticsCodes.Setting(Settings, name)));
            _analyticsMapper.ProfileLoaded(Profile.Status);
            Crash = new ConsentGatedCrashReporter(reporter, Consent, _log);
            _log.Reporter = Crash;
            if (!_crashKeysBound)
            {
                _crashKeysBound = true;
                _scope.Add(_events.AppStateChanged.Subscribe(state =>
                {
                    Crash.SetKey(CrashKeys.AppState, state.ToString());
                    if (state == AppState.InRun) Crash.SetKey(CrashKeys.Level, Host.LevelId ?? "");
                }));
            }
            Remote = new DefaultRemoteConfig();
            if (Host != null) Host.loadDeadlineSeconds = RemoteKeys.LoadDeadlineSeconds(Remote);
        }

        /// <summary>Starts the reporter late, behind its own consent, with a deadline. A refusal or a
        /// failure leaves the game exactly as it was.</summary>
        async Task StartCrashReporterAsync(CancellationToken token)
        {
            Crash.SetKey(CrashKeys.Build, Application.version);
            if (Tier != null) Crash.SetKey(CrashKeys.Tier, Tier.Level.ToString());
            var status = await Crash.StartAsync(token);
            _log.Write(LogCategory.Boot, LogLevel.Info, "crash reporter: " + status);
        }

        /// <summary>From here on the app may be left and returned to.</summary>
        void WatchLifecycle()
        {
            _lifecycle.Events = _events;
            if (_memory == null)
                _memory = _scope.Add(new MemoryResponder(_events, () => Flow.State, () => Host.LevelId,
                    () => Router.TrimHidden(), () => Host.Current?.Effects?.Lighten(),
                    () => Resources.UnloadUnusedAssets(), _log));
            _started = true;
        }

        void Start()
        {
            Compose();
#if UNITY_EDITOR || GAME_DEV
            Dev.Composed?.Invoke(this);
#endif
            StartUp();
        }

        /// <summary>Starts, or starts again after a required stage failed.</summary>
        void StartUp() => _ = BootAsync();

        async Task BootAsync()
        {
            if (_booting) return;
            _booting = true;
            try
            {
                if (_bootError != null) _bootError.SetActive(false);
                BootReport = await _boot.RunAsync(_scope.Token);
                if (BootReport.WasCancelled) return;
                if (!BootReport.Succeeded)
                {
                    if (_bootError != null) _bootError.SetActive(true);
                    return;
                }
                Flow.EnterMenu();
            }
            catch (Exception error)
            {
                _log.Failure(LogCategory.Boot, "start", error.ToString());
                if (_bootError != null) _bootError.SetActive(true);
            }
            finally { _booting = false; }
        }

        void Update()
        {
            if (_events == null) return;
            _sounds?.Tick();
            if (_started) Profile.FlushDue();
        }

        /// <summary>For looking at a level without the readouts and buttons over it.</summary>
        public void ToggleHud() => _presenter.ToggleHud();

        /// <summary>The system back gesture, and Escape on a computer: the top screen decides.</summary>
        public void Back()
        {
            if (Flow.State == AppState.LoadingLevel) Flow.CancelLoad();
            else if (!Router.Back()) _presenter.OpenPause();
        }

        void OnApplicationQuit()
        {
            // saved first; then what is still running is told to stop
            if (_started && Profile != null) SaveNow(CommitReason.Quit);
            _scope?.Cancel();
        }

        void OnDestroy()
        {
            Diagnostics.Assign(null);
            if (_started) SaveNow(CommitReason.Quit);
            // the run goes first (the host), then what the application held, last made first
            _scope?.Dispose();
        }

        static void CloseGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- interface ----

        void BuildInterface()
        {
            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem));
                events.transform.SetParent(transform, false);
                events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var hudLayer = Layer("HudLayer", 0);
            var screens = Layer("ScreensLayer", 10);
            var popups = Layer("PopupsLayer", 20);
            var overlay = Layer("OverlayLayer", 30);

            Router = new ScreenRouter(_log);
            Prompts = new ScreenPrompts(Router);
            _notices = new ProfileNotices(Profile, Prompts);
            var reset = new ResetProgressFlow(Profile, Prompts);
            var context = new UiContext
            {
                Screens = screens,
                Popups = popups,
                Texts = _texts,
                Router = Router,
                Prompts = Prompts,
                Backdrop = _backdrop,
                MarkDone = _markDone,
                MarkLocked = _markLocked,
            };
            // the two screens of a run are made now, so neither is built in the middle of one
            _pauseScreen = new PauseScreen(context, Pause, Flow, _resumeCountdownSeconds);
            _resultScreen = new ResultScreen(context, Pause, Flow);
            Router.Register(ScreenId.Home, () => new HomeScreen(context, Profile), true);
            Router.Register(ScreenId.LevelSelect,
                () => new LevelSelectScreen(context, Tiles, Flow.PlayLevel, _events));
            Router.Register(ScreenId.Settings, () => new SettingsScreen(context, Settings, reset, _events, ReplayTutorial, VersionLine), true);
            Router.Register(ScreenId.Privacy, () => new PrivacyScreen(context), true);
            Router.Register(ScreenId.Shop, () => new ShopScreen(context, Shop, Catalogue), true);
            Router.Register(ScreenId.Notice, () => new DialogScreen(context, false));
            Router.Register(ScreenId.Confirm, () => new DialogScreen(context, true));
            Router.Register(ScreenId.Pause, () => _pauseScreen);
            Router.Register(ScreenId.Result, () => _resultScreen);
            Router.ConfirmQuit = () => Prompts.Confirm("confirm.quit", () =>
            {
                SaveNow(CommitReason.Quit);
                Quit();
            });
            // while a popup is up the run's controls let go and stop answering
            _scope.Add(Router.ModalChanged.Subscribe(modal =>
            {
                _controls.SetRunEnabled(!modal);
                _presenter.PresentHud();
            }));

            _hud = Hud.Make(hudLayer, _texts, _controls.Collector, _presenter.OpenPause);
            _cover = new LoadingCover(overlay, _texts);
            BuildBootError(overlay);
        }

        RectTransform Layer(string called, int order)
        {
            var node = new GameObject(called, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            node.transform.SetParent(transform, false);
            var canvas = node.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = node.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return (RectTransform)node.transform;
        }

        /// <summary>Its words are written here, so it works even if the text table did not load.</summary>
        void BuildBootError(Transform parent)
        {
            var root = Ui.Stretch(Ui.Node(parent, "BootError"));
            _bootError = root.gameObject;
            Ui.Fill(root, "Back", new Color(0.07f, 0.11f, 0.16f), true);
            var column = Ui.Column(root, 1100f, 32f);
            Ui.Label(column, "Text", 56).text = "Something went wrong while starting.";
            Ui.Button(column, "common.retry", 48, new Vector2(480f, 130f), StartUp).SetText("Try again");
            _bootError.SetActive(false);
        }

        IEnumerable<ShopItem> ShopItems()
        {
            if (Catalogue == null) yield break;
            foreach (var one in Catalogue.Cosmetics)
                if (one != null)
                    yield return new ShopItem { Id = one.Id, Slot = one.Slot, NameKey = one.NameKey, Price = one.Price };
        }

        /// <summary>What the player wears now, as the raft will be dressed.</summary>
        RaftLook WornLook() => RaftLook.Of(Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Tube)),
            Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Fur)), Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Hat)));

        IReadOnlyList<LevelTile> Tiles()
        {
            var tiles = new List<LevelTile>();
            if (Catalogue == null) return tiles;
            foreach (var level in Catalogue.Levels)
            {
                var record = Profile.Current.FindLevel(level.Id);
                var completed = record != null && record.Completed;
                var open = _order.IsOpen(level.Id);
                var status = !open ? _texts.Text("levels.locked")
                    : !completed ? _texts.Text("levels.not_done")
                    : record.BestTimeMs < 0 ? _texts.Text("levels.done")
                    : $"{_texts.Text("levels.done")}  {_texts.Text("levels.best")} "
                        + $"{(record.BestTimeMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)} {_texts.Text("levels.seconds")}";
                tiles.Add(new LevelTile
                {
                    Id = level.Id,
                    Name = _texts.Text(level.NameKey),
                    Picture = level.Thumbnail != null ? level.Thumbnail
                        : _placeholderThumbnail,
                    Status = status,
                    Completed = completed,
                    Stars = record != null ? record.Stars : 0,
                    Open = open,
                });
            }
            return tiles;
        }

        void ReleaseInput() => _controls.ReleaseAll();

        void OnSettingsChanged(SettingChange change)
        {
            if (change.Key == SettingKeys.AudioMute.Name) ApplyMute();
            else if (change.Key == SettingKeys.MusicVolume.Name || change.Key == SettingKeys.SfxVolume.Name
                || change.Key == SettingKeys.UiVolume.Name) ApplyVolumes();
        }

        /// <summary>The phone's own buzzer where there is one; nothing in the editor.</summary>
        static IHaptics MakeBuzzer()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidHaptics();
#else
            return new NullHaptics();
#endif
        }

        void ApplyVolumes()
        {
            if (Audio == null || Settings == null) return;
            Audio.SetVolume(AudioBus.Music, (float)Settings.Get(SettingKeys.MusicVolume));
            Audio.SetVolume(AudioBus.Sfx, (float)Settings.Get(SettingKeys.SfxVolume));
            Audio.SetVolume(AudioBus.Ui, (float)Settings.Get(SettingKeys.UiVolume));
        }

        void ApplyMute() => AudioListener.volume = Settings.Get(SettingKeys.AudioMute) ? 0f : 1f;

        /// <summary>Synchronous: the process may die as soon as this returns.</summary>
        void SaveNow(CommitReason reason)
        {
            var at = Time.realtimeSinceStartup;
            using (SaveMarker.Auto())
            {
                Profile.Commit(reason);
                Settings.Flush();
            }
            // a save over the budget is the signal to move the write off the main thread
            var ms = (Time.realtimeSinceStartup - at) * 1000f;
            if (ms > SaveBudgetMs)
                _log.Write(LogCategory.Perf, LogLevel.Warning, "save (" + reason + ") took " + ms.ToString("F1") + " ms");
        }

        const float SaveBudgetMs = 4f;
        static readonly Unity.Profiling.ProfilerMarker SaveMarker = new Unity.Profiling.ProfilerMarker("Raft.SaveCommit");
    }
}
