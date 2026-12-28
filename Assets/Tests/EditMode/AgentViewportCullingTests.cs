using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AgentViewportCullingTests
    {
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        static Agent Person(int id, float x) =>
            new(id, AgentRole.OfficeWorker, null, new Vector2Int((int)x, 0))
            {
                Visible = true,
                Phase = AgentPhase.Moving,
                WorldPosition = new Vector2(x, 0.5f)
            };

        [Test]
        public void Viewport_includes_margin_and_partial_overlap()
        {
            var v = ViewportCull.FromRect(new Rect(0, 0, 10, 10));
            Assert.IsTrue(v.Intersects(new Rect(11.5f, 0, 2, 2)));
            Assert.IsFalse(v.Intersects(new Rect(12.5f, 0, 2, 2)));
            Assert.IsTrue(v.Intersects(new Rect(-5, -5, 4, 4)));
            Assert.IsTrue(default(ViewportCull).Intersects(new Rect(1000, 1000, 1, 1)));
            Assert.IsFalse(ViewportCull.FromCamera(null).Enabled);
        }

        [Test]
        public void Only_visible_people_get_sprites_and_sprites_are_reused()
        {
            _go = new GameObject("AgentViewTest");
            var view = _go.AddComponent<AgentView>();
            var a = Person(1, 2);
            var b = Person(2, 100);
            var people = new List<Agent> { a, b };

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            view.Sync(people);
            Assert.AreEqual(1, view.ActiveSpriteCount);
            Assert.AreEqual(1, view.PooledSpriteCount);

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(95, -2, 10, 10)));
            view.Sync(people);
            Assert.AreEqual(1, view.ActiveSpriteCount);
            Assert.AreEqual(1, view.PooledSpriteCount);
            var sprites = _go.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.AreEqual(100f, sprites[0].transform.position.x, 0.001f);
            Assert.IsFalse(sprites[0].flipX);

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 120, 10)));
            view.Sync(people);
            Assert.AreEqual(2, view.ActiveSpriteCount);

            b.Phase = AgentPhase.Riding;
            people.Remove(a);
            view.Sync(people);
            Assert.AreEqual(0, view.ActiveSpriteCount);

            view.SetViewportForTests(default);
            view.Sync(new List<Agent> { a });
            Assert.AreEqual(1, view.ActiveSpriteCount);
        }

        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        static object ActiveSlot(AgentView view, Agent agent)
        {
            var active = (IDictionary)typeof(AgentView).GetField("_active", PrivateInstance).GetValue(view);
            return active.Contains(agent) ? active[agent] : null;
        }

        static T StateValue<T>(object slot, string name)
        {
            var state = slot.GetType().GetField("State").GetValue(slot);
            return (T)state.GetType().GetField(name).GetValue(state);
        }

        [Test]
        public void Camera_only_refresh_preserves_walking_animation_and_updates_visibility()
        {
            _go = new GameObject("AgentViewTest");
            var view = _go.AddComponent<AgentView>();
            var leaving = Person(1, 0);
            var walking = Person(2, 10);
            var entering = Person(3, 20);
            var people = new List<Agent> { leaving, walking, entering };

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            view.Sync(people);
            Assert.AreEqual(2, view.ActiveSpriteCount);

            walking.WorldPosition = new Vector2(9.5f, 0.5f);
            view.Sync(people);

            var slot = ActiveSlot(view, walking);
            Assert.IsNotNull(slot);
            var renderer = (SpriteRenderer)slot.GetType().GetField("Renderer").GetValue(slot);
            Assert.IsTrue(renderer.flipX);

            // Use a deterministic walking frame that differs from the idle frame.
            const int walkingFrame = 2;
            var stateField = slot.GetType().GetField("State");
            var state = stateField.GetValue(slot);
            state.GetType().GetField("WalkTimer").SetValue(state, 0.25f);
            state.GetType().GetField("FrameIndex").SetValue(state, walkingFrame);
            stateField.SetValue(slot, state);
            var sheetKey = AgentSpriteArt.ResolveSheetKey(walking.Role, walking.Gender, walking.Wealth);
            var frame = AgentSpriteArt.GetWalkFrame(sheetKey, walkingFrame);
            Assert.IsNotNull(frame);
            Assert.AreNotEqual(AgentSpriteArt.GetWalkFrame(sheetKey, AgentSpriteArt.IdleFrameIndex), frame);
            renderer.sprite = frame;
            var position = renderer.transform.position;

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(10, -2, 10, 10)));
            typeof(AgentView).GetMethod("LateUpdate", PrivateInstance).Invoke(view, null);

            Assert.AreEqual(2, view.ActiveSpriteCount);
            Assert.AreEqual(2, view.PooledSpriteCount);
            Assert.IsNull(ActiveSlot(view, leaving));
            Assert.IsNotNull(ActiveSlot(view, entering));
            Assert.AreSame(slot, ActiveSlot(view, walking));

            Assert.AreEqual(walkingFrame, StateValue<int>(slot, "FrameIndex"));
            Assert.AreEqual(0.25f, StateValue<float>(slot, "WalkTimer"), 0.0001f);
            Assert.AreEqual(9.5f, StateValue<float>(slot, "LastX"), 0.0001f);
            Assert.AreSame(frame, renderer.sprite);
            Assert.IsTrue(renderer.enabled);
            Assert.IsTrue(renderer.flipX);
            Assert.AreEqual(position, renderer.transform.position);

            var enteringSlot = ActiveSlot(view, entering);
            var enteringRenderer = (SpriteRenderer)enteringSlot.GetType().GetField("Renderer").GetValue(enteringSlot);
            Assert.IsTrue(enteringRenderer.enabled);
            Assert.AreEqual(20f, enteringRenderer.transform.position.x, 0.001f);
            Assert.IsFalse(enteringRenderer.flipX);

            view.Sync(people);
            Assert.AreEqual(AgentSpriteArt.IdleFrameIndex, StateValue<int>(slot, "FrameIndex"));
            Assert.AreEqual(0f, StateValue<float>(slot, "WalkTimer"), 0.0001f);
        }
    }
}
