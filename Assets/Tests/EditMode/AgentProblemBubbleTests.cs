using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AgentProblemBubbleTests
    {
        [Test]
        public void Stuck_agent_with_elevator_flag_gets_one_bubble_icon()
        {
            var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
            var agent = StuckAgent(elevator: true, stairs: false);
            layer.Sync(new[] { agent }, default);
            Assert.AreEqual(1, layer.ActiveBubbleCount);
        }

        [Test]
        public void Short_trip_with_both_flags_gets_two_icons()
        {
            var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
            var agent = StuckAgent(elevator: true, stairs: true);
            layer.Sync(new[] { agent }, default);
            Assert.AreEqual(2, layer.ActiveIconCount);
        }

        [Test]
        public void Moving_agent_with_path_has_no_bubble()
        {
            var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
            var agent = StuckAgent(elevator: true, stairs: false);
            agent.Path = new List<Vector2Int> { agent.Cell, agent.GoalCell.Value };
            agent.PathIndex = 0;
            layer.Sync(new[] { agent }, default);
            Assert.AreEqual(0, layer.ActiveBubbleCount);
        }

        static Agent StuckAgent(bool elevator, bool stairs)
        {
            var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(2, 1))
            {
                Phase = AgentPhase.Moving,
                Visible = true,
                GoalCell = new Vector2Int(8, 4),
                Path = new List<Vector2Int>(),
                PathIndex = 0,
                StallElevatorSign = elevator,
                StallStairsSign = stairs,
                WorldPosition = new Vector2(2.5f, 1.5f)
            };
            return agent;
        }
    }
}