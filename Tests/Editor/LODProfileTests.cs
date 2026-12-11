using LODSim.Core;
using NUnit.Framework;
using System;
using static LODSim.Tests.Editor.TestProfile;

namespace LODSim.Tests.Editor
{
    [TestFixture]
    public class LODProfileTests
    {
        [TestCase(LODLevel.Online, OnlineDistance + Hysteresis, LODLevel.Online)]
        [TestCase(LODLevel.Online, OnlineDistance + Hysteresis + 0.01f, LODLevel.Offline)]
        [TestCase(LODLevel.Offline, OnlineDistance, LODLevel.Online)]
        [TestCase(LODLevel.Offline, OnlineDistance + 0.01f, LODLevel.Offline)]
        public void Evaluate_AtBoundaries_ReturnsExpectedLevel(LODLevel current, float distance, LODLevel expected)
        {
            LODProfile profile = TestProfile.Create();

            LODLevel result = profile.Evaluate(distance * distance, current);

            Assert.AreEqual(expected, result);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Constructor_NonPositiveOnlineDistance_Throws(float onlineDistance) =>
            Assert.Throws<ArgumentException>(() => TestProfile.Create(onlineDistance: onlineDistance));
    }
}