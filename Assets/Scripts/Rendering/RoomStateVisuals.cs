using UnityEngine;

namespace BuildATower
{
    public enum ClassTier
    {
        Lower = 0,
        Mid = 1,
        Upper = 2
    }

    /// <summary>
    /// Tier-driven office readability. Lower bands flicker warm fluorescent and read denser.
    /// Upper bands stay cool with a slow reflection sheen.
    /// </summary>
    public static class RoomStateVisuals
    {
        // Warm-neutral lights so authored plaster grain stays readable (not washed grey/blue).
        public static readonly Color LowerFluorescent = new(1.02f, 0.99f, 0.94f, 1f);
        public static readonly Color UpperArchitectural = new(0.92f, 0.94f, 1.02f, 1f);
        public static readonly Color MidNeutral = new(1.01f, 0.99f, 0.96f, 1f);
        public static readonly Color BlackoutTint = new(0.36f, 0.40f, 0.48f, 1f);
        public static readonly Color BrokenPulseTint = new(0.68f, 0.34f, 0.28f, 1f);
        // Soft monitor / task-lamp shimmer on occupied living spaces (living tower).
        public static readonly Color OccupancyGlow = new(0.98f, 0.97f, 0.94f, 1f);

        public const float LowerClutter = 0.96f;
        public const float UpperReflection = 0.16f;
        // Soft empty-room cue; keep plaster grain readable (was 0.35 → ghost grey).
        public const float VacantDesaturate = 0.06f;
        public const float OccupancyGlowAmount = 0.08f;

        public static ClassTier TierFor(LuxuryBand band) => band switch
        {
            LuxuryBand.Upper => ClassTier.Upper,
            LuxuryBand.Mid => ClassTier.Mid,
            _ => ClassTier.Lower
        };

        public static bool IsOffice(RoomTypeSO type) =>
            type != null && type.ResolvedBuildFamily() == BuildFamily.Office;

        public static bool IsLivingOrWork(RoomTypeSO type)
        {
            if (type == null) return false;
            var family = type.ResolvedBuildFamily();
            return family is BuildFamily.Office or BuildFamily.Hotel or BuildFamily.Condo;
        }

        public static Color ApplyOffice(Color tint, RoomTypeSO type, float time)
        {
            if (!IsOffice(type)) return tint;
            return Apply(tint, TierFor(type.luxuryBand), time);
        }

        /// <summary>
        /// Full room readability pass: blackout when unpowered, slow amber-red warning
        /// pulse when broken, cool desaturated dim when vacant, and tier-specific
        /// lighting for occupied offices, hotels, and condos.
        /// </summary>
        public static Color ApplyRoomState(Color tint, RoomInstance room, bool occupied, float time)
        {
            if (room?.Type == null) return tint;
            if (room.IsBroken)
            {
                var pulse = 0.18f + 0.14f * (0.5f + 0.5f * Mathf.Sin(time * 2.4f));
                return Color.Lerp(tint, BrokenPulseTint, pulse);
            }

            if (!room.Powered && PowerSystem.Cost(room.Type) > 0)
                return Multiply(tint, BlackoutTint, 1f);

            if (!occupied && IsLivingOrWork(room.Type))
            {
                var lum = tint.r * 0.299f + tint.g * 0.587f + tint.b * 0.114f;
                var gray = new Color(lum, lum, Mathf.Min(1f, lum * 1.04f), tint.a);
                return Color.Lerp(tint, gray, VacantDesaturate);
            }

            if (IsLivingOrWork(room.Type))
                return Apply(tint, TierFor(room.Type.luxuryBand), time);

            return tint;
        }

        public static Color Apply(Color tint, ClassTier tier, float time)
        {
            switch (tier)
            {
                case ClassTier.Lower:
                {
                    // Slow tube warm-up + rare flicker — not a disco strobe.
                    var flicker = 0.94f + 0.06f * Mathf.Abs(Mathf.Sin(time * 11.2f) * Mathf.Sin(time * 2.1f));
                    var lit = Multiply(tint, LowerFluorescent, flicker * LowerClutter);
                    return ApplyOccupancyGlow(lit, time);
                }
                case ClassTier.Upper:
                {
                    var sheen = UpperReflection * (0.5f + 0.5f * Mathf.Sin(time * 1.3f));
                    var cool = Multiply(tint, UpperArchitectural, 1f);
                    cool = Color.Lerp(cool, new Color(0.94f, 0.97f, 1f, cool.a), sheen);
                    return ApplyOccupancyGlow(cool, time);
                }
                default:
                    return ApplyOccupancyGlow(Multiply(tint, MidNeutral, 1f), time);
            }
        }

        /// <summary>
        /// Soft cyan-white pulse (monitors / task lamps) so occupied rooms feel alive.
        /// </summary>
        public static Color ApplyOccupancyGlow(Color tint, float time)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(time * 2.7f + 0.4f * Mathf.Sin(time * 0.6f));
            return Color.Lerp(tint, Multiply(tint, OccupancyGlow, 1f), OccupancyGlowAmount * pulse);
        }

        static Color Multiply(Color tint, Color light, float scale) =>
            new(
                Mathf.Clamp01(tint.r * light.r * scale),
                Mathf.Clamp01(tint.g * light.g * scale),
                Mathf.Clamp01(tint.b * light.b * scale),
                tint.a);
    }

    /// <summary>Scene hook so dollhouse tints stay out of the economy simulation.</summary>
    public sealed class RoomStateVisualController : MonoBehaviour
    {
        public Color Apply(RoomTypeSO type, Color tint) =>
            RoomStateVisuals.ApplyOffice(tint, type, Time.time);

        public Color Apply(RoomInstance room, Color tint, bool occupied) =>
            RoomStateVisuals.ApplyRoomState(tint, room, occupied, Time.time);
    }
}
