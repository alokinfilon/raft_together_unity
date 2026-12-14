using Game.Core.App;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A question with Yes and No, or a message with OK. It blocks what is under it.</summary>
    public sealed class DialogScreen : ScreenView
    {
        public override ScreenLayer Layer => ScreenLayer.Popups;
        public override BackBehaviour Back => BackBehaviour.Custom;

        readonly bool _asks;
        readonly Text _message;

        public DialogScreen(UiContext context, bool asks) : base(context, asks ? "Confirm" : "Notice")
        {
            _asks = asks;
            Ui.Fill(Root, "Dim", new Color(0f, 0f, 0f, 0.7f), true);
            var card = Ui.Column(SafeAreaFit.Under(Root), 1200f, 32f);
            var back = card.gameObject.AddComponent<Image>();
            back.sprite = Art.Panel;
            back.type = Image.Type.Sliced;
            back.color = Ui.CardColour;
            card.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(48, 48, 48, 48);
            _message = Ui.Label(card, "Message", 48);
            Ui.Size(_message.gameObject, 1100f, 0f);
            if (asks)
            {
                Choice(card, "common.no", false);
                Choice(card, "common.yes", true);
            }
            else Choice(card, "common.ok", true);
        }

        void Choice(Transform parent, string key, bool answer) =>
            Ui.Button(parent, key, 48, new Vector2(400f, 150f), () => Context.Prompts.Answer(answer))
                .SetText(Text(key));

        public override bool Enter()
        {
            if (!Context.Prompts.IsAsking) return false;
            _message.text = Text(Context.Prompts.Showing);
            return true;
        }

        /// <summary>Back means No to a question, and "seen" to a message.</summary>
        public override void HandleBack() => Context.Prompts.Answer(!_asks);
    }
}
