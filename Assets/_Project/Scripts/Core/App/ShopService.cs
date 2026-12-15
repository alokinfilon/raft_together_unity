using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;

namespace Game.Core.App
{
    /// <summary>One thing the shop sells or gives. A price of 0 means it is owned from the start.</summary>
    public sealed class ShopItem
    {
        public string Id, Slot, NameKey;
        public int Price;
    }

    public enum ShopResult { Bought, Equipped, NotEnoughCoins, AlreadyOwned, NotOwned, Unknown, CannotSave }

    /// <summary>The rules of buying and wearing: what is owned, what is worn, what a purchase does.
    /// It reads the catalogue it is given and changes progress only through the repository.</summary>
    public sealed class ShopService
    {
        readonly List<ShopItem> _items;
        readonly List<string> _slots = new List<string>();
        readonly ProfileRepository _profile;
        readonly ILog _log;

        public ShopService(IEnumerable<ShopItem> items, ProfileRepository profile, ILog log)
        {
            _items = new List<ShopItem>(items);
            _profile = profile;
            _log = log;
            foreach (var item in _items)
                if (!_slots.Contains(item.Slot)) _slots.Add(item.Slot);
        }

        /// <summary>In the order they were given.</summary>
        public IReadOnlyList<ShopItem> Items => _items;
        public IReadOnlyList<string> Slots => _slots;
        public long Coins => _profile.Current.Coins;

        public IEnumerable<ShopItem> InSlot(string slot)
        {
            foreach (var item in _items)
                if (item.Slot == slot) yield return item;
        }

        public ShopItem Find(string id) => _items.Find(item => item.Id == id);

        public bool Owns(string id)
        {
            var item = Find(id);
            return item != null && (item.Price <= 0 || _profile.Current.OwnsCosmetic(id));
        }

        /// <summary>What is worn in a slot: the choice if it is still owned, otherwise the first
        /// free item of the slot (the plain one), otherwise nothing.</summary>
        public string Worn(string slot)
        {
            var chosen = _profile.Current.SelectedCosmetic(slot);
            var item = Find(chosen);
            if (item != null && item.Slot == slot && Owns(chosen)) return chosen;
            foreach (var one in InSlot(slot))
                if (one.Price <= 0) return one.Id;
            return "";
        }

        public ShopResult Buy(string id)
        {
            var item = Find(id);
            if (item == null) return ShopResult.Unknown;
            if (Owns(id)) return ShopResult.AlreadyOwned;
            if (!_profile.CanWrite) return ShopResult.CannotSave;
            if (_profile.Current.Coins < item.Price) return ShopResult.NotEnoughCoins;
            if (!_profile.Purchase(id, item.Price)) return ShopResult.CannotSave;
            _log.Write(LogCategory.Flow, LogLevel.Info, "Bought " + id);
            return ShopResult.Bought;
        }

        public ShopResult Equip(string id)
        {
            var item = Find(id);
            if (item == null) return ShopResult.Unknown;
            if (!Owns(id)) return ShopResult.NotOwned;
            if (!_profile.CanWrite) return ShopResult.CannotSave;
            _profile.SelectCosmetic(item.Slot, id);
            _profile.Commit(CommitReason.Selection);
            return ShopResult.Equipped;
        }
    }
}
