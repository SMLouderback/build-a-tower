using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public enum WalkBand { Exempt, Lower, Mid, Upper }

    public static class WalkStressRules
    {
        public const int StressPerExtraCell = 5;

        public static bool IsStaffExempt(AgentRole role) =>
            role is AgentRole.Maid or AgentRole.Handyman or AgentRole.Security or AgentRole.Doctor;

        public static WalkBand ResolveBand(Agent agent)
        {
            if (agent == null) return WalkBand.Lower;
            if (IsStaffExempt(agent.Role) || agent.Role == AgentRole.Criminal)
                return WalkBand.Exempt;
            if (agent.Role == AgentRole.StreetVisitor) return WalkBand.Lower;
            if (agent.Role == AgentRole.EventVisitor) return WalkBand.Mid;

            var type = agent.HomeRoom?.Type;
            if (type != null &&
                VpsfCatalog.TryIdentity(type, out var family, out _, out var tenantClass) &&
                VpsfCatalog.IsLivingFamily(family))
            {
                return tenantClass switch
                {
                    TenantClass.Upper => WalkBand.Upper,
                    TenantClass.Lower => WalkBand.Lower,
                    _ => WalkBand.Mid
                };
            }

            return agent.Wealth switch
            {
                WealthBand.Upper or WealthBand.Premium => WalkBand.Upper,
                WealthBand.Mid => WalkBand.Mid,
                _ => WalkBand.Lower
            };
        }

        public static int StressStartCells(WalkBand band) => band switch
        {
            WalkBand.Upper => 16,
            WalkBand.Mid => 20,
            WalkBand.Lower => 24,
            _ => int.MaxValue
        };

        public static int RefuseCells(WalkBand band) => band switch
        {
            WalkBand.Upper => 28,
            WalkBand.Mid => 32,
            WalkBand.Lower => 36,
            _ => int.MaxValue
        };

        public static int ExtraStress(WalkBand band, int walkCells)
        {
            if (band == WalkBand.Exempt) return 0;
            var extra = walkCells - StressStartCells(band);
            return extra > 0 ? extra * StressPerExtraCell : 0;
        }

        public static bool ShouldRefuse(WalkBand band, int walkCells) =>
            band != WalkBand.Exempt && walkCells >= RefuseCells(band);

        /// <summary>Walk-stress refuse on horizontal elevator walks, not stair legs.</summary>
        public static bool ElevatorRelatedWalkRefused(WalkBand band, List<Vector2Int> walk)
        {
            if (walk == null)
                return false;
            if (walk.Count >= 2)
            {
                var y0 = walk[0].y;
                for (var i = 1; i < walk.Count; i++)
                {
                    if (walk[i].y != y0)
                        return false;
                }
            }

            return ShouldRefuse(band, walk.Count);
        }

        public static void StallSigns(
            int floorSpan,
            bool stairsPathExists,
            bool elevatorPathUsable,
            out bool elevatorSign,
            out bool stairsSign)
        {
            stairsSign = floorSpan <= StairsPathfinder.MaxStairsFloorSpan && !stairsPathExists;
            elevatorSign = floorSpan > StairsPathfinder.MaxStairsFloorSpan || !elevatorPathUsable;
            if (stairsSign && elevatorPathUsable)
                elevatorSign = false;
        }
    }
}