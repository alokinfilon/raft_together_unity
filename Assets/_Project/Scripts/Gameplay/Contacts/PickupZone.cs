using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Contacts
{
    /// <summary>Something worth collecting. It never removes itself: the run does, once the
    /// referee has granted it.</summary>
    public sealed class PickupZone : ContactZone
    {
        [SerializeField, FormerlySerializedAs("definition")] PickupDefinition _definition;

        public PickupDefinition Definition => _definition;

        public override ContactReport MakeReport() =>
            new ContactReport(ContactKind.Pickup, EntityId, _definition.energyDelta);

        public void Consume() => gameObject.SetActive(false);
    }
}
