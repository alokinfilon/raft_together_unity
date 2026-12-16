using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Sound (mute and three volumes), comfort (vibration, calmer screen), controls (swap, size,
    /// sensitivity), frame rate and crew, and erasing progress. Two columns, so everything fits at once.</summary>
    public sealed class SettingsScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.Pop;

        /// <summary>One slider with its text and the setting it writes, in steps of five percent so a drag
        /// is not written for every pixel.</summary>
        sealed class SliderRow
        {
            public Text Label;
            public Slider Slider;
            public SettingKey<double> Key;
            public string TextKey;
            public bool AsPercent;
        }

        readonly ISettingsStore _settings;
        readonly ResetProgressFlow _reset;
        readonly AppEvents _events;
        readonly Switch _mute, _swap, _fps, _crew, _battery, _vibration, _calm;
        readonly Text _readOnly;
        readonly List<SliderRow> _sliders = new List<SliderRow>();
        readonly GameObject _erase;
        SubscriptionBag _bag;

        public SettingsScreen(UiContext context, ISettingsStore settings, ResetProgressFlow reset,
            AppEvents events, Action playTutorial = null, string versionLine = "") : base(context, "Settings")
        {
            _settings = settings;
            _reset = reset;
            _events = events;
            Ui.Picture(Root, context.Backdrop);
            Ui.Fill(Root, "Shade", new Color(0f, 0f, 0f, 0.35f), true);
            var safe = SafeAreaFit.Under(Root);
            var size = new Vector2(280f, 120f);
            var back = Ui.Button(safe, "settings.back", 44, size, () => context.Router.Remove(ScreenId.Settings));
            back.SetText(Text("settings.back"));
            Ui.Pin((RectTransform)back.transform, Vector2.up, new Vector2(48f, -48f), size);
            if (!string.IsNullOrEmpty(versionLine))
            {
                var version = Ui.Label(safe, "Version", 24, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft);
                version.text = Text("settings.version", versionLine);
                Ui.Pin((RectTransform)version.transform, Vector2.zero, new Vector2(48f, 40f), new Vector2(700f, 40f));
            }

            var left = Ui.Column(safe, 760f, 10f);
            left.anchoredPosition = new Vector2(-420f, -40f);
            Ui.Label(left, "Title", 72).text = Text("settings.title");
            _mute = new Switch(left, "settings.mute", Text("settings.mute"),
                value => settings.Set(SettingKeys.AudioMute, value));
            _swap = new Switch(left, "settings.swap_controls", Text("settings.swap_controls"),
                value => settings.Set(SettingKeys.ControlsSwapped, value));
            _fps = new Switch(left, "settings.high_fps", Text("settings.high_fps"),
                value => settings.Set(SettingKeys.HighFps, value));
            _crew = new Switch(left, "settings.crew", Text("settings.crew"),
                value => settings.Set(SettingKeys.CrewOn, value));
            _battery = new Switch(left, "settings.battery_saver", Text("settings.battery_saver"),
                value => settings.Set(SettingKeys.BatterySaver, value));
            Row(left, "settings.control_size", SettingKeys.ControlsScale, true);
            var again = Ui.Button(left, "settings.tutorial", 40, new Vector2(480f, 70f), () => playTutorial?.Invoke());
            again.SetText(Text("settings.tutorial"));
            again.gameObject.SetActive(playTutorial != null);
            var erase = Ui.Button(left, "settings.reset", 40, new Vector2(480f, 80f), reset.Start);
            erase.SetText(Text("settings.reset"));
            _erase = erase.gameObject;
            _readOnly = Ui.Label(left, "ReadOnly", 36, Ui.Warning);
            _readOnly.text = Text("home.read_only");

            var right = Ui.Column(safe, 760f, 10f);
            right.anchoredPosition = new Vector2(420f, -40f);
            _vibration = new Switch(right, "settings.vibration", Text("settings.vibration"),
                value => settings.Set(SettingKeys.Vibration, value));
            _calm = new Switch(right, "settings.reduce_shake", Text("settings.reduce_shake"),
                value => settings.Set(SettingKeys.ReduceShake, value));
            Row(right, "settings.sensitivity", SettingKeys.Sensitivity, true);
            Row(right, "settings.music", SettingKeys.MusicVolume, true);
            Row(right, "settings.sfx", SettingKeys.SfxVolume, true);
            Row(right, "settings.ui_sound", SettingKeys.UiVolume, true);
        }

        void Row(Transform column, string textKey, SettingKey<double> key, bool asPercent)
        {
            var row = new SliderRow { Key = key, TextKey = textKey, AsPercent = asPercent, Label = Ui.Label(column, key.Name + ".Label", 40) };
            row.Slider = MakeSlider(column, (float)key.Minimum, (float)key.Maximum);
            row.Slider.onValueChanged.AddListener(value =>
            {
                var stepped = Math.Round(value * 20.0) / 20.0;
                _settings.Set(key, stepped);
                Show(row, stepped);
            });
            _sliders.Add(row);
        }

        void Show(SliderRow row, double value) =>
            row.Label.text = $"{Text(row.TextKey)}: {Math.Round(value * 100.0)}%";

        public override bool Enter()
        {
            _mute.Show(_settings.Get(SettingKeys.AudioMute));
            _swap.Show(_settings.Get(SettingKeys.ControlsSwapped));
            _fps.Show(_settings.Get(SettingKeys.HighFps));
            _crew.Show(_settings.Get(SettingKeys.CrewOn));
            _battery.Show(_settings.Get(SettingKeys.BatterySaver));
            _vibration.Show(_settings.Get(SettingKeys.Vibration));
            _calm.Show(_settings.Get(SettingKeys.ReduceShake));
            foreach (var row in _sliders)
            {
                var value = _settings.Get(row.Key);
                row.Slider.SetValueWithoutNotify((float)value);
                Show(row, value);
            }
            _bag = new SubscriptionBag();
            _bag.Add(_events.ProfileSaved.Subscribe(_ => ShowErase()));
            ShowErase();
            return true;
        }

        public override void Exit()
        {
            _bag?.Dispose();
            _settings.Flush();
        }

        void ShowErase()
        {
            _erase.SetActive(_reset.IsOffered);
            _readOnly.gameObject.SetActive(!_reset.IsOffered);
        }

        static Slider MakeSlider(Transform parent, float minimum, float maximum)
        {
            var node = Ui.Node(parent, "Slider");
            Ui.Size(node.gameObject, 760f, 72f);
            node.gameObject.AddComponent<Image>().color = Color.clear; // the whole row answers
            var track = Ui.Fill(node, "Track", new Color(0.3f, 0.35f, 0.42f));
            track.rectTransform.offsetMin = new Vector2(28f, 28f);
            track.rectTransform.offsetMax = new Vector2(-28f, -28f);
            var area = Ui.Stretch(Ui.Node(node, "HandleArea"));
            area.offsetMin = new Vector2(28f, 0f);
            area.offsetMax = new Vector2(-28f, 0f);
            var handle = Ui.Node(area, "Handle").gameObject.AddComponent<Image>();
            handle.sprite = Art.Pip(true);
            handle.rectTransform.sizeDelta = new Vector2(56f, -16f);
            var slider = node.gameObject.AddComponent<Slider>();
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = minimum;
            slider.maxValue = maximum;
            return slider;
        }
    }
}
