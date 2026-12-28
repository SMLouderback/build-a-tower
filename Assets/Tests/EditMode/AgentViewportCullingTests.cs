using System.Collections.Generic;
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
    }
}
