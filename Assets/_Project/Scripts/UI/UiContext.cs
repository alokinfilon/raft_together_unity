using Game.Core.Ports;
using Game.Core.App;
using UnityEngine;

namespace Game.UI
{
    /// <summary>What every screen may use.</summary>
    public sealed class UiContext
    {
        public RectTransform Screens, Popups;
        public ITextSource Texts;
        public ScreenRouter Router;
        public ScreenPrompts Prompts;
        /// <summary>Pictures the screens share. Any may be empty; screens then do without.</summary>
        public Texture2D Backdrop, MarkDone, MarkLocked;
    }
}
