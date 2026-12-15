using Game.Core.App;
using UnityEngine;

namespace Game.UI
{
    /// <summary>The offline privacy summary. Nothing is collected, so there is nothing to switch.</summary>
    public sealed class PrivacyScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.Pop;

        public PrivacyScreen(UiContext context) : base(context, "Privacy")
        {
            Ui.Picture(Root, context.Backdrop);
            Ui.Fill(Root, "Shade", new Color(0f, 0f, 0f, 0.35f), true);
            var safe = SafeAreaFit.Under(Root);
            var size = new Vector2(280f, 120f);
            var back = Ui.Button(safe, "privacy.back", 44, size, () => context.Router.Remove(ScreenId.Privacy));
            back.SetText(Text("privacy.back"));
            Ui.Pin((RectTransform)back.transform, Vector2.up, new Vector2(48f, -48f), size);
            var column = Ui.Column(safe, 960f, 32f);
            Ui.Label(column, "Title", 72).text = Text("privacy.title");
            Ui.Label(column, "Body", 40).text = Text("privacy.body");
        }
    }
}
