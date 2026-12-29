using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class RoomBubbleDragStateTests
    {
        static readonly Rect Default = new(100f, 100f, 280f, 200f);

        static RoomBubbleDragState State()
        {
            var state = new RoomBubbleDragState();
            state.Sync(7);
            return state;
        }

        static void Drag(RoomBubbleDragState state, Vector2 delta)
        {
            var start = new Vector2(120f, 110f);
            state.Press(start, Default.position);
            state.Move(start + delta);
            state.Release();
        }

        [Test]
        public void Click_under_threshold_keeps_default_placement()
        {
            var state = State();
            Drag(state, new Vector2(3f, 0f));
            Assert.IsFalse(state.IsMoved);
            Assert.IsFalse(state.IsPressed);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Drag_moves_popup_by_mouse_delta()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            Assert.IsTrue(state.IsMoved);
            Assert.AreEqual(new Rect(150f, 130f, 280f, 200f), state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Drag_starts_at_exactly_the_threshold()
        {
            var state = State();
            Drag(state, new Vector2(4f, 0f));
            Assert.IsTrue(state.IsMoved);
        }

        [Test]
        public void Dropped_position_holds_when_default_moves()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var panned = new Rect(400f, 300f, 280f, 220f);
            Assert.AreEqual(new Rect(150f, 130f, 280f, 220f), state.Place(panned, 1280f, 720f));
        }

        [Test]
        public void Dropped_position_is_clamped_inside_margin()
        {
            var state = State();
            Drag(state, new Vector2(5000f, 5000f));
            Assert.AreEqual(new Rect(992f, 512f, 280f, 200f), state.Place(Default, 1280f, 720f));

            var other = State();
            Drag(other, new Vector2(-5000f, -5000f));
            Assert.AreEqual(new Rect(8f, 8f, 280f, 200f), other.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Oversized_popup_pins_to_margin()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var tall = new Rect(100f, 100f, 280f, 900f);
            Assert.AreEqual(8f, state.Place(tall, 1280f, 720f).y);
        }

        [Test]
        public void Same_room_keeps_and_other_room_resets()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            state.Sync(7);
            Assert.IsTrue(state.IsMoved);
            state.Sync(8);
            Assert.IsFalse(state.IsMoved);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Clearing_selection_resets_and_ends_press()
        {
            var state = State();
            state.Press(new Vector2(120f, 110f), Default.position);
            state.Move(new Vector2(200f, 200f));
            Assert.IsTrue(state.IsPressed);
            state.Sync(null);
            Assert.IsFalse(state.IsPressed);
            Assert.IsFalse(state.IsMoved);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Click_on_moved_popup_keeps_its_position()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var moved = state.Place(Default, 1280f, 720f);
            state.Press(new Vector2(160f, 140f), moved.position);
            state.Move(new Vector2(162f, 141f));
            state.Release();
            Assert.IsTrue(state.IsMoved);
            Assert.AreEqual(moved, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Press_with_no_room_does_nothing()
        {
            var state = new RoomBubbleDragState();
            state.Press(new Vector2(120f, 110f), Default.position);
            state.Move(new Vector2(200f, 200f));
            Assert.IsFalse(state.IsPressed);
            Assert.IsFalse(state.IsMoved);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Second_drag_continues_from_dropped_position()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var current = state.Place(Default, 1280f, 720f);
            state.Press(new Vector2(160f, 140f), current.position);
            state.Move(new Vector2(170f, 140f));
            state.Release();
            Assert.AreEqual(160f, state.Place(Default, 1280f, 720f).x);
        }
    }
}
