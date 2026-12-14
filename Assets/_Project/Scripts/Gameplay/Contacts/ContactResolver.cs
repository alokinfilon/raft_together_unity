using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Content;

using UnityEngine;

namespace Game.Gameplay.Contacts
{
    /// <summary>Holds the contacts of a tick until its post step, one per thing and kind.</summary>
    public sealed class ContactResolver : IContactSink
    {
        public const int Capacity = 32;

        readonly ILog _log;
        readonly List<ContactReport> _waiting = new List<ContactReport>();
        readonly HashSet<(ContactKind, int)> _seen = new HashSet<(ContactKind, int)>();
        bool _overflowed;

        public ContactResolver(ILog log = null) => _log = log;

        public IReadOnlyList<ContactReport> Waiting => _waiting;

        public void Report(ContactReport contact)
        {
            var key = (contact.Kind, contact.EntityId);
            if (_seen.Contains(key)) return;
            if (_waiting.Count >= Capacity && !MakeRoom(contact)) return;
            _seen.Add(key);
            _waiting.Add(contact);
        }

        public void Flush(RunReferee referee)
        {
            foreach (var contact in _waiting) referee.Report(contact);
            _waiting.Clear();
            _seen.Clear();
        }

        /// <summary>Kinds that can end a run are kept when there is no room.</summary>
        static bool Decisive(ContactKind kind) => kind == ContactKind.Hazard || kind == ContactKind.OutOfBounds
            || kind == ContactKind.Blast || kind == ContactKind.Finish;

        bool MakeRoom(ContactReport contact)
        {
            if (!_overflowed) _log?.Failure(LogCategory.Physics, "contacts", $"more than {Capacity} in one tick");
            _overflowed = true;
            if (!Decisive(contact.Kind)) return false;
            for (var index = 0; index < _waiting.Count; index++)
            {
                if (Decisive(_waiting[index].Kind)) continue;
                _waiting.RemoveAt(index);
                return true;
            }
            return false;
        }
    }
}
