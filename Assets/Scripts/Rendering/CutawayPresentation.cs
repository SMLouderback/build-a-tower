using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Dollhouse cutaway depth, motion, and at-a-glance readability.
    /// World Z: +2 far (sky/structure) through −1 near (icons). Orthographic
    /// sorting order stays the draw authority so tilemaps and sprites agree.
    /// </summary>
    public static class CutawayPresentation
    {
        public const float SkylineZ = 2f;
        public const float FurnitureZ = 1f;
        public const float ShaftZ = 0.5f;
        public const float AgentZ = 0f;
        public const float AgentLaneZ = 0.15f;
        public const float FrameZ = -0.5f;
        public const float IconZ = -1f;

        public const int FurnitureSort = 5;
        public const int ShaftSort = 23;
        public const int AgentSort = 20;
        public const int AgentOnShaftSort = 24;
        public const int IconSort = 28;

        // Slight dim only — vacant rooms must still read as solid dollhouse, not grey ghosts.
        public const float VacantLight = 0.92f;
        public const float StressCrimeStart = 25f;
        public const float IconFadeStartOrtho = 14f;
        public const float IconFadeEndOrtho = 28f;

        public static float EaseInOutQuad(float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        }

        /// <summary>
        /// Visual floor while <see cref="ElevatorCarState.Moving"/>. The sim floor is the
        /// floor the car has left until the leg completes.
        /// </summary>
        public static float CarVisualFloor(ElevatorCar car, float travelMinutes, bool usesEase)
        {
            if (car == null) return 0f;
            if (car.State != ElevatorCarState.Moving || travelMinutes <= 0f)
                return car.Floor;

            var t = car.StateMinutes / travelMinutes;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            if (usesEase)
                t = EaseInOutQuad(t);
            var step = car.Direction == ElevatorDirection.Down ? -t : t;
            return car.Floor + step;
        }

        /// <summary>0 closed, 1 fully open, back to 0 across the door dwell.</summary>
        public static float DoorOpenAmount(ElevatorCar car)
        {
            if (car == null || car.State != ElevatorCarState.DoorsOpen)
                return 0f;
            if (ElevatorCar.DoorDwellMinutes <= 0f) return 1f;
            var u = car.StateMinutes / ElevatorCar.DoorDwellMinutes;
            u = u < 0f ? 0f : u > 1f ? 1f : u;
            var half = u < 0.5f ? u * 2f : (1f - u) * 2f;
            return EaseInOutQuad(half);
        }

        public static float AgentLane(int agentId) =>
            ((agentId & 3) - 1) * AgentLaneZ;

        public static float IconAlpha(float orthographicSize)
        {
            if (orthographicSize <= IconFadeStartOrtho) return 1f;
            if (orthographicSize >= IconFadeEndOrtho) return 0f;
            var t = (orthographicSize - IconFadeStartOrtho) / (IconFadeEndOrtho - IconFadeStartOrtho);
            return 1f - EaseInOutQuad(t);
        }

        public static Color ApplyVacant(Color tint, bool occupied)
        {
            if (occupied) return tint;
            return new Color(
                tint.r * VacantLight,
                tint.g * VacantLight,
                tint.b * VacantLight,
                tint.a);
        }

        public static Color ApplyStressPulse(Color tint, float crime, float time)
        {
            if (crime < StressCrimeStart) return tint;
            var u = (crime - StressCrimeStart) / (CrimeSystem.MaxCrime - StressCrimeStart);
            if (u < 0f) u = 0f;
            if (u > 1f) u = 1f;
            var pulse = 0.5f + 0.5f * Mathf.Sin(time * 6f);
            var amount = u * 0.35f * pulse;
            return Color.Lerp(tint, new Color(0.85f, 0.22f, 0.16f, tint.a), amount);
        }

        /// <summary>Traffic / wait lens: green (clear) → yellow → red (furious).</summary>
        public static Color TrafficColor(float score01)
        {
            var t = score01 < 0f ? 0f : score01 > 1f ? 1f : score01;
            var a = Mathf.Lerp(0.5f, 0.72f, t);
            if (t < 0.5f)
            {
                return Color.Lerp(
                    new Color(0.18f, 0.72f, 0.28f, a),
                    new Color(0.92f, 0.78f, 0.16f, a),
                    t * 2f);
            }

            return Color.Lerp(
                new Color(0.92f, 0.78f, 0.16f, a),
                new Color(0.90f, 0.16f, 0.12f, a),
                (t - 0.5f) * 2f);
        }

        public static float MaintenanceScore(bool broken, bool dirty, bool unpowered)
        {
            if (broken) return 1f;
            if (dirty) return 0.7f;
            if (unpowered) return 0.45f;
            return 0f;
        }
    }
}
