using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Systems.Persistence;

namespace Game.Tests.EditMode
{
    sealed class RecordingLog : ILog
    {
        public readonly List<string> Lines = new List<string>();
        /// <summary>Messages written at Error level. A test that expects none calls <see cref="AssertNoErrors"/>.</summary>
        public readonly List<string> Errors = new List<string>();
        public bool IsEnabled(LogCategory category, LogLevel level) => true;
        public void Write(LogCategory category, LogLevel level, string message)
        {
            Lines.Add(message);
            if (level == LogLevel.Error) Errors.Add(message);
        }
        public void AssertNoErrors() => NUnit.Framework.Assert.That(Errors, NUnit.Framework.Is.Empty, "an unexpected error was logged");
    }

    sealed class ManualClock : IClock
    {
        public double UtcNow { get; private set; } = 1000;
        public double SinceStart { get; private set; }
        public void Advance(double seconds) { UtcNow += seconds; SinceStart += seconds; }
    }

    /// <summary>Save files held in memory, with the faults a test asks for.</summary>
    sealed class MemorySaveStore : ISaveStore
    {
        public readonly Dictionary<SaveFile, byte[]> Files = new Dictionary<SaveFile, byte[]>();
        public readonly List<SaveFile> Quarantined = new List<SaveFile>();
        public int Writes;
        public bool Unreadable, Unwritable;

        public void DiscardUnfinished() { }

        public SaveReadResult Read(SaveFile file)
        {
            if (Unreadable) return new SaveReadResult(SaveReadStatus.IoError);
            return Files.TryGetValue(file, out var data)
                ? new SaveReadResult(SaveReadStatus.Ok, data)
                : new SaveReadResult(SaveReadStatus.Missing);
        }

        public bool WriteAtomic(byte[] data, Func<byte[], bool> verify)
        {
            if (Unwritable || !verify(data)) return false;
            if (Files.TryGetValue(SaveFile.Primary, out var old)) Files[SaveFile.Backup] = old;
            Files[SaveFile.Primary] = data;
            Writes++;
            return true;
        }

        public bool Quarantine(SaveFile file)
        {
            if (Files.Remove(file)) Quarantined.Add(file);
            return true;
        }

        public bool DeleteAll()
        {
            Files.Clear();
            return !Unwritable;
        }
    }

    /// <summary>The real store, stopped after a number of disk steps: what a kill leaves behind.</summary>
    sealed class KilledStore : FileSaveStore
    {
        public int StepsLeft = 99;

        public KilledStore(string folder, IClock clock) : base(folder, clock) { }

        protected override bool Put(string path, byte[] data)
        {
            if (--StepsLeft >= 0) return base.Put(path, data);
            // half a file, as when the process dies while writing
            var half = new byte[data.Length / 2];
            Array.Copy(data, half, half.Length);
            base.Put(path, half);
            return false;
        }

        protected override bool Move(string from, string to) => --StepsLeft >= 0 && base.Move(from, to);
    }
}

namespace Game.Tests.EditMode
{
    /// <summary>A consent service that answers as the test says and counts questions.</summary>
    sealed class FakeConsentService : Game.Core.Ports.IConsentService
    {
        readonly System.Collections.Generic.HashSet<Game.Core.Ports.ConsentCategory> _allowed =
            new System.Collections.Generic.HashSet<Game.Core.Ports.ConsentCategory>();
        public Game.Core.Common.EventSignal<Game.Core.Ports.ConsentCategory> Changed { get; } =
            new Game.Core.Common.EventSignal<Game.Core.Ports.ConsentCategory>("consent_changed");
        public bool IsAllowed(Game.Core.Ports.ConsentCategory category) => _allowed.Contains(category);
        public void SetAllowed(Game.Core.Ports.ConsentCategory category, bool allowed)
        {
            if (allowed ? _allowed.Add(category) : _allowed.Remove(category)) Changed.Publish(category);
        }
    }
}

namespace Game.Tests.EditMode
{
    /// <summary>Records every pulse asked of it.</summary>
    sealed class RecordingHaptics : Game.Core.Ports.IHaptics
    {
        public readonly System.Collections.Generic.List<Game.Core.Ports.HapticKind> Pulses =
            new System.Collections.Generic.List<Game.Core.Ports.HapticKind>();
        public bool Throws;

        public void Pulse(Game.Core.Ports.HapticKind kind)
        {
            if (Throws) throw new System.InvalidOperationException("no buzzer");
            Pulses.Add(kind);
        }
    }
}
