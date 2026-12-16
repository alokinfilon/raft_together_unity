using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Ports;
using Game.Core.Profile;

namespace Game.DevTools
{
    /// <summary>Shows one start-up message without touching real progress: everything it reads
    /// and writes stays in memory, and the choice holds for one start only.</summary>
    public sealed class FaultingSaveStore : ISaveStore
    {
        public const string Preference = "dev_save_fault.txt";
        public const string Recovered = "recovered", Fresh = "fresh", Newer = "newer", Truncated = "truncated";
        /// <summary>Reads work, every write fails (the profile stays dirty and the previous file is intact).</summary>
        public const string WriteFails = "writefail";
        /// <summary>Both files give an input-output error.</summary>
        public const string Unreadable = "ioerror";
        public static readonly string[] All = { Recovered, Fresh, Newer, Truncated, WriteFails, Unreadable };

        readonly bool _failWrites, _unreadable;

        readonly Dictionary<SaveFile, byte[]> _files = new Dictionary<SaveFile, byte[]>();

        /// <summary>The real store is only read.</summary>
        public FaultingSaveStore(ISaveStore real, string fault, IProfileSerializer serializer)
        {
            var good = real.Read(SaveFile.Primary);
            var kept = good.Status == SaveReadStatus.Ok ? good.Data
                : serializer.Encode(1, 0.0, new PlayerProfile().Snapshot());
            var damaged = Encoding.UTF8.GetBytes("damaged");
            _failWrites = fault == WriteFails;
            _unreadable = fault == Unreadable;
            if (fault == WriteFails) _files[SaveFile.Primary] = kept;
            else if (fault == Truncated) _files[SaveFile.Primary] = kept.Take(kept.Length / 2).ToArray();
            else if (fault == Newer) _files[SaveFile.Primary] = serializer.Encode(1000, 0.0, new Dictionary<string, object>());
            else _files[SaveFile.Primary] = damaged;
            if (fault == Recovered) _files[SaveFile.Backup] = kept;
        }

        /// <summary>Asks for a fault at the next start.</summary>
        public static void Ask(string folder, string fault) =>
            File.WriteAllText(Path.Combine(folder, Preference), fault);

        /// <summary>The fault asked for, once; empty when there is none.</summary>
        public static string Take(string folder)
        {
            var path = Path.Combine(folder, Preference);
            if (!File.Exists(path)) return "";
            var wanted = File.ReadAllText(path).Trim();
            File.Delete(path);
            return System.Array.IndexOf(All, wanted) >= 0 ? wanted : "";
        }

        public void DiscardUnfinished() { }

        public SaveReadResult Read(SaveFile file) => _unreadable ? new SaveReadResult(SaveReadStatus.IoError) : _files.TryGetValue(file, out var data)
            ? new SaveReadResult(SaveReadStatus.Ok, data) : new SaveReadResult(SaveReadStatus.Missing);

        public bool WriteAtomic(byte[] data, Func<byte[], bool> verify)
        {
            if (_failWrites || !verify(data)) return false;
            if (_files.TryGetValue(SaveFile.Primary, out var old)) _files[SaveFile.Backup] = old;
            _files[SaveFile.Primary] = data;
            return true;
        }

        public bool Quarantine(SaveFile file)
        {
            _files.Remove(file);
            return true;
        }

        public bool DeleteAll()
        {
            _files.Clear();
            return true;
        }
    }
}
