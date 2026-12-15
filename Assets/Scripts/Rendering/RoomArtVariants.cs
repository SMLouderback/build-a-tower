using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Build-time art skin pick. Stored on <see cref="RoomInstance.ArtVariant"/> and
    /// persisted in saves — never re-rolled during play or on load.
    /// </summary>
    public static class RoomArtVariants
    {
        static readonly Dictionary<string, int> NextCycleIndex = new();

        /// <summary>Test seam to force the next cycle value (1-based).</summary>
        public static System.Func<string, int> NextVariantForTests;

        public static void AssignIfUnset(RoomInstance room)
        {
            if (room?.Type == null) return;
            if (room.ArtVariant != 0) return;

            if (RoomDollhouseArt.IsMapped(room.Type))
            {
                room.ArtVariant = NextCycledVariant(room.Type.id);
                return;
            }

            // Legacy office roll (retired pans); harmless if not an office.
            OfficeCutawayArt.AssignArtVariantIfUnset(room);
            if (room.ArtVariant == 0)
                room.ArtVariant = 1;
        }

        public static int NextCycledVariant(string typeId)
        {
            if (NextVariantForTests != null)
                return Mathf.Max(1, NextVariantForTests(typeId));

            var count = Mathf.Max(1, RoomDollhouseArt.CountVariants(typeId));
            if (!NextCycleIndex.TryGetValue(typeId ?? "", out var i))
                i = 0;
            var variant = (i % count) + 1;
            NextCycleIndex[typeId ?? ""] = i + 1;
            return variant;
        }

        public static void ResetForTests()
        {
            NextCycleIndex.Clear();
            NextVariantForTests = null;
        }
    }
}
