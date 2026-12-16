using Game.Core.App;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.UI
{
    /// <summary>One screen: its nodes and what they show.</summary>
    public abstract class ScreenView : IScreen, System.IDisposable
    {
        public virtual ScreenLayer Layer => ScreenLayer.Screens;
        public abstract BackBehaviour Back { get; }
        public RectTransform Root { get; }

        protected readonly UiContext Context;

        protected ScreenView(UiContext context, string name)
        {
            Context = context;
            Root = Ui.Stretch(Ui.Node(context.Screens, name));
            Root.gameObject.SetActive(false);
        }

        protected string Text(string key) => Context.Texts.Text(key);
        protected string Text(string key, params object[] args) => Context.Texts.Text(key, args);

        public virtual bool Enter() => true;
        public virtual void Exit() { }
        public virtual void HandleBack() { }

        public void Place(ScreenLayer layer)
        {
            var parent = layer == ScreenLayer.Popups ? Context.Popups : Context.Screens;
            if (Root.parent != parent) Root.SetParent(parent, false);
        }

        /// <summary>Takes the screen out of the scene; the router makes a new one when it is wanted.</summary>
        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        public void BringToFront() => Root.SetAsLastSibling();
        public void SetVisible(bool visible) => Root.gameObject.SetActive(visible);
    }
}
