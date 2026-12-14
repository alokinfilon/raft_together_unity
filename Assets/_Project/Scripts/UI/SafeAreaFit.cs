using UnityEngine;

namespace Game.UI
{
    /// <summary>Keeps a full-screen node clear of cut-outs and system bars. Backgrounds go outside it.</summary>
    public sealed class SafeAreaFit : MonoBehaviour
    {
        Rect _applied;

        void OnEnable() => Apply();
        void Update() => Apply();

        void Apply()
        {
            var safe = Screen.safeArea;
            if (safe == _applied || Screen.width <= 0 || Screen.height <= 0) return;
            _applied = safe;
            var node = (RectTransform)transform;
            node.anchorMin = new Vector2(Mathf.Clamp01(safe.xMin / Screen.width), Mathf.Clamp01(safe.yMin / Screen.height));
            node.anchorMax = new Vector2(Mathf.Clamp01(safe.xMax / Screen.width), Mathf.Clamp01(safe.yMax / Screen.height));
            node.offsetMin = node.offsetMax = Vector2.zero;
        }

        public static RectTransform Under(Transform parent)
        {
            var node = Ui.Stretch(Ui.Node(parent, "Safe"));
            node.gameObject.AddComponent<SafeAreaFit>();
            return node;
        }
    }
}
