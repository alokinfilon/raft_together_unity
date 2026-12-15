using System;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Audio mute, control layout and size, frame rate, and erasing progress.</summary>
    public sealed class SettingsScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.Pop;

        readonly ISettingsStore _settings;
        readonly ResetProgressFlow _reset;
        readonly AppEvents _events;
        readonly Switch _mute, _swap, _fps, _crew, _battery;
        readonly Text _scaleLabel, _readOnly;
        readonly Slider _scale;
        readonly GameObject _erase;
        SubscriptionBag _bag;

        public SettingsScreen(UiContext context, ISettingsStore settings, ResetProgressFlow reset,
            AppEvents events) : base(context, "Settings")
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

            var column = Ui.Column(safe, 760f, 24f);
            Ui.Label(column, "Title", 72).text = Text("settings.title");
            _mute = new Switch(column, "settings.mute", Text("settings.mute"),
                value => settings.Set(SettingKeys.AudioMute, value));
            _swap = new Switch(column, "settings.swap_controls", Text("settings.swap_controls"),
                value => settings.Set(SettingKeys.ControlsSwapped, value));
            _fps = new Switch(column, "settings.high_fps", Text("settings.high_fps"),
                value => settings.Set(SettingKeys.HighFps, value));
            _crew = new Switch(column, "settings.crew", Text("settings.crew"),
                value => settings.Set(SettingKeys.CrewOn, value));
            _battery = new Switch(column, "settings.battery_saver", Text("settings.battery_saver"),
                value => settings.Set(SettingKeys.BatterySaver, value));
            _scaleLabel = Ui.Label(column, "ScaleLabel", 40);
            _scale = MakeSlider(column);
            _scale.onValueChanged.AddListener(value =>
            {
                // in steps of five percent, so it is not written for every pixel of a drag
                var stepped = Math.Round(value * 20.0) / 20.0;
                settings.Set(SettingKeys.ControlsScale, stepped);
                ShowScale(stepped);
            });
            var erase = Ui.Button(column, "settings.reset", 42, new Vector2(480f, 120f), reset.Start);
            erase.SetText(Text("settings.reset"));
            _erase = erase.gameObject;
            _readOnly = Ui.Label(column, "ReadOnly", 36, Ui.Warning);
            _readOnly.text = Text("home.read_only");
        }

        public override bool Enter()
        {
            _mute.Show(_settings.Get(SettingKeys.AudioMute));
            _swap.Show(_settings.Get(SettingKeys.ControlsSwapped));
            _fps.Show(_settings.Get(SettingKeys.HighFps));
            _crew.Show(_settings.Get(SettingKeys.CrewOn));
            _battery.Show(_settings.Get(SettingKeys.BatterySaver));
            var scale = _settings.Get(SettingKeys.ControlsScale);
            _scale.SetValueWithoutNotify((float)scale);
            ShowScale(scale);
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

        void ShowScale(double value) =>
            _scaleLabel.text = $"{Text("settings.control_size")}: {Math.Round(value * 100.0)}%";

        static Slider MakeSlider(Transform parent)
        {
            var node = Ui.Node(parent, "ScaleSlider");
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
            slider.minValue = 0.75f;
            slider.maxValue = 1.5f;
            return slider;
        }
    }
}
