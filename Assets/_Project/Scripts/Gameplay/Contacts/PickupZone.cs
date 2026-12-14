using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Contacts
{
    /// <summary>Something worth collecting. It never removes itself: the run does, once the
    /// referee has granted it.</summary>
    public sealed class PickupZone : ContactZone
    {
        public PickupDefinition definition;

        public override ContactReport MakeReport() =>
            new ContactReport(ContactKind.Pickup, EntityId, definition.energyDelta);

        public void Consume() => gameObject.SetActive(false);
    }
}
