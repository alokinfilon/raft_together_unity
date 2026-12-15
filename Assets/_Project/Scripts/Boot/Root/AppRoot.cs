using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

        public FollowCamera followCamera;
        // Everything the game shows or reads is reached from here: nothing is loaded by name.
        /// <summary>The root of all game content.</summary>
        public GameCatalogue catalogue;
        public TextAsset texts;
        /// <summary>Pictures of the screens. The placeholder stands in for a level without a picture.</summary>
        public Texture2D backdrop, markDone, markLocked, placeholderThumbnail;
        public Material particleMaterial, rippleMaterial;
        /// <summary>The commit a build was made from, written by the build script.</summary>
        public TextAsset buildStamp;
        /// <summary>The count before a paused run goes on; 0 means none.</summary>
        public float resumeCountdownSeconds = 1.5f;
        /// <summary>Between the end of a run and its result screen.</summary>
        public float resultDelaySeconds = 1.5f;

        public AppFlow Flow { get; private set; }
        public ScreenRouter Router { get; private set; }
        public ScreenPrompts Prompts { get; private set; }
        public PauseService Pause { get; private set; }
        public ProfileRepository Profile { get; private set; }
        public ISettingsStore Settings { get; private set; }
        public RunHost Host { get; private set; }
        public AudioService Audio { get; private set; }
        public AppEvents Events => _events;
        public ILog Log => _log;
        /// <summary>Where this start of the game keeps its files.</summary>
        public string DataDirectory { get; private set; }
        AudioDirector _sounds;
        public GameCatalogue Catalogue { get; private set; }
        /// <summary>What is for sale, what is owned and what is worn.</summary>
        public ShopService Shop { get; private set; }
        /// <summary>The crew that rides with the player when crew is on.</summary>
        public const int CrewMates = 3;
        /// <summary>Closes the game. Replaceable, so a test can watch it.</summary>
        public Action Quit = CloseGame;

        readonly EngineLogSink _log = new EngineLogSink();
        readonly SystemClock _clock = new SystemClock();
        AppEvents _events;
        DeviceControls _controls;
        TextTable _texts;
        LevelOrder _order;
        ProfileNotices _notices;
        SuspendHandler _suspend;
        LifecycleRelay _lifecycle;
        PlatformPolicy _policy;
        LoadingCover _cover;
        Hud _hud;
        PauseScreen _pauseScreen;
        ResultScreen _resultScreen;
        GameObject _bootError;
        bool _returnToLevels, _leftWhileLoading, _started;

        /// <summary>Everything is built here, in Start, so whatever must be set first (by the
        /// development tools and tests, through <see cref="Dev"/>) has a moment to be set.</summary>
        void Compose()
        {
            _events = new AppEvents(_log);
            Pause = new PauseService(EnginePause.Apply, _events, _log);
            var folder = Application.persistentDataPath;
#if UNITY_EDITOR || GAME_DEV
            if (!string.IsNullOrEmpty(Dev.DataFolder)) folder = Dev.DataFolder;
#endif
            Settings = new JsonSettingsStore(Path.Combine(folder, "settings.json"), _events, _log);
            DataDirectory = folder;
            ISaveStore store = new FileSaveStore(folder, _clock);
            var serializer = new JsonProfileSerializer();
#if UNITY_EDITOR || GAME_DEV
            if (Dev.WrapStore != null) store = Dev.WrapStore(store, folder, serializer);
#endif
            Profile = new ProfileRepository(store, serializer,
                new ProfileMigrator(), _clock, _events, _log);
            _texts = new TextTable(texts != null ? texts.text : "", _log);
            Catalogue = catalogue;
            Shop = new ShopService(ShopItems(), Profile, _log);
            _controls = gameObject.AddComponent<DeviceControls>();

            var entries = new List<LevelEntry>();
            if (Catalogue != null)
                foreach (var level in Catalogue.levels) entries.Add(new LevelEntry(level.id, level.alwaysOpen));
            _order = new LevelOrder(entries, Profile);

            Host = gameObject.AddComponent<RunHost>();
            Host.Catalogue = Catalogue;
            Host.Intent = _controls.Collector;
            Host.ParticleMaterial = particleMaterial;
            Host.RippleMaterial = rippleMaterial;
            Host.Follow = followCamera;
            Host.CrewSize = () => Settings.Get(SettingKeys.CrewOn) ? CrewMates : 0;
            Host.Look = WornLook;
            Host.Log = _log;
            Flow = new AppFlow(Host, Pause, _events, _order.Following, _log) { Profile = Profile };
            Flow.PresentResult = PresentResult;
            Host.OnFinished = Flow.ApplyResult;

            BuildInterface();
            Host.OnProgress = _cover.Progress;

            Audio = new AudioService(transform, _log);
            _sounds = new AudioDirector(Audio, Pause);
            // the first screen of all comes while the app is still starting, without a click
            Router.Changed = top =>
            {
                if (top != null && Flow.State != AppState.Booting) _sounds.OnScreenShown();
            };

            _suspend = new SuspendHandler(Pause, () => Flow.State == AppState.InRun, OpenPause, ReleaseInput,
                () => SaveNow(CommitReason.Suspend));
            _lifecycle = gameObject.AddComponent<LifecycleRelay>();
            _lifecycle.Handler = _suspend.Handle;

            _events.AppStateChanged.Subscribe(OnAppState);
            _events.PauseChanged.Subscribe(_ => PresentHud());
            _events.LifecycleChanged.Subscribe(OnLifecycle);
            _events.ProfileSaved.Subscribe(OnProfileSaved);
            _events.SettingsChanged.Subscribe(OnSettingsChanged);
        }

        void Start()
        {
            Compose();
#if UNITY_EDITOR || GAME_DEV
            Dev.Composed?.Invoke(this);
#endif
            StartUp();
        }

        /// <summary>Settings are optional, the profile is required: only a file that cannot be read
        /// stops the start, damaged data does not.</summary>
        void StartUp()
        {
            _bootError.SetActive(false);
            Settings.Open();
            ApplyMute();
            if (_policy == null) _policy = new PlatformPolicy(_events, Pause, Settings);
            var status = ProfileStatus.Unavailable;
            for (var attempt = 0; attempt < 3 && status == ProfileStatus.Unavailable; attempt++)
                status = Profile.Load();
            if (status == ProfileStatus.Unavailable)
            {
                _bootError.SetActive(true);
                return;
            }
            // from here on the app may be left and returned to
            _lifecycle.Events = _events;
            _started = true;
            Flow.EnterMenu();
        }

        void Update()
        {
            if (_events == null) return;
            _sounds?.Tick();
            var keys = Keyboard.current;
            // the Android back gesture arrives as Escape
            if (_started && keys != null && keys.escapeKey.wasPressedThisFrame) Back();
        }

        /// <summary>For looking at a level without the readouts and buttons over it.</summary>
        public void ToggleHud()
        {
            var canvas = _hud.GetComponentInParent<Canvas>(true);
            canvas.enabled = !canvas.enabled;
        }

        /// <summary>The system back gesture, and Escape on a computer: the top screen decides.</summary>
        public void Back()
        {
            if (Flow.State == AppState.LoadingLevel) Flow.CancelLoad();
            else if (!Router.Back()) OpenPause();
        }

        void OnApplicationQuit()
        {
            if (Profile != null) SaveNow(CommitReason.Quit);
        }

        void OnDestroy()
        {
            if (_started) SaveNow(CommitReason.Quit);
            if (Router != null) Router.Changed = null;
            _sounds?.Dispose();
            Audio?.Dispose();
            Router?.Dispose();
            _policy?.Dispose();
            Pause?.Dispose();
            _events?.Dispose();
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
                Backdrop = backdrop,
                MarkDone = markDone,
                MarkLocked = markLocked,
            };
            // the two screens of a run are made now, so neither is built in the middle of one
            _pauseScreen = new PauseScreen(context, Pause, Flow, resumeCountdownSeconds);
            _resultScreen = new ResultScreen(context, Pause, Flow);
            Router.Register(ScreenId.Home, () => new HomeScreen(context, Profile));
            Router.Register(ScreenId.LevelSelect,
                () => new LevelSelectScreen(context, Tiles, Flow.PlayLevel, _events));
            Router.Register(ScreenId.Settings, () => new SettingsScreen(context, Settings, reset, _events));
            Router.Register(ScreenId.Privacy, () => new PrivacyScreen(context));
            Router.Register(ScreenId.Shop, () => new ShopScreen(context, Shop, Catalogue));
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
            Router.ModalChanged = modal =>
            {
                if (modal) ReleaseInput();
                PresentHud();
            };

            _hud = Hud.Make(hudLayer, _texts, _controls.Collector, OpenPause);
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
            foreach (var one in Catalogue.cosmetics)
                if (one != null)
                    yield return new ShopItem { Id = one.id, Slot = one.slot, NameKey = one.nameKey, Price = one.price };
        }

        /// <summary>What the player wears now, as the raft will be dressed.</summary>
        RaftLook WornLook() => RaftLook.Of(Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Tube)),
            Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Fur)), Catalogue.Cosmetic(Shop.Worn(CosmeticSlots.Hat)));

        IReadOnlyList<LevelTile> Tiles()
        {
            var tiles = new List<LevelTile>();
            if (Catalogue == null) return tiles;
            foreach (var level in Catalogue.levels)
            {
                var record = Profile.Current.FindLevel(level.id);
                var completed = record != null && record.Completed;
                var open = _order.IsOpen(level.id);
                var status = !open ? _texts.Text("levels.locked")
                    : !completed ? _texts.Text("levels.not_done")
                    : record.BestTimeMs < 0 ? _texts.Text("levels.done")
                    : $"{_texts.Text("levels.done")}  {_texts.Text("levels.best")} "
                        + $"{(record.BestTimeMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)} {_texts.Text("levels.seconds")}";
                tiles.Add(new LevelTile
                {
                    Id = level.id,
                    Name = _texts.Text(level.nameKey),
                    Picture = level.thumbnail != null ? level.thumbnail
                        : placeholderThumbnail,
                    Status = status,
                    Completed = completed,
                    Stars = record != null ? record.Stars : 0,
                    Open = open,
                });
            }
            return tiles;
        }

        // ---- reactions ----

        void OnAppState(AppState state)
        {
            _sounds.OnAppState(state);
            PresentHud();
            if (state == AppState.InRun) ShowHud();
            else
            {
                Router.Remove(ScreenId.Pause);
                Router.Remove(ScreenId.Result);
            }
            switch (state)
            {
                case AppState.Menu:
                    _leftWhileLoading = false;
                    _cover.Show(false);
                    ShowMenu();
                    break;
                case AppState.LoadingLevel:
                case AppState.Unloading:
                    if (!_cover.IsShown) _cover.Show(true);
                    LeaveMenu();
                    break;
                case AppState.InRun:
                    _cover.Show(false);
                    // a run must not go on behind a popup, or start for a player who looked away
                    if (Prompts.IsAsking || _leftWhileLoading)
                    {
                        _leftWhileLoading = false;
                        OpenPause();
                    }
                    break;
            }
        }

        /// <summary>Under any popup already up. A run started from the level list returns to it.</summary>
        void ShowMenu()
        {
            if (_returnToLevels) Router.PushUnder(ScreenId.LevelSelect);
            Router.PushUnder(ScreenId.Home);
            if (Flow.MenuMessageKey.Length > 0) Prompts.Notice(Flow.MenuMessageKey);
            _notices.ShowDue();
        }

        void LeaveMenu()
        {
            if (Router.Holds(ScreenId.Home)) _returnToLevels = Router.Holds(ScreenId.LevelSelect);
            Router.Remove(ScreenId.Privacy);
            Router.Remove(ScreenId.Settings);
            Router.Remove(ScreenId.LevelSelect);
            Router.Remove(ScreenId.Home);
        }

        void ShowHud()
        {
            var run = Host.Current;
            _hud.ApplyLayout(Settings.Get(SettingKeys.ControlsSwapped), (float)Settings.Get(SettingKeys.ControlsScale));
            _hud.Bind(run, Profile.Current);
            run.Own(_hud.Unbind);
            _sounds.Bind(run);
            run.Own(_sounds.Unbind);
            PresentHud();
        }

        void PresentHud()
        {
            if (_hud != null) _hud.Present(Flow.State == AppState.InRun, Pause.IsPaused || Prompts.IsAsking);
        }

        void ReleaseInput() => _controls.Collector.Reset();

        /// <summary>Only a run still being played can be paused; a finished one has its own screen.
        /// Opening it twice does nothing.</summary>
        void OpenPause()
        {
            if (Flow.State != AppState.InRun || Host.Current == null) return;
            var phase = Host.Current.Phase;
            if (phase == RunPhase.Countdown || phase == RunPhase.Active || phase == RunPhase.Recovering)
                Router.PushUnder(ScreenId.Pause);
        }

        /// <summary>The result is already applied and written; the screen follows a moment later.</summary>
        void PresentResult(RunResult result)
        {
            var following = _order.Following(result.LevelId);
            var record = Profile.Current.FindLevel(result.LevelId);
            var shown = new ShownResult
            {
                Result = result,
                OfferNext = result.Outcome == RunOutcome.Won && following.Length > 0 && _order.IsOpen(following),
                BestTimeMs = record != null ? record.BestTimeMs : -1,
                Kept = Profile.Status != ProfileStatus.ReadOnly,
                Stars = result.Stars,
                NewStars = Profile.Status != ProfileStatus.ReadOnly ? Profile.LastReward.NewStars : 0,
                Coins = Profile.Status != ProfileStatus.ReadOnly ? Profile.LastReward.Coins : 0,
                TotalCoins = Profile.Current.Coins,
            };
            StartCoroutine(ShowResult(shown));
        }

        IEnumerator ShowResult(ShownResult shown)
        {
            yield return new WaitForSecondsRealtime(resultDelaySeconds);
            // not if that run is gone by now
            var run = Host.Current;
            if (Flow.State != AppState.InRun || run == null || run.Referee.Result == null
                || !run.Referee.Result.RunId.Equals(shown.Result.RunId)) yield break;
            _resultScreen.Shown = shown;
            Router.Remove(ScreenId.Pause);
            Router.PushUnder(ScreenId.Result);
        }

        /// <summary>A player who left during a load may come back before it ends: the run waits.</summary>
        void OnLifecycle(LifecycleState state)
        {
            if (state == LifecycleState.Foreground) return;
            if (Flow.State == AppState.LoadingLevel || Flow.State == AppState.Unloading) _leftWhileLoading = true;
            // a count in progress does not carry on for someone who looked away
            if (Router.Holds(ScreenId.Pause)) _pauseScreen.ShowButtons();
        }

        void OnProfileSaved(ProfileSavedInfo info)
        {
            if (!info.Success && Profile.FailedInARow == ProfileRepository.TellAfter) Prompts.Notice("save.failed");
        }

        void OnSettingsChanged(SettingChange change)
        {
            if (change.Key == SettingKeys.AudioMute.Name) ApplyMute();
        }

        void ApplyMute() => AudioListener.volume = Settings.Get(SettingKeys.AudioMute) ? 0f : 1f;

        /// <summary>Synchronous: the process may die as soon as this returns.</summary>
        void SaveNow(CommitReason reason)
        {
            Profile.Commit(reason);
            Settings.Flush();
        }
    }
}
