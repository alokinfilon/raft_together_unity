using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Contacts
{
    /// <summary>Something in a level that says when the raft touches it: the colliders below it
    /// that are triggers. It records the fact and nothing else; the referee decides what it
    /// means. Silent until a run gives it an id.</summary>
    public abstract class ContactZone : MonoBehaviour
    {
        /// <summary>Unique within a run. 0 is no entity.</summary>
        public int EntityId { get; set; }
        public abstract ContactReport MakeReport();
    }
}
