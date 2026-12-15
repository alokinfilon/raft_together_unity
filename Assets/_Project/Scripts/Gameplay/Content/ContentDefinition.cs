using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>The base of every authored content asset: a stable id and nothing that changes.
    /// Fields are private and read through get-only properties, and nothing outside the editor
    /// tools writes them. Rename a field only with FormerlySerializedAs; never change an id after
    /// a release.</summary>
    public abstract class ContentDefinition : ScriptableObject
    {
        [SerializeField, FormerlySerializedAs("id")] string _id;

        /// <summary>Stable, lower case, dotted or underscored. Persisted data names it.</summary>
        public string Id => _id;
    }
}
