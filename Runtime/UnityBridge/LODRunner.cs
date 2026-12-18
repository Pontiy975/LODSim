using LODSim.Core;
using System;
using UnityEngine;

namespace LODSim.UnityBridge
{
    [DefaultExecutionOrder(-100)]
    public class LODRunner : MonoBehaviour
    {
        [SerializeField] private LODProfileAsset _profileAsset;
        [SerializeField, Min(0.01f)] private float _maxFrameDelta = 0.1f;
        [Tooltip("Minimum seconds a unit stays at its level before it may go Offline or be returned Online by a CanChangeLOD(Offline) veto. 0 disables.")]
        [SerializeField, Min(0f)] private float _minLevelTime = 1f;
        [Tooltip("When no viewer is available, bring all Offline units back Online instead of leaving them frozen.")]
        [SerializeField] private bool _returnOnlineWithoutViewers;

        private LODSystem _system;

        public LODSystem System
        {
            get
            {
                _system ??= CreateSystem();
                return _system;
            }
        }

        private void Awake()
        {
            try
            {
                _ = System;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                enabled = false;
            }
        }

        private void Update()
        {
            _system.Update(Mathf.Min(Time.deltaTime, _maxFrameDelta));
        }

        private LODSystem CreateSystem()
        {
            if (_profileAsset == null)
                throw new InvalidOperationException("LODRunner has no profile asset assigned.");

            return new(_profileAsset.ToProfile())
            {
                ExceptionHandler = HandleSubjectException,
                MinLevelTime = _minLevelTime,
                ReturnOnlineWithoutViewers = _returnOnlineWithoutViewers
            };
        }

        private static void HandleSubjectException(Exception exception, ILODSubject subject) =>
            Debug.LogException(exception, subject as UnityEngine.Object);
    }
}