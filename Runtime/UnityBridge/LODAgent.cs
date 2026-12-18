using System;
using System.Collections.Generic;
using LODSim.Core;
using UnityEngine;

namespace LODSim.UnityBridge
{
    public class LODAgent : MonoBehaviour, ILODSubject
    {
        private LODSystem _system;
        private LODHandle _handle;

        private ILODSimulated _simulated;
        private readonly List<ILODAware> _aware = new();

        public LODLevel CurrentLevel { get; private set; } = LODLevel.Online;

        System.Numerics.Vector3 ILODSubject.Position => _simulated.Position.ToLOD();

        public void Initialize(LODSystem system)
        {
            if (system == null)
                throw new ArgumentNullException(nameof(system));

            if (ReferenceEquals(_system, system))
                return;

            Unregister();
            _system = system;

            if (isActiveAndEnabled)
                TryRegister();
        }

        public bool ForceLevel(LODLevel level)
        {
            if (_simulated == null)
                return false;

            if (_handle != null)
                return _handle.ForceLevel(level);

            if (level == CurrentLevel)
                return false;

            OnLODChanged(CurrentLevel, level);
            return true;
        }

        public void Attach(ILODAware aware)
        {
            if (aware == null || ReferenceEquals(aware, _simulated) || _aware.Contains(aware))
                return;

            _aware.Add(aware);

            if (CurrentLevel != LODLevel.Online)
                NotifySafe(aware, LODLevel.Online, CurrentLevel);
        }

        public void Detach(ILODAware aware)
        {
            if (aware == null || !_aware.Remove(aware))
                return;

            if (CurrentLevel != LODLevel.Online)
                NotifySafe(aware, CurrentLevel, LODLevel.Online);
        }

        public void RefreshAware()
        {
            ILODAware[] found = GetComponentsInChildren<ILODAware>(true);
            List<ILODAware> previous = new(_aware);

            _aware.Clear();

            for (int i = 0; i < found.Length; i++)
            {
                ILODAware component = found[i];

                if (ReferenceEquals(component, _simulated))
                    continue;

                _aware.Add(component);

                if (CurrentLevel != LODLevel.Online && !previous.Contains(component))
                    NotifySafe(component, LODLevel.Online, CurrentLevel);
            }
        }

        private void Awake()
        {
            ILODSimulated[] owners = GetComponentsInChildren<ILODSimulated>(true);

            if (owners.Length != 1)
            {
                Debug.LogError($"{nameof(LODAgent)} requires exactly one {nameof(ILODSimulated)} on the unit, found {owners.Length}.", this);
                enabled = false;
                return;
            }

            _simulated = owners[0];

            ILODAware[] all = GetComponentsInChildren<ILODAware>(true);

            _aware.Clear();

            for (int i = 0; i < all.Length; i++)
            {
                if (!ReferenceEquals(all[i], _simulated))
                    _aware.Add(all[i]);
            }
        }

        private void OnEnable() => TryRegister();

        private void OnDisable() => Unregister();

        private void OnDestroy() => Unregister();

        public bool CanChangeLOD(LODLevel to) => _simulated.CanChangeLOD(to);

        public void OnLODTick(LODLevel level, float dt) => _simulated.OnLODTick(level, dt);

        public void OnLODChanged(LODLevel from, LODLevel to)
        {
            if (to > from)
            {
                _simulated.OnLODChanged(from, to);
                NotifyAware(from, to);
            }
            else
            {
                NotifyAware(from, to);
                _simulated.OnLODChanged(from, to);
            }

            CurrentLevel = to;
        }

        private void NotifyAware(LODLevel from, LODLevel to)
        {
            if (_aware.Count == 0)
                return;

            ILODAware[] snapshot = _aware.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
                NotifySafe(snapshot[i], from, to);
        }

        private void NotifySafe(ILODAware target, LODLevel from, LODLevel to)
        {
            try
            {
                target.OnLODChanged(from, to);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, target as UnityEngine.Object);
            }
        }

        private void TryRegister()
        {
            if (_system == null || _simulated == null || _handle != null)
                return;

            if (CurrentLevel != LODLevel.Online)
            {
                try
                {
                    OnLODChanged(CurrentLevel, LODLevel.Online);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                    return;
                }
            }

            _handle = _system.Register(this);
        }

        private void Unregister()
        {
            if (_handle == null)
                return;

            _handle.Dispose();
            _handle = null;
        }
    }
}