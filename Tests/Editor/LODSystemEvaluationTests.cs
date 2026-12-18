using LODSim.Core;
using NUnit.Framework;
using System.Numerics;
using static LODSim.Tests.Editor.TestProfile;

namespace LODSim.Tests.Editor
{
    [TestFixture]
    public class LODSystemEvaluationTests
    {
        [TestCase(OnlineDistance + Hysteresis + 100f, LODLevel.Offline)]
        [TestCase(OnlineDistance - 10f, LODLevel.Online)]
        public void Update_SubjectAtDistance_HasExpectedLevel(float distance, LODLevel expected)
        {
            LODSystem system = new(Create());
            system.AddViewer(new FakeViewer(Vector3.Zero));
            FakeSubject subject = new() { Position = new(distance, 0, 0) };
            LODHandle handle = system.Register(subject);

            system.Update(EvaluationInterval);

            Assert.AreEqual(expected, handle.Level);
        }

        [Test]
        public void Update_TwoViewers_UsesNearestOne()
        {
            LODSystem system = new(Create());
            system.AddViewer(new FakeViewer(new(1000f, 0f, 0f)));
            system.AddViewer(new FakeViewer(new(10f, 0f, 0f)));

            FakeSubject subject = new() { Position = new(20f, 0f, 0f) };
            LODHandle handle = system.Register(subject);

            system.Update(EvaluationInterval);

            Assert.AreEqual(LODLevel.Online, handle.Level);
        }

        [Test]
        public void Update_NoViewers_SubjectStaysOnline()
        {
            LODSystem system = new(Create());

            FakeSubject subject = new() { Position = new(1000f, 0f, 0f) };
            LODHandle handle = system.Register(subject);

            system.Update(EvaluationInterval);

            Assert.AreEqual(LODLevel.Online, handle.Level);
        }

        [Test]
        public void Update_SubjectMovesThroughHysteresisBand_LevelChangesOnlyAtThresholds()
        {
            LODSystem system = new(Create());
            system.AddViewer(new FakeViewer(Vector3.Zero));
            FakeSubject subject = new() { Position = new(OnlineDistance + Hysteresis - 10f, 0, 0) }; // 160
            LODHandle handle = system.Register(subject);

            system.Update(EvaluationInterval);
            Assert.AreEqual(LODLevel.Online, handle.Level);

            subject.Position = new(OnlineDistance + Hysteresis + 1f, 0, 0); // 171
            system.Update(EvaluationInterval);
            Assert.AreEqual(LODLevel.Offline, handle.Level);

            subject.Position = new(OnlineDistance + Hysteresis - 10f, 0, 0); // 160 again
            system.Update(EvaluationInterval);
            Assert.AreEqual(LODLevel.Offline, handle.Level);

            subject.Position = new(OnlineDistance - 1f, 0, 0); // 149
            system.Update(EvaluationInterval);
            Assert.AreEqual(LODLevel.Online, handle.Level);
        }
    }
}
