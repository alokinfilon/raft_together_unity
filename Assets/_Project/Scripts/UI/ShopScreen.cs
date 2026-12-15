using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Profile;
using Game.Gameplay.Content;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Spend coins on colours and hats, and choose what the raft and its rider wear.
    /// Everything it does goes through the shop service, which keeps the rules and the saving.</summary>
    public sealed class ShopScreen : ScreenView
    {
        public override BackBehaviour Back => BackBehaviour.Pop;

        readonly ShopService _shop;
        readonly GameCatalogue _catalogue;
        readonly RectTransform _grid;
        readonly Text _coins, _message;
        readonly List<Button> _tabs = new List<Button>();
        string _slot;

        public ShopScreen(UiContext context, ShopService shop, GameCatalogue catalogue) : base(context, "Shop")
        {
            _shop = shop;
            _catalogue = catalogue;
            Ui.Picture(Root, context.Backdrop);
            Ui.Fill(Root, "Shade", new Color(0f, 0f, 0f, 0.4f), true);
            var safe = SafeAreaFit.Under(Root);

            var size = new Vector2(240f, 120f);
            var back = Ui.Button(safe, "shop.back", 48, size, () => context.Router.Remove(ScreenId.Shop));
            back.SetText(Text("shop.back"));
            Ui.Pin((RectTransform)back.transform, Vector2.up, new Vector2(48f, -40f), size);
            var title = Ui.Label(safe, "Title", 64, null, TextAnchor.MiddleLeft);
            title.text = Text("shop.title");
            Ui.Pin(title.rectTransform, Vector2.up, new Vector2(320f, -40f), new Vector2(700f, 120f));
            _coins = Ui.Label(safe, "Coins", 48, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleRight);
            Ui.Pin(_coins.rectTransform, Vector2.one, new Vector2(-48f, -40f), new Vector2(700f, 120f));

            // one tab for each place something is worn
            var tabs = Ui.Node(safe, "Tabs");
            Ui.Pin(tabs, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(1500f, 100f));
            var row = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            foreach (var slot in shop.Slots)
            {
                var chosen = slot;
                var tab = Ui.Button(tabs, "tab." + slot, 44, new Vector2(360f, 96f), () => Open(chosen));
                tab.SetText(Text("shop.slot." + slot));
                _tabs.Add(tab);
            }

            _message = Ui.Label(safe, "Message", 40, Ui.Warning);
            Ui.Pin(_message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1500f, 64f));

            var view = Ui.Stretch(Ui.Node(safe, "Scroll"));
            view.offsetMin = new Vector2(48f, 100f);
            view.offsetMax = new Vector2(-48f, -300f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear;
            _grid = Ui.Node(view, "Grid");
            _grid.anchorMin = Vector2.up;
            _grid.anchorMax = Vector2.one;
            _grid.pivot = new Vector2(0.5f, 1f);
            _grid.offsetMin = _grid.offsetMax = Vector2.zero;
            var layout = _grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(330f, 360f);
            layout.spacing = new Vector2(28f, 28f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 5;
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
            _message.text = "";
            Open(_slot ?? (_shop.Slots.Count > 0 ? _shop.Slots[0] : ""));
            return true;
        }

        void Open(string slot)
        {
            _slot = slot;
            _coins.text = $"{Text("shop.coins")} {_shop.Coins}";
            for (var index = _grid.childCount - 1; index >= 0; index--)
            {
                var old = _grid.GetChild(index).gameObject;
                old.transform.SetParent(null, false);
                Object.Destroy(old);
            }
            for (var index = 0; index < _tabs.Count; index++)
                _tabs[index].GetComponent<Image>().color = _shop.Slots[index] == slot ? new Color(0.2f, 0.45f, 0.75f, 0.98f) : Ui.ButtonColour;
            foreach (var item in _shop.InSlot(slot)) Add(item);
        }

        void Add(ShopItem item)
        {
            var id = item.Id;
            var owned = _shop.Owns(id);
            var worn = _shop.Worn(item.Slot) == id;
            var card = Ui.Fill(_grid, id, Ui.CardColour);
            card.sprite = Art.Panel;
            card.type = Image.Type.Sliced;
            var look = _catalogue != null ? _catalogue.Cosmetic(id) : null;

            var swatch = Ui.Node(card.transform, "Swatch").gameObject.AddComponent<Image>();
            swatch.sprite = Art.Pip(true);
            swatch.raycastTarget = false;
            var colour = look == null ? Color.white : look.Hat != HatKind.None ? look.HatColour : look.Tint;
            swatch.color = look != null && look.Slot == CosmeticSlots.Hat && look.Hat == HatKind.None ? new Color(0.35f, 0.4f, 0.48f) : colour;
            Ui.Pin(swatch.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(150f, 150f));
            var name = Ui.Label(card.transform, "Name", 34);
            name.text = Text(item.NameKey);
            Ui.Pin(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(310f, 60f));
            var state = Ui.Label(card.transform, "State", 30, owned ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.85f, 0.35f));
            state.text = worn ? Text("shop.worn") : owned ? Text("shop.owned") : $"{item.Price} {Text("shop.coins")}";
            Ui.Pin(state.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(310f, 44f));

            var action = Ui.Button(card.transform, "Action", 36, new Vector2(270f, 70f), () => Press(id));
            action.SetText(worn ? Text("shop.worn") : owned ? Text("shop.wear") : Text("shop.buy"));
            action.interactable = !worn;
            Ui.Pin((RectTransform)action.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(270f, 70f));
        }

        void Press(string id)
        {
            var result = _shop.Owns(id) ? _shop.Equip(id) : _shop.Buy(id);
            _message.text = result == ShopResult.NotEnoughCoins ? Text("shop.need_coins")
                : result == ShopResult.CannotSave ? Text("shop.cannot_save")
                : result == ShopResult.Bought ? Text("shop.bought") : "";
            // buying something is wearing it: the player came here to change how they look
            if (result == ShopResult.Bought) _shop.Equip(id);
            Open(_slot);
        }
    }
}
