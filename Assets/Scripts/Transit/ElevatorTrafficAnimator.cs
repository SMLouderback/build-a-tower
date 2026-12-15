using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Elevator motion and traffic-lens tint. Uses EaseInOutQuad — the same curve as
    /// DOTween's Ease.InOutQuad. This project does not reference the DOTween package.
    /// </summary>
    public static class ElevatorTrafficAnimator
    {
        public const float JamWaitMinutes = 4f;

        public static float InOutQuad(float t) => CutawayPresentation.EaseInOutQuad(t);

        /// <summary>
        /// Same duration the simulator uses for one floor. Express divides by its
        /// shaft speed. A stop uses the slower approach; a pass uses the fast rate.
        /// </summary>
        public static float TravelMinutes(
            ElevatorShaftKind kind,
            bool nextIsStop,
            float researchSpeed = 1f)
        {
            var baseMinutes = nextIsStop
                ? ElevatorCar.MinutesPerFloor
                : ElevatorCar.MinutesPerPassingFloor;
            var shaftSpeed = kind == ElevatorShaftKind.Express
                ? ElevatorShaftRuntime.ExpressSpeedMultiplier
                : 1f;
            var research = researchSpeed > 0f ? researchSpeed : 1f;
            return baseMinutes / (shaftSpeed * research);
        }

        public static float TravelMinutes(ElevatorShaftKind kind) =>
            TravelMinutes(kind, nextIsStop: kind != ElevatorShaftKind.Express);

        public static float Congestion01(float averageWaitMinutes)
        {
            if (averageWaitMinutes <= 0f) return 0f;
            var t = averageWaitMinutes / JamWaitMinutes;
            return t > 1f ? 1f : t;
        }

        /// <summary>Express stays greener than a local shaft with the same wait.</summary>
        public static float LensScore(ElevatorShaftKind kind, float averageWaitMinutes)
        {
            var congestion = Congestion01(averageWaitMinutes);
            return kind == ElevatorShaftKind.Express ? congestion * 0.55f : congestion;
        }

        public static Color LensTint(ElevatorShaftKind kind, float averageWaitMinutes, bool trafficLensOn)
        {
            if (!trafficLensOn) return Color.white;
            return CutawayPresentation.TrafficColor(LensScore(kind, averageWaitMinutes));
        }

        public static float VisualFloor(ElevatorShaftRuntime shaft)
        {
            if (shaft?.Car == null) return 0f;
            return shaft.Car.ContinuousFloor;
        }
    }
}
