using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayDirtClockTests
    {
        [Test]
        public void First_clean_queue_stamps_dirt_clock_and_later_work_keeps_it()
        {
            var room = Hotel();
            Assert.AreEqual(-1f, room.DirtySinceTotalMinutes);

            room.QueueCleanWork(15f, 100f);
            Assert.AreEqual(100f, room.DirtySinceTotalMinutes);

            room.QueueCleanWork(15f, 140f);
            Assert.AreEqual(100f, room.DirtySinceTotalMinutes);
        }

        [Test]
        public void Cleaning_clears_the_dirt_clock()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 100f);
            room.ApplyCleanWork(15f);
            Assert.IsFalse(room.Dirty);
            Assert.AreEqual(-1f, room.DirtySinceTotalMinutes);
        }

        [Test]
        public void Snapshot_round_trip_keeps_dirt_clock()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 250f);
            var snapshot = room.CaptureSnapshot(0f);
            Assert.AreEqual(250f, snapshot.dirtySinceTotalMinutes);

            var loaded = Hotel();
            loaded.RestoreSnapshot(snapshot, 0f, 900f);
            Assert.AreEqual(250f, loaded.DirtySinceTotalMinutes);
        }

        [Test]
        public void Dirty_save_with_missing_clock_starts_at_load()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 250f);
            var snapshot = room.CaptureSnapshot(0f);
            snapshot.dirtySinceTotalMinutes = 0f;

            var loaded = Hotel();
            loaded.RestoreSnapshot(snapshot, 0f, 900f);
            Assert.IsTrue(loaded.Dirty);
            Assert.AreEqual(900f, loaded.DirtySinceTotalMinutes);
        }

        static RoomInstance Hotel()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.size = new Vector2Int(4, 1);
            return new RoomInstance(1, type, Vector2Int.zero, type.size);
        }
    }
}