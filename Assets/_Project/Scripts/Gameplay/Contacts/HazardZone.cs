using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Contacts
{
    /// <summary>Something that must not be touched.</summary>
    public sealed class HazardZone : ContactZone
    {
        public HazardDefinition definition;

        public override ContactReport MakeReport()
        {
            var kind = definition.outOfBounds ? ContactKind.OutOfBounds : ContactKind.Hazard;
            if (definition.blasts) kind = ContactKind.Blast;
            return new ContactReport(kind, EntityId, definition.energyDelta);
        }
    }
}
