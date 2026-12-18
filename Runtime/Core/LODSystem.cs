using System;
using System.Collections.Generic;
using System.Numerics;

namespace LODSim.Core
{
    public class LODSystem
    {
        public event Action<ILODSubject, LODLevel, LODLevel> LevelChanged;
        public event Action<ILODSubject, Exception> Faulted;

        private readonly LODProfile _profile;
        private readonly Random _random;

        private readonly List<LODEntry> _entries = new();
        private readonly List<LODEntry> _pending = new();
        private readonly List<LODEntry> _applyBuffer = new();
        private readonly List<ILODViewer> _viewers = new();
        private readonly HashSet<ILODViewer> _faultedViewers = new();

        private Vector3[] _viewerPositions = new Vector3[4];

        private int _viewerPositionCount;
        private double _time;
        private double _nextEvaluationTime;
        private bool _needsCompaction;

        public LODProfile Profile => _profile;
        public Action<Exception, ILODSubject> ExceptionHandler { get; set; }

        public float MinLevelTime { get; set; }

        public bool ReturnOnlineWithoutViewers { get; set; }

        public LODSystem(LODProfile profile, int randomSeed = 0)
        {
            ThrowIfNull(profile, nameof(profile));

            _profile = profile;
            _random = new(randomSeed);
        }

        public void AddViewer(ILODViewer viewer)
        {
            ThrowIfNull(viewer, nameof(viewer));

            if (!_viewers.Contains(viewer))
                _viewers.Add(viewer);
        }

        public bool RemoveViewer(ILODViewer viewer)
        {
            ThrowIfNull(viewer, nameof(viewer));

            _faultedViewers.Remove(viewer);
            return _viewers.Remove(viewer);
        }

        public LODHandle Register(ILODSubject subject)
        {
            ThrowIfNull(subject, nameof(subject));

            LODEntry entry = new(subject);
            _pending.Add(entry);

            return new(this, entry);
        }

        public void Update(float dt)
        {
            if (dt > 0f)
                _time += dt;

            bool hasViewers = _viewers.Count > 0;
            bool timeToEvaluate = _time >= _nextEvaluationTime;

            if (hasViewers)
            {
                if (timeToEvaluate || _pending.Count > 0)
                    SnapshotViewerPositions();
            }
            else
            {
                _viewerPositionCount = 0;
            }

            bool hasPositions = _viewerPositionCount > 0;
            bool evaluateAll = timeToEvaluate && (hasViewers || ReturnOnlineWithoutViewers);

            ApplyPending(hasPositions && !evaluateAll);

            if (evaluateAll)
            {
                _nextEvaluationTime = _time + _profile.EvaluationInterval;

                if (hasPositions)
                    EvaluateAll();
                else if (ReturnOnlineWithoutViewers)
                    ReturnAllOnline();
            }

            Tick();
            Compact();
        }

        internal void Unregister(LODEntry entry)
        {
            if (entry.Removed)
                return;

            entry.Removed = true;
            _needsCompaction = true;
        }

        internal bool ForceLevel(LODEntry entry, LODLevel to)
        {
            if (entry.Removed || entry.Faulted || entry.Level == to)
                return false;

            return ApplyTransition(entry, to);
        }

        private void ApplyPending(bool evaluateNew)
        {
            if (_pending.Count == 0)
                return;

            _applyBuffer.Clear();
            _applyBuffer.AddRange(_pending);
            _pending.Clear();

            for (int i = 0; i < _applyBuffer.Count; i++)
            {
                LODEntry entry = _applyBuffer[i];

                if (entry.Removed)
                    continue;

                _entries.Add(entry);

                if (evaluateNew)
                    EvaluateEntry(entry);
            }

            _applyBuffer.Clear();
        }

        private void EvaluateAll()
        {
            for (int i = 0; i < _entries.Count; i++)
                EvaluateEntry(_entries[i]);
        }

        private void ReturnAllOnline()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                LODEntry entry = _entries[i];

                if (entry.Removed || entry.Faulted || entry.Level == LODLevel.Online)
                    continue;

                ApplyTransition(entry, LODLevel.Online);
            }
        }

        private void EvaluateEntry(LODEntry entry)
        {
            if (entry.Removed || entry.Faulted || _viewerPositionCount == 0)
                return;

            if (!TryGetPosition(entry, out Vector3 position))
                return;

            LODLevel target = _profile.Evaluate(GetMinSqrDistance(position), entry.Level);

            if (target != entry.Level)
            {
                if (target == LODLevel.Offline && !DwellElapsed(entry))
                    return;

                TryTransition(entry, target);
                return;
            }

            if (entry.Level == LODLevel.Offline)
                CheckOfflineAllowed(entry);
        }

        private void CheckOfflineAllowed(LODEntry entry)
        {
            if (!DwellElapsed(entry))
                return;

            if (!TryAsk(entry, LODLevel.Offline, out bool allowed))
                return;

            if (!allowed)
                ApplyTransition(entry, LODLevel.Online);
        }

        private void TryTransition(LODEntry entry, LODLevel to)
        {
            if (!TryAsk(entry, to, out bool allowed) || !allowed)
                return;

            ApplyTransition(entry, to);
        }

        private bool ApplyTransition(LODEntry entry, LODLevel to)
        {
            if (entry.Transitioning)
                return false;

            LODLevel from = entry.Level;
            entry.Transitioning = true;

            try
            {
                entry.Subject.OnLODChanged(from, to);
            }
            catch (Exception exception)
            {
                entry.Transitioning = false;
                Fault(entry, exception, partialTransition: true);
                return false;
            }

            entry.Transitioning = false;

            entry.Level = to;
            entry.ChangedAt = _time;
            entry.LastTickTime = _time;
            entry.NextTickTime = _time + _profile.GetTickInterval(to) * (0.5 + _random.NextDouble());

            try
            {
                LevelChanged?.Invoke(entry.Subject, from, to);
            }
            catch (Exception exception)
            {
                ReportException(exception, entry.Subject);
            }

            return true;
        }

        private void Tick()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                LODEntry entry = _entries[i];

                if (entry.Removed || entry.Faulted)
                    continue;

                float interval = _profile.GetTickInterval(entry.Level);

                if (interval <= 0f || _time < entry.NextTickTime)
                    continue;

                float delta = (float)(_time - entry.LastTickTime);
                entry.LastTickTime = _time;
                entry.NextTickTime = _time + interval;

                TickEntry(entry, delta);
            }
        }

        private void Compact()
        {
            if (!_needsCompaction)
                return;

            int write = 0;

            for (int read = 0; read < _entries.Count; read++)
            {
                LODEntry entry = _entries[read];

                if (!entry.Removed)
                    _entries[write++] = entry;
            }

            _entries.RemoveRange(write, _entries.Count - write);
            _needsCompaction = false;
        }

        private bool DwellElapsed(LODEntry entry) =>
            MinLevelTime <= 0f || _time - entry.ChangedAt >= MinLevelTime;

        private bool TryGetPosition(LODEntry entry, out Vector3 position)
        {
            try
            {
                position = entry.Subject.Position;
                return true;
            }
            catch (Exception exception)
            {
                position = default;
                Fault(entry, exception, partialTransition: false);
                return false;
            }
        }

        private bool TryAsk(LODEntry entry, LODLevel to, out bool allowed)
        {
            try
            {
                allowed = entry.Subject.CanChangeLOD(to);
                return true;
            }
            catch (Exception exception)
            {
                allowed = false;
                Fault(entry, exception, partialTransition: false);
                return false;
            }
        }

        private void TickEntry(LODEntry entry, float delta)
        {
            try
            {
                entry.Subject.OnLODTick(entry.Level, delta);
            }
            catch (Exception exception)
            {
                Fault(entry, exception, partialTransition: false);
            }
        }

        private void Fault(LODEntry entry, Exception exception, bool partialTransition)
        {
            if (entry.Faulted)
                return;

            entry.Faulted = true;
            ReportException(exception, entry.Subject);

            if (partialTransition || entry.Level == LODLevel.Offline)
            {
                try
                {
                    entry.Subject.OnLODChanged(LODLevel.Offline, LODLevel.Online);
                }
                catch (Exception restoreException)
                {
                    ReportException(restoreException, entry.Subject);
                }

                entry.Level = LODLevel.Online;
                entry.ChangedAt = _time;
            }

            try
            {
                Faulted?.Invoke(entry.Subject, exception);
            }
            catch (Exception handlerException)
            {
                ReportException(handlerException, entry.Subject);
            }
        }

        private void ReportException(Exception exception, ILODSubject subject)
        {
            try
            {
                ExceptionHandler?.Invoke(exception, subject);
            }
            catch { }
        }

        private void SnapshotViewerPositions()
        {
            int count = _viewers.Count;

            if (_viewerPositions.Length < count)
                Array.Resize(ref _viewerPositions, count);

            int written = 0;

            for (int i = 0; i < count; i++)
            {
                ILODViewer viewer = _viewers[i];

                try
                {
                    _viewerPositions[written] = viewer.Position;
                    written++;

                    if (_faultedViewers.Count > 0)
                        _faultedViewers.Remove(viewer);
                }
                catch (Exception exception)
                {
                    if (_faultedViewers.Add(viewer))
                        ReportException(exception, null);
                }
            }

            _viewerPositionCount = written;
        }

        private float GetMinSqrDistance(Vector3 position)
        {
            float min = float.PositiveInfinity;

            for (int i = 0; i < _viewerPositionCount; i++)
            {
                float sqr = Vector3.DistanceSquared(position, _viewerPositions[i]);

                if (sqr < min)
                    min = sqr;
            }

            return min;
        }

        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
                throw new ArgumentNullException(paramName);
        }
    }
}