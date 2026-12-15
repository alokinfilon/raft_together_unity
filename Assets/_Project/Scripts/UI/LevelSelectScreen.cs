using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The levels in order, with what is held about each.</summary>
    public sealed class LevelSelectScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.Pop;

        readonly Func<IReadOnlyList<LevelTile>> _levels;
        readonly Action<string> _play;
        readonly AppEvents _events;
        readonly RectTransform _grid;
        readonly Text _message;
        SubscriptionBag _bag;

        public LevelSelectScreen(UiContext context, Func<IReadOnlyList<LevelTile>> levels, Action<string> play,
            AppEvents events) : base(context, "LevelSelect")
        {
            _levels = levels;
            _play = play;
            _events = events;
            Ui.Picture(Root, context.Backdrop);
            Ui.Fill(Root, "Shade", new Color(0f, 0f, 0f, 0.25f), true);
            var safe = SafeAreaFit.Under(Root);

            var size = new Vector2(240f, 120f);
            var back = Ui.Button(safe, "levels.back", 48, size, () => context.Router.Remove(ScreenId.LevelSelect));
            back.SetText(Text("levels.back"));
            Ui.Pin((RectTransform)back.transform, Vector2.up, new Vector2(48f, -40f), size);
            var title = Ui.Label(safe, "Title", 64, null, TextAnchor.MiddleLeft);
            title.text = Text("levels.title");
            Ui.Pin(title.rectTransform, Vector2.up, new Vector2(320f, -40f), new Vector2(900f, 120f));
            _message = Ui.Label(safe, "Message", 48);
            _message.text = Text("levels.none");
            Ui.Stretch(_message.rectTransform);

            var view = Ui.Stretch(Ui.Node(safe, "Scroll"));
            view.offsetMin = new Vector2(48f, 24f);
            view.offsetMax = new Vector2(-48f, -190f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear; // so a drag between tiles scrolls
            _grid = Ui.Node(view, "Grid");
            _grid.anchorMin = Vector2.up;
            _grid.anchorMax = Vector2.one;
            _grid.pivot = new Vector2(0.5f, 1f);
            _grid.offsetMin = _grid.offsetMax = Vector2.zero;
            var layout = _grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(420f, 400f);
            layout.spacing = new Vector2(32f, 32f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            layout.childAlignment = TextAnchor.UpperCenter;
            _grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = _grid;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        public override bool Enter()
        {
            _bag = new SubscriptionBag();
            _bag.Add(_events.ProfileSaved.Subscribe(_ => Render()));
            Render();
            return true;
        }

        public override void Exit() => _bag?.Dispose();

        void Render()
        {
            for (var index = _grid.childCount - 1; index >= 0; index--)
            {
                var old = _grid.GetChild(index).gameObject;
                old.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(old);
            }
            var levels = _levels();
            _message.gameObject.SetActive(levels.Count == 0);
            foreach (var level in levels) Add(level);
        }

        void Add(LevelTile level)
        {
            var id = level.Id;
            var button = Ui.Button(_grid, id, 1, new Vector2(420f, 400f), () => _play(id));
            button.interactable = level.Open;
            var picture = Ui.Node(button.transform, "Picture").gameObject.AddComponent<RawImage>();
            picture.texture = level.Picture;
            picture.color = level.Open ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            picture.raycastTarget = false;
            Ui.Pin(picture.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(388f, 236f));
            var stars = new StarRow(button.transform, "Stars", 40f);
            stars.Show(level.Stars);
            Ui.Pin(stars.Root, new Vector2(0.5f, 1f), new Vector2(0f, -16f - 236f + 30f), stars.Root.sizeDelta);
            var name = Ui.Label(button.transform, "Name", 40);
            name.text = level.Name;
            Ui.Pin(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(400f, 56f));
            var status = Ui.Label(button.transform, "Status", 28);
            status.text = level.Status;
            Ui.Pin(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(20f, 24f), new Vector2(340f, 44f));
            if (!level.Completed && level.Open) return;
            // told apart by shape, not colour
            var mark = Ui.Node(button.transform, "Mark").gameObject.AddComponent<RawImage>();
            mark.texture = level.Open ? Context.MarkDone : Context.MarkLocked;
            mark.raycastTarget = false;
            Ui.Pin(mark.rectTransform, Vector2.zero, new Vector2(16f, 26f), new Vector2(40f, 40f));
        }
    }
}
