using System;
using System.Collections.Generic;
using Game.Core.Ports;
using Game.Core.Profile;

namespace Game.Core.App
{
    public readonly struct LevelEntry
    {
        public readonly string Id;
        public readonly bool AlwaysOpen;
        public LevelEntry(string id, bool alwaysOpen = false) { Id = id; AlwaysOpen = alwaysOpen; }
    }

    /// <summary>Which levels may be played, and which comes next. The first is open; each
    /// following one opens when the one before is finished, unless it is always open.</summary>
    public sealed class LevelOrder
    {
        readonly IReadOnlyList<LevelEntry> _levels;
        readonly IProfileRepository _profile;

        public LevelOrder(IReadOnlyList<LevelEntry> levels, IProfileRepository profile)
        {
            _levels = levels;
            _profile = profile;
        }

        public bool IsOpen(string levelId)
        {
            var index = Index(levelId);
            if (index < 0) return false;
            if (index == 0 || _levels[index].AlwaysOpen) return true;
            // A level that was already finished stays open, even if the one before is not finished now.
            var own = _profile.Current.FindLevel(levelId);
            if (own != null && own.Completed) return true;
            var record = _profile.Current.FindLevel(_levels[index - 1].Id);
            return record != null && record.Completed;
        }

        /// <summary>True when the id is one of the levels.</summary>
        public bool Contains(string levelId) => Index(levelId) >= 0;

        /// <summary>True once any level has been finished.</summary>
        public bool AnyCompleted()
        {
            foreach (var level in _levels)
            {
                var record = _profile.Current.FindLevel(level.Id);
                if (record != null && record.Completed) return true;
            }
            return false;
        }

        /// <summary>Empty after the last.</summary>
        public string Following(string levelId)
        {
            var index = Index(levelId);
            return index >= 0 && index + 1 < _levels.Count ? _levels[index + 1].Id : "";
        }

        int Index(string levelId)
        {
            for (var index = 0; index < _levels.Count; index++)
                if (_levels[index].Id == levelId) return index;
            return -1;
        }
    }

    /// <summary>Which message is due when the menu first appears. Said once a session.</summary>
    public sealed class ProfileNotices
    {
        readonly IProfileRepository _profile;
        readonly ScreenPrompts _prompts;
        bool _given;

        public ProfileNotices(IProfileRepository profile, ScreenPrompts prompts)
        {
            _profile = profile;
            _prompts = prompts;
        }

        public void ShowDue()
        {
            if (_given) return;
            _given = true;
            switch (_profile.Status)
            {
                case ProfileStatus.RecoveredFromBackup: _prompts.Notice("save.recovered"); break;
                case ProfileStatus.StartedFresh: _prompts.Notice("save.started_fresh"); break;
                case ProfileStatus.ReadOnly: _prompts.Notice("save.newer_version"); break;
                case ProfileStatus.Healthy:
                    if (!_profile.Current.HasMilestone(Milestones.WelcomeSeen))
                        _prompts.Notice("welcome.message", () => _profile.MarkMilestone(Milestones.WelcomeSeen));
                    break;
            }
        }
    }

    /// <summary>Erasing progress takes two yes answers. A save from a newer version is never erased.</summary>
    public sealed class ResetProgressFlow
    {
        readonly IProfileRepository _profile;
        readonly ScreenPrompts _prompts;

        public ResetProgressFlow(IProfileRepository profile, ScreenPrompts prompts)
        {
            _profile = profile;
            _prompts = prompts;
        }

        public bool IsOffered => _profile.Status != ProfileStatus.ReadOnly;

        public void Start()
        {
            if (IsOffered) _prompts.Confirm("reset.first", () => _prompts.Confirm("reset.second", Erase));
        }

        void Erase()
        {
            if (!_profile.Reset()) _prompts.Notice("reset.failed");
        }
    }
}
