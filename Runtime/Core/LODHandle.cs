using System;

namespace LODSim.Core
{
    public class LODHandle : IDisposable
    {
        private readonly LODSystem _system;
        private readonly LODEntry _entry;

        public ILODSubject Subject => _entry.Subject;
        public LODLevel Level => _entry.Level;
        public bool IsValid => !_entry.Removed;
        public bool IsFaulted => _entry.Faulted;

        internal LODHandle(LODSystem system, LODEntry entry)
        {
            _system = system;
            _entry = entry;
        }

        public bool ForceLevel(LODLevel level) => _system.ForceLevel(_entry, level);

        public void Dispose() => _system.Unregister(_entry);
    }

    internal class LODEntry
    {
        internal ILODSubject Subject { get; }
        internal LODLevel Level { get; set; }
        internal double LastTickTime { get; set; }
        internal double NextTickTime { get; set; }
        internal double ChangedAt { get; set; }
        internal bool Removed { get; set; }
        internal bool Faulted { get; set; }
        internal bool Transitioning { get; set; }

        internal LODEntry(ILODSubject subject)
        {
            Subject = subject;
            Level = LODLevel.Online;
            ChangedAt = double.NegativeInfinity;
        }
    }
}