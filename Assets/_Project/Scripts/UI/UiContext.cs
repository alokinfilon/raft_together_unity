using Game.Core.App;
using UnityEngine;

namespace Game.UI
{
    /// <summary>What every screen may use.</summary>
    public sealed class UiContext
    {
        public RectTransform Screens, Popups;
        public TextTable Texts;
        public ScreenRouter Router;
        public ScreenPrompts Prompts;
    }
}
