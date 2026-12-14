using Game.Core.App;
using Game.Core.Ports;
using Game.Core.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Title, Play, Settings, Privacy, and the marker for a save this version may not write.</summary>
    public sealed class HomeScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.ConfirmQuit;

        readonly ProfileRepository _profile;
        readonly Text _readOnly;

        public HomeScreen(UiContext context, ProfileRepository profile) : base(context, "Home")
        {
            _profile = profile;
            Ui.Picture(Root, "UI/backdrop");
            var safe = SafeAreaFit.Under(Root);
            var column = Ui.Column(safe, 900f, 32f);
            var title = Ui.Label(column, "Title", 96);
            title.text = Text("menu.title");
            Ui.Outline(title, new Color(0f, 0f, 0f, 0.6f), 3f);
            Ui.Button(column, "menu.play", 56, new Vector2(480f, 150f),
                () => context.Router.Push(ScreenId.LevelSelect)).SetText(Text("menu.play"));
            _readOnly = Ui.Label(column, "ReadOnly", 40, Ui.Warning);
            _readOnly.text = Text("home.read_only");

            var size = new Vector2(300f, 120f);
            var settings = Ui.Button(safe, "settings.title", 36, size, () => context.Router.Push(ScreenId.Settings));
            settings.SetText(Text("settings.title"));
            Ui.Pin((RectTransform)settings.transform, Vector2.zero, new Vector2(32f, 32f), size);
            var privacy = Ui.Button(safe, "privacy.title", 36, size, () => context.Router.Push(ScreenId.Privacy));
            privacy.SetText(Text("privacy.title"));
            Ui.Pin((RectTransform)privacy.transform, new Vector2(1f, 0f), new Vector2(-32f, 32f), size);
        }

        public override bool Enter()
        {
            _readOnly.gameObject.SetActive(_profile.Status == ProfileStatus.ReadOnly);
            return true;
        }
    }
}
