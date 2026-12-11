using LODSim.Core;
using System.Numerics;

namespace LODSim.Tests.Editor
{
    public class FakeViewer : ILODViewer
    {
        public Vector3 Position { get; set; }
        public FakeViewer(Vector3 position) => Position = position;
    }
}
