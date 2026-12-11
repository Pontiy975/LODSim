using LODSim.Core;
using System.Numerics;

namespace LODSim.Tests.Editor
{
    public class FakeSubject : ILODSubject
    {
        public Vector3 Position { get; set; }

        public bool CanChangeLOD(LODLevel to) => true;

        public void OnLODChanged(LODLevel from, LODLevel to) { }

        public void OnLODTick(LODLevel level, float dt) { }
    }
}