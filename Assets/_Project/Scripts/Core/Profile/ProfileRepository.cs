using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;

namespace Game.Core.Profile
{
    /// <summary>Upgrades a saved tree by one schema version. Pure.</summary>
    public interface IProfileMigration
    {
        int FromVersion { get; }
        /// <summary>The new tree, or null when the input cannot be upgraded.</summary>
        Dictionary<string, object> Apply(Dictionary<string, object> input);
    }

    /// <summary>The ordered chain of upgrades. A released version never changes again.</summary>
    public sealed class ProfileMigrator
    {
        public const int Current = 1;

        public int CurrentVersion { get; }
        /// <summary>False when the steps do not run from 1 to CurrentVersion without a gap.</summary>
        public bool Valid { get; }

        readonly IProfileMigration[] _steps;

        public ProfileMigrator(IProfileMigration[] steps = null, int version = Current)
        {
            _steps = steps ?? new IProfileMigration[0];
            CurrentVersion = version;
            Valid = _steps.Length == version - 1;
            for (var index = 0; index < _steps.Length; index++)
                Valid = Valid && _steps[index] != null && _steps[index].FromVersion == index + 1;
        }

        /// <summary>The tree at the current version, or null when it cannot be brought there.</summary>
        public Dictionary<string, object> Migrate(Dictionary<string, object> payload, int fromVersion)
        {
            if (!Valid || fromVersion < 1 || fromVersion > CurrentVersion) return null;
            var content = Tree.Copy(payload);
            for (var index = fromVersion - 1; index < CurrentVersion - 1 && content != null; index++)
                content = _steps[index].Apply(content);
            return content;
        }
    }

    /// <summary>The only writer of progress: what to do with the files found at start, the
    /// commands that change progress, and when it is written. Writing is synchronous, so a
    /// suspend cannot lose what it asked to keep.</summary>
    public sealed class ProfileRepository : IProfileRepository
    {
        /// <summary>After this many failed writes in a row the player is told.</summary>
        public const int TellAfter = 3;

        public ProfileStatus Status { get; private set; }
        public int FailedInARow { get; private set; }
        public IReadOnlyProfile Current => _profile;
        public bool HasChanges { get; private set; }
        public bool NeedsToTellPlayer => FailedInARow == TellAfter;

        /// <summary>A choice that is not urgent waits this long for another before it is written.</summary>
        public const double DebounceSeconds = 2.0;
        double _choiceSince = -1;

        PlayerProfile _profile = new PlayerProfile();
        readonly ISaveStore _store;
        readonly IProfileSerializer _serializer;
        readonly ProfileMigrator _migrator;
        readonly IClock _clock;
        readonly AppEvents _events;
        readonly ILog _log;

        public ProfileRepository(ISaveStore store, IProfileSerializer serializer, ProfileMigrator migrator,
            IClock clock, AppEvents events, ILog log)
        {
            _store = store;
            _serializer = serializer;
            _migrator = migrator;
            _clock = clock;
            _events = events;
            _log = log;
        }

        public ProfileStatus Load()
        {
            Status = ReadFiles();
            _log.Write(LogCategory.Save, LogLevel.Info, "Profile: " + Status);
            return Status;
        }

        /// <summary>False when this run was already counted. What it paid is in LastReward.</summary>
        public bool ApplyRunResult(RunResult result)
        {
            var counted = _profile.ApplyRun(result, out var reward);
            if (counted) LastReward = reward;
            return Changed(counted);
        }

        /// <summary>What the run most recently counted paid.</summary>
        public RunReward LastReward { get; private set; }

        /// <summary>Progress can be written, so coins can be spent and choices kept.</summary>
        public bool CanWrite => Writable;

        /// <summary>Spends coins on an item and writes at once. False when it is owned, too dear, or
        /// the profile cannot be written; nothing changes then.</summary>
        public bool Purchase(string cosmeticId, long price)
        {
            if (!Writable || !_profile.Purchase(cosmeticId, price)) return false;
            HasChanges = true;
            Commit(CommitReason.Purchase);
            return true;
        }

        /// <summary>Written after <see cref="DebounceSeconds"/> of quiet, at the next run end, or at suspend or quit.</summary>
        public void SelectCosmetic(string slotId, string cosmeticId)
        {
            if (Changed(_profile.SelectCosmetic(slotId, cosmeticId)) && _choiceSince < 0) _choiceSince = _clock.SinceStart;
        }

        /// <summary>Called every frame: writes a waiting choice once it has waited long enough.</summary>
        public void FlushDue()
        {
            if (_choiceSince >= 0 && _clock.SinceStart - _choiceSince >= DebounceSeconds) Commit(CommitReason.Debounce);
        }

        public void MarkMilestone(string id)
        {
            if (Changed(_profile.MarkMilestone(id))) Commit(CommitReason.Milestone);
        }

        /// <summary>Writes if there is something to write. False when changes are not on disk.</summary>
        public bool Commit(CommitReason reason)
        {
            if (!HasChanges) { _choiceSince = -1; return true; }
            if (!Writable) return false;
            var started = _clock.SinceStart;
            var bytes = _serializer.Encode(_migrator.CurrentVersion, _clock.UtcNow, _profile.Snapshot());
            var saved = _store.WriteAtomic(bytes, read => _serializer.TryDecode(read) != null);
            if (saved)
            {
                HasChanges = false;
                FailedInARow = 0;
                _choiceSince = -1;
                _log.Write(LogCategory.Save, LogLevel.Info,
                    $"Profile saved ({reason}) in {(_clock.SinceStart - started) * 1000:0.0} ms");
            }
            else
            {
                FailedInARow++;
                _log.Failure(LogCategory.Save, "profile", $"not saved ({reason}), {FailedInARow} in a row");
            }
            _events.ProfileSaved.Publish(new ProfileSavedInfo(saved, reason));
            return saved;
        }

        /// <summary>Erases progress, the backup included.</summary>
        public bool Reset()
        {
            if (!Writable || !_store.DeleteAll()) return false;
            _profile = new PlayerProfile();
            HasChanges = true;
            return Commit(CommitReason.Reset);
        }

        bool Writable => Status == ProfileStatus.Healthy || Status == ProfileStatus.RecoveredFromBackup
            || Status == ProfileStatus.StartedFresh;

        bool Changed(bool changed)
        {
            HasChanges |= changed;
            return changed;
        }

        ProfileStatus ReadFiles()
        {
            _profile = new PlayerProfile();
            HasChanges = false;
            _store.DiscardUnfinished();

            var primary = _store.Read(SaveFile.Primary);
            if (primary.Status == SaveReadStatus.IoError) return ProfileStatus.Unavailable;
            var envelope = Decode(primary);
            if (envelope != null) return Adopt(envelope, ProfileStatus.Healthy);

            var backup = _store.Read(SaveFile.Backup);
            if (backup.Status == SaveReadStatus.IoError) return ProfileStatus.Unavailable;
            envelope = Decode(backup);
            if (envelope != null)
            {
                var adopted = Adopt(envelope, ProfileStatus.RecoveredFromBackup);
                if (adopted == ProfileStatus.ReadOnly) return adopted;
                // the damaged file leaves first, so it can never become the backup
                if (!SetAside(primary, SaveFile.Primary)) return ProfileStatus.Unavailable;
                HasChanges = true; // rewritten at the next commit point, or this is told at every start
                return adopted;
            }

            if (primary.Status == SaveReadStatus.Missing && backup.Status == SaveReadStatus.Missing)
                return ProfileStatus.Healthy; // the first start
            if (!(SetAside(primary, SaveFile.Primary) && SetAside(backup, SaveFile.Backup)))
                return ProfileStatus.Unavailable;
            _log.Failure(LogCategory.Save, "profile", "no readable save; starting fresh");
            return ProfileStatus.StartedFresh;
        }

        ProfileEnvelope Decode(SaveReadResult read) =>
            read.Status == SaveReadStatus.Ok ? _serializer.TryDecode(read.Data) : null;

        /// <summary>A save from a newer version, or one that cannot be upgraded, is left as it is.</summary>
        ProfileStatus Adopt(ProfileEnvelope envelope, ProfileStatus then)
        {
            var content = _migrator.Migrate(envelope.Payload, envelope.SchemaVersion);
            if (content == null)
            {
                _log.Failure(LogCategory.Save, "profile", $"schema {envelope.SchemaVersion} cannot be used by this version");
                return ProfileStatus.ReadOnly;
            }
            _profile = new PlayerProfile(content);
            HasChanges = envelope.SchemaVersion != _migrator.CurrentVersion;
            return then;
        }

        bool SetAside(SaveReadResult read, SaveFile file) =>
            read.Status == SaveReadStatus.Missing || _store.Quarantine(file);
    }
}
