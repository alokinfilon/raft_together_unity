using System;
using System.Linq;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Gameplay.Run;
using Game.Core.Ports;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>What is on screen during a run: pause button, energy, checkpoints, tries, coins,
    /// countdown and the touch controls. It reads and listens; it decides nothing.</summary>
    public sealed class Hud : MonoBehaviour
    {
        /// <summary>Energy at or below this share of the maximum is shown as low.</summary>
        const double LowShare = 0.25;
        const float ToastSeconds = 1.5f;
        const float GoSeconds = 0.7f;
        const float FlashSeconds = 0.4f;
        const float GuideSeconds = 5f;
        static readonly Color Gas = new Color(0.55f, 1f, 0.35f);

        ITextSource _texts;
        IControlSink _intent;
        RunScope _run;
        SubscriptionBag _bag;

        SteerPad _steer;
        HoldPad _thrust, _action;
        Button _pause;
        Image _flash, _energyFill;
        Text _energyLabel, _tries, _coins, _count, _toast, _guide;
        RectTransform _top, _pips;
        Transform _safe;
        int _digit, _coinCount;
        float _goLeft, _toastLeft, _flashLeft, _guideLeft, _pulse;
        bool _low, _finished, _inRun, _paused;

        public static Hud Make(Transform parent, ITextSource texts, IControlSink intent, Action openPause)
        {
            var root = Ui.Stretch(Ui.Node(parent, "Hud"));
            var hud = root.gameObject.AddComponent<Hud>();
            hud.Build(texts, intent, openPause);
            return hud;
        }

        void Build(ITextSource texts, IControlSink intent, Action openPause)
        {
            _texts = texts;
            _intent = intent;
            _flash = Ui.Fill(transform, "Flash", new Color(0.9f, 0.2f, 0.1f, 0.35f));
            var safe = SafeAreaFit.Under(transform);
            _safe = safe;

            _top = Ui.Node(safe, "Top");
            Ui.Pin(_top, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(440f, 190f));
            var column = _top.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandHeight = false;
            column.spacing = 4f;
            var energy = Ui.Node(_top, "Energy").gameObject.AddComponent<Image>();
            energy.color = new Color(0f, 0f, 0f, 0.4f);
            energy.raycastTarget = false;
            Ui.Size(energy.gameObject, 440f, 28f);
            _energyFill = Ui.Fill(energy.transform, "Fill", Gas);
            _energyLabel = Ui.Label(_top, "EnergyLabel", 32);
            _pips = Ui.Node(_top, "Pips");
            Ui.Size(_pips.gameObject, 0f, 40f);
            var row = _pips.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 12f;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            _tries = Ui.Label(_top, "Tries", 32);
            foreach (var label in new[] { _energyLabel, _tries }) Ui.Outline(label, new Color(0f, 0f, 0f, 0.6f), 2f);

            _coins = Ui.Label(safe, "Coins", 52, new Color(1f, 0.84f, 0.2f), TextAnchor.MiddleRight);
            Ui.Pin(_coins.rectTransform, Vector2.one, new Vector2(-48f, -48f), new Vector2(420f, 72f));
            Ui.Outline(_coins, new Color(0.25f, 0.13f, 0.02f), 4f);
            _count = Middle(safe, "Count", 140, new Vector2(0f, 110f));
            _toast = Middle(safe, "Toast", 56, new Vector2(0f, -40f));

            var size = new Vector2(360f, 150f);
            _pause = Ui.Button(safe, "hud.pause", 48, size, openPause);
            _pause.SetText(texts.Text("hud.pause"));
            Ui.Pin((RectTransform)_pause.transform, Vector2.up, new Vector2(48f, -48f), size);

            _steer = SteerPad.Make(safe, intent);
            _thrust = HoldPad.Make(safe, "Thrust", new Color(0.2f, 0.68f, 0.12f), true, 44);
            _thrust.Label.text = texts.Text("hud.thrust");
            _thrust.Held = held => _intent.Thrust("screen", held);
            _action = HoldPad.Make(safe, "Action", new Color(0.95f, 0.45f, 0.08f), false, 34);
            _action.Label.text = texts.Text("hud.action");
            _action.Held = held =>
            {
                if (held) _intent.PressAction();
            };

            _guide = Ui.Label(safe, "Guide", 32);
            _guide.text = texts.Text("hud.guide");
            Ui.Pin(_guide.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(640f, 140f));
            Ui.Outline(_guide, new Color(0f, 0f, 0f, 0.7f), 2f);
            gameObject.SetActive(false);
        }

        static Text Middle(Transform parent, string name, int size, Vector2 offset)
        {
            var label = Ui.Label(parent, name, size);
            Ui.Pin(label.rectTransform, new Vector2(0.5f, 0.5f), offset, new Vector2(700f, 180f));
            Ui.Outline(label, new Color(0f, 0f, 0f, 0.6f), 3f);
            return label;
        }

        /// <summary>Which side each control is on, and how big.</summary>
        public void ApplyLayout(bool swapped, float scale)
        {
            var s = Mathf.Clamp(scale, 0.75f, 1.5f);
            Corner((RectTransform)_steer.transform, !swapped, 400f * s, 80f, 40f);
            Corner((RectTransform)_thrust.transform, swapped, 300f * s, 120f, 90f);
            Corner((RectTransform)_action.transform, swapped, 180f * s, 120f + 300f * s + 40f, 80f);
        }

        static void Corner(RectTransform node, bool left, float size, float side, float bottom) =>
            Ui.Pin(node, new Vector2(left ? 0f : 1f, 0f), new Vector2(left ? side : -side, bottom), new Vector2(size, size));

        /// <summary>Current values first, then the changes.</summary>
        public void Bind(RunScope run, IReadOnlyProfile profile)
        {
            Unbind();
            _run = run;
            _bag = new SubscriptionBag();
            _digit = -1;
            _coinCount = 0;
            _goLeft = _toastLeft = _flashLeft = _pulse = 0f;
            _finished = false;
            _guideLeft = SuppressGuide || profile.HasMilestone(Milestones.FtueSeen) ? 0f : GuideSeconds;
            _count.gameObject.SetActive(false);
            _toast.gameObject.SetActive(false);
            _flash.gameObject.SetActive(false);
            _guide.gameObject.SetActive(_guideLeft > 0f);

            for (var index = _pips.childCount - 1; index >= 0; index--)
            {
                var old = _pips.GetChild(index).gameObject;
                old.transform.SetParent(null, false);
                Destroy(old);
            }
            for (var index = 0; index < run.Level.Checkpoints.Count; index++)
            {
                var pip = Ui.Node(_pips, "Pip").gameObject.AddComponent<Image>();
                pip.raycastTarget = false;
                Ui.Size(pip.gameObject, 36f, 36f);
            }
            Checkpoints(run.Referee.CheckpointIndex + 1);
            Energy(run.Energy.Value, run.Energy.Maximum);
            Tries(run.Referee.HitCount);
            ShowCoins();

            _bag.Add(run.Events.PickupCollected.Subscribe(_ =>
            {
                _coinCount++;
                ShowCoins();
            }));
            _bag.Add(run.Events.EnergyChanged.Subscribe(change => Energy(change.Value, change.Maximum)));
            _bag.Add(run.Events.HazardHit.Subscribe(hit =>
            {
                _flashLeft = FlashSeconds;
                Tries(hit.HitCount);
            }));
            _bag.Add(run.Events.CheckpointReached.Subscribe(info =>
            {
                Checkpoints(info.Index + 1);
                _toast.text = _texts.Text("hud.checkpoint");
                _toastLeft = ToastSeconds;
            }));
            _bag.Add(run.Events.PhaseChanged.Subscribe(change =>
            {
                if (change.To != RunPhase.Won && change.To != RunPhase.Lost) return;
                _finished = true;
                Apply();
            }));
            Apply();
        }

        /// <summary>Where a tutorial prompt goes.</summary>
        public Transform SafeRoot => _safe;

        /// <summary>Set before Bind while a tutorial is on, so the old five-second hint stays away.</summary>
        public bool SuppressGuide { get; set; }

        /// <summary>The control a tutorial step points at; null for none.</summary>
        public RectTransform ControlNode(string control)
        {
            switch (control)
            {
                case "thrust": return (RectTransform)_thrust.transform;
                case "steer": return (RectTransform)_steer.transform;
                case "energy": return _top;
                default: return null;
            }
        }

        public void Unbind()
        {
            _bag?.Dispose();
            _bag = null;
            _run = null;
        }

        /// <summary>Shown during a run; the controls answer only while it is being played.</summary>
        public void Present(bool inRun, bool paused)
        {
            _inRun = inRun;
            _paused = paused;
            gameObject.SetActive(inRun);
            Apply();
        }

        void Apply()
        {
            if (!_inRun || _paused || _finished) Release();
            _steer.gameObject.SetActive(!_finished);
            _thrust.gameObject.SetActive(!_finished);
            _action.gameObject.SetActive(!_finished);
            _pause.gameObject.SetActive(!_finished);
            _top.gameObject.SetActive(!_finished);
            _coins.gameObject.SetActive(!_finished && _coins.text.Length > 0);
            if (_finished) _guide.gameObject.SetActive(false);
        }

        void Release()
        {
            _steer.Release();
            _thrust.Release();
            _action.Release();
        }

        /// <summary>Only a level with coins counts them.</summary>
        void ShowCoins()
        {
            var any = _run.Level.Pickups.Any(one => one.Definition.Id == "pickup.coin");
            _coins.text = any ? $"{_texts.Text("hud.coins")} {_coinCount}" : "";
        }

        void Checkpoints(int passed)
        {
            for (var index = 0; index < _pips.childCount; index++)
                _pips.GetChild(index).GetComponent<Image>().sprite = Art.Pip(index < passed);
        }

        /// <summary>Out of puff and running low are said in words as well as shown.</summary>
        void Energy(double value, double maximum)
        {
            var empty = !_run.Energy.CanThrust;
            _low = empty || value <= maximum * LowShare;
            var key = empty ? "hud.energy_empty" : _low ? "hud.energy_low" : "hud.energy";
            _energyLabel.text = $"{_texts.Text(key)} {Math.Ceiling(value - 0.0001)}";
            _energyFill.rectTransform.anchorMax = new Vector2(maximum > 0 ? (float)(value / maximum) : 0f, 1f);
            if (!_low) _energyFill.color = Gas;
        }

        /// <summary>Only a level with a limit counts tries.</summary>
        void Tries(int hits)
        {
            var limit = _run.Referee.AttemptLimit;
            _tries.text = limit > 0 ? $"{_texts.Text("hud.tries_left")} {Math.Max(limit - hits, 0)}" : "";
        }

        /// <summary>Scaled time, so a pause holds every message where it is.</summary>
        void Update()
        {
            if (_run == null || _run.IsDisposed) return;
            var delta = Time.deltaTime;
            Count(delta);
            _toast.gameObject.SetActive(Spend(ref _toastLeft, delta));
            var flashing = Spend(ref _flashLeft, delta);
            _flash.gameObject.SetActive(flashing);
            if (flashing) _flash.color = new Color(0.9f, 0.2f, 0.1f, 0.35f * _flashLeft / FlashSeconds);
            _guide.gameObject.SetActive(Spend(ref _guideLeft, delta) && !_finished);
            if (!_low) return;
            _pulse += delta;
            var colour = Gas;
            colour.a = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(_pulse * 5f));
            _energyFill.color = colour;
        }

        static bool Spend(ref float left, float delta)
        {
            left = Mathf.Max(0f, left - delta);
            return left > 0f;
        }

        /// <summary>The text changes only when the number does.</summary>
        void Count(float delta)
        {
            var counting = _run.Phase == RunPhase.Preparing || _run.Phase == RunPhase.Countdown;
            var digit = counting ? (int)Math.Ceiling(_run.Referee.CountdownLeftSeconds - 0.0001) : -1;
            if (digit > 0)
            {
                if (digit != _digit)
                {
                    _count.text = digit.ToString();
                    _count.gameObject.SetActive(true);
                }
            }
            else if (_digit > 0)
            {
                _count.text = _texts.Text("hud.go");
                _goLeft = GoSeconds;
            }
            else if (_count.gameObject.activeSelf) _count.gameObject.SetActive(Spend(ref _goLeft, delta));
            _digit = digit;
        }
    }
}
