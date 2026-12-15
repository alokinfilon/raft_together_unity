#if UNITY_EDITOR || GAME_DEV
using System;
using Game.Core.Ports;
using Game.Core.Profile;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>What the development tools and the tests may set on one root before it composes
    /// itself. It exists only where those tools do, and belongs to the root, not to the program.</summary>
    public sealed class DevAccess
    {
        /// <summary>Where progress and settings are kept. Left empty, the device's own folder.</summary>
        public string DataFolder;
        /// <summary>Stands something in front of the save files; given the real store, its folder and
        /// the serializer in use.</summary>
        public Func<ISaveStore, string, IProfileSerializer, ISaveStore> WrapStore;
        /// <summary>Called once the root is composed, before it starts.</summary>
        public Action<AppRoot> Composed;
    }
}
#endif
