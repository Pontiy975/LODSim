using LODSim.Core;

namespace LODSim.Tests.Editor
{
    public static class TestProfile
    {
        public const float OnlineDistance = 150f;
        public const float Hysteresis = 20f;
        public const float OfflineTickInterval = 0.5f;
        public const float EvaluationInterval = 0.25f;

        // Base profile, override only what a test cares about
        public static LODProfile Create(float onlineDistance = OnlineDistance, float hysteresis = Hysteresis,
                                        float offlineTickInterval = OfflineTickInterval, float evaluationInterval = EvaluationInterval) =>
            new(onlineDistance, hysteresis, offlineTickInterval, evaluationInterval);
    }
}