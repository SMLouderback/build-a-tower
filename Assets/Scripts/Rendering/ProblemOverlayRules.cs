using System.Collections.Generic;

namespace BuildATower
{
    public static class ProblemOverlayRules
    {
        public const float StressWashThreshold = 70f;
        public const float DirtyWashAfterMinutes = 2880f;

        public static bool PersonNeedsWash(Agent agent)
        {
            if (agent == null || !agent.Visible) return false;
            return AgentSystem.IsMovementStuck(agent) || agent.Stress >= StressWashThreshold;
        }

        public static bool WaiterNeedsWash(Agent agent)
        {
            if (agent == null || !agent.Visible) return false;
            if (agent.Phase != AgentPhase.WaitingAtElevator || agent.ElevatorShaftId == 0)
                return false;
            return AgentSystem.ShouldApplyElevatorWaitStress(agent);
        }

        public static bool LandingNeedsWash(IReadOnlyList<Agent> agents, int shaftId, int floor)
        {
            if (agents == null || shaftId == 0) return false;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (!WaiterNeedsWash(agent)) continue;
                if (agent.ElevatorShaftId != shaftId) continue;
                if (agent.Cell.y != floor) continue;
                return true;
            }
            return false;
        }

        public static bool RoomNeedsWash(RoomInstance room, float waterPressure, float nowTotalMinutes)
        {
            if (room?.Type == null) return false;
            if (room.Sick) return true;
            if (RoomIssueRules.LacksPower(room)) return true;
            if (RoomIssueRules.LacksWater(room, waterPressure)) return true;
            if (room.Condition < 40) return true;
            if (!room.Dirty || room.DirtySinceTotalMinutes < 0f) return false;
            return nowTotalMinutes - room.DirtySinceTotalMinutes > DirtyWashAfterMinutes;
        }
    }
}