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
        public void Destroyed_cached_elevator_sprite_reloads_on_next_sync()
        {
            var parent = new GameObject("bubbles");
            var layer = new AgentProblemBubbleLayer(parent.transform);
            var agent = StuckAgent(elevator: true, stairs: false);
            layer.Sync(new[] { agent }, default);
            Assert.AreEqual(1, layer.ActiveIconCount);

            var cached = AgentProblemBubbleArt.Elevator;
            Assert.IsNotNull(cached);
            Object.DestroyImmediate(cached);

            layer.Sync(System.Array.Empty<Agent>(), default);
            layer.Sync(new[] { agent }, default);

            Assert.AreEqual(1, layer.ActiveIconCount);
            var bubbleRoot = parent.transform.Find("AgentProblemBubbles");
            Assert.IsNotNull(bubbleRoot);
            Assert.Greater(bubbleRoot.childCount, 0);
            var sr = bubbleRoot.GetChild(0).GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr);
            Assert.IsNotNull(sr.sprite);
        }

        [Test]
        public void Destroyed_cached_elevator_menu_texture_reloads_on_next_sync()
        {
            var parent = new GameObject("bubbles");
            var layer = new AgentProblemBubbleLayer(parent.transform);
            var agent = StuckAgent(elevator: true, stairs: false);
            layer.Sync(new[] { agent }, default);
            Assert.AreEqual(1, layer.ActiveIconCount);

            Assert.IsTrue(MenuIconArt.TryGetTexture("elevator_normal", out var menuTex));
            Assert.IsNotNull(menuTex);
            Object.DestroyImmediate(menuTex);

            layer.Sync(System.Array.Empty<Agent>(), default);
            layer.Sync(new[] { agent }, default);

            Assert.AreEqual(1, layer.ActiveIconCount);
            var bubbleRoot = parent.transform.Find("AgentProblemBubbles");
            Assert.IsNotNull(bubbleRoot);
            Assert.Greater(bubbleRoot.childCount, 0);
            var sr = bubbleRoot.GetChild(0).GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr);
            Assert.IsNotNull(sr.sprite);
            Assert.IsNotNull(sr.sprite.texture);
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