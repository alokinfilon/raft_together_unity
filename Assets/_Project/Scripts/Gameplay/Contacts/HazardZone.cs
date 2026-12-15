using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Contacts
{
    /// <summary>Something that must not be touched.</summary>
    public sealed class HazardZone : ContactZone
    {
        [SerializeField, FormerlySerializedAs("definition")] HazardDefinition _definition;

        public HazardDefinition Definition => _definition;

        public override ContactReport MakeReport()
        {
            var kind = _definition.outOfBounds ? ContactKind.OutOfBounds : ContactKind.Hazard;
            if (_definition.blasts) kind = ContactKind.Blast;
            return new ContactReport(kind, EntityId, _definition.energyDelta);
        }
    }
}
