using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Common;
using Game.Core.Ports;

namespace Game.Systems.Persistence
{
    static class Disk
    {
        /// <summary>False when the file system refuses.</summary>
        public static bool Try(Action action)
        {
            try { action(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static void Put(string path, byte[] data)
        {
            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                file.Write(data, 0, data.Length);
                file.Flush(true);
            }
        }

        /// <summary>Writes beside the target and then swaps it in, so a kill leaves the old file or the new.</summary>
        public static bool Replace(string path, byte[] data) => Try(() =>
        {
            var temporary = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Put(temporary, data);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        });
    }

    /// <summary>profile.sav, profile.bak, profile.tmp and quarantine/ in one folder.</summary>
    public class FileSaveStore : ISaveStore
    {
        const int QuarantineKept = 3;

        readonly string _folder;
        readonly IClock _clock;

        public FileSaveStore(string folder, IClock clock) { _folder = folder; _clock = clock; }

        string Primary => Path.Combine(_folder, "profile.sav");
        string Backup => Path.Combine(_folder, "profile.bak");
        string Temporary => Path.Combine(_folder, "profile.tmp");
        string Aside => Path.Combine(_folder, "quarantine");
        string PathOf(SaveFile file) => file == SaveFile.Primary ? Primary : Backup;

        public void DiscardUnfinished()
        {
            if (File.Exists(Temporary)) Disk.Try(() => File.Delete(Temporary));
        }

        public SaveReadResult Read(SaveFile file)
        {
            var path = PathOf(file);
            if (!File.Exists(path)) return new SaveReadResult(SaveReadStatus.Missing);
            byte[] data = null;
            return Disk.Try(() => data = File.ReadAllBytes(path))
                ? new SaveReadResult(SaveReadStatus.Ok, data)
                : new SaveReadResult(SaveReadStatus.IoError);
        }

        public bool WriteAtomic(byte[] data, Func<byte[], bool> verify)
        {
            if (!Disk.Try(() => Directory.CreateDirectory(_folder)) || !Put(Temporary, data)) return false;
            byte[] written = null;
            if (!Disk.Try(() => written = File.ReadAllBytes(Temporary))) return false;
            if (!written.SequenceEqual(data) || !verify(written)) return false;
            // a kill between these two moves leaves the backup, which loading falls back to
            if (File.Exists(Primary) && !Move(Primary, Backup)) return false;
            return Move(Temporary, Primary);
        }

        public bool Quarantine(SaveFile file)
        {
            var path = PathOf(file);
            if (!File.Exists(path)) return true;
            var target = Path.Combine(Aside, $"profile-{(long)(_clock.UtcNow * 1000):D14}{Path.GetExtension(path)}");
            if (!Disk.Try(() => Directory.CreateDirectory(Aside)) || !Move(path, target)) return false;
            var kept = Directory.GetFiles(Aside).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            foreach (var old in kept.Take(Math.Max(0, kept.Length - QuarantineKept))) Disk.Try(() => File.Delete(old));
            return true;
        }

        public bool DeleteAll()
        {
            var paths = new List<string> { Temporary, Backup, Primary };
            if (Directory.Exists(Aside)) paths.AddRange(Directory.GetFiles(Aside));
            foreach (var path in paths)
                if (File.Exists(path) && !Disk.Try(() => File.Delete(path))) return false;
            return true;
        }

        /// <summary>The two steps that change the disk, apart so tests can stop a write between them.</summary>
        protected virtual bool Put(string path, byte[] data) => Disk.Try(() => Disk.Put(path, data));

        protected virtual bool Move(string from, string to) => Disk.Try(() =>
        {
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        });
    }

    /// <summary>Preferences in settings.json. An empty path keeps them in memory only.</summary>
    public sealed class JsonSettingsStore : ISettingsStore
    {
        readonly string _path;
        readonly AppEvents _events;
        readonly ILog _log;
        Dictionary<string, object> _values = new Dictionary<string, object>();
        bool _dirty;

        public JsonSettingsStore(string path, AppEvents events, ILog log) { _path = path; _events = events; _log = log; }

        public bool Open()
        {
            if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) return true;
            string text = null;
            Disk.Try(() => text = File.ReadAllText(_path));
            if (text != null && JsonTree.Parse(text) is Dictionary<string, object> stored)
            {
                _values = stored;
                return true;
            }
            _log.Write(LogCategory.Save, LogLevel.Warning, "Settings unreadable, defaults used");
            return false;
        }

        public T Get<T>(SettingKey<T> key) where T : IComparable<T>
        {
            _values.TryGetValue(key.Name, out var stored);
            // a whole number is read back as a long, even where a double was written
            if (typeof(T) == typeof(double) && stored is long whole) stored = (double)whole;
            return stored is T value && key.Accepts(value) ? value : key.Default;
        }

        public void Set<T>(SettingKey<T> key, T value) where T : IComparable<T>
        {
            if (!key.Accepts(value))
            {
                _log.Failure(LogCategory.Save, "settings", key.Name + " refused a value");
                return;
            }
            if (EqualityComparer<T>.Default.Equals(Get(key), value)) return;
            _values[key.Name] = value;
            _dirty = true;
            _events.SettingsChanged.Publish(new SettingChange(key.Name));
        }

        public bool Flush()
        {
            if (!_dirty || string.IsNullOrEmpty(_path)) return true;
            if (!Disk.Replace(_path, Encoding.UTF8.GetBytes(JsonTree.Write(_values))))
            {
                _log.Failure(LogCategory.Save, "settings", "not saved");
                return false;
            }
            _dirty = false;
            return true;
        }
    }

    /// <summary>What the player allowed, in consent.json. A missing, unreadable or older-policy
    /// file means everything is denied. An empty path keeps the answers in memory only.</summary>
    public sealed class ConsentService : IConsentService
    {
        /// <summary>Raise when what is asked changes; earlier answers then no longer count.</summary>
        const int PolicyVersion = 1;

        public EventSignal<ConsentCategory> Changed { get; } = new EventSignal<ConsentCategory>("consent_changed");

        readonly string _path;
        readonly HashSet<ConsentCategory> _granted = new HashSet<ConsentCategory>();

        public ConsentService(string path = "")
        {
            _path = path;
            Read();
        }

        public bool IsAllowed(ConsentCategory category) => _granted.Contains(category);

        public void SetAllowed(ConsentCategory category, bool allowed)
        {
            if (!(allowed ? _granted.Add(category) : _granted.Remove(category))) return;
            Write();
            Changed.Publish(category);
        }

        void Read()
        {
            if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) return;
            string text = null;
            Disk.Try(() => text = File.ReadAllText(_path));
            if (text == null || !(JsonTree.Parse(text) is Dictionary<string, object> data)) return;
            data.TryGetValue("policyVersion", out var policy);
            data.TryGetValue("allowed", out var allowed);
            if (!(policy is long number && number == PolicyVersion && allowed is List<object> names)) return;
            foreach (ConsentCategory category in Enum.GetValues(typeof(ConsentCategory)))
                if (names.Contains(category.ToString())) _granted.Add(category);
        }

        void Write()
        {
            if (string.IsNullOrEmpty(_path)) return;
            Disk.Replace(_path, Encoding.UTF8.GetBytes(JsonTree.Write(new Dictionary<string, object>
            {
                { "policyVersion", PolicyVersion },
                { "allowed", _granted.Select(category => category.ToString()).ToList() },
            })));
        }
    }
}
