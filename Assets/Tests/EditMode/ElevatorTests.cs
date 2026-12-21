using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ElevatorTests
    {
        RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        RoomTypeSO Stairs()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.category = RoomCategory.Transit;
            so.isStairs = true;
            so.size = new Vector2Int(2, 2);
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        RoomTypeSO Office()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office";
            so.category = RoomCategory.Office;
            so.size = new Vector2Int(9, 1);
            so.allowAboveGround = true;
            return so;
        }

        RoomTypeSO Elevator()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.displayName = "Elevator";
            so.category = RoomCategory.Transit;
            so.size = new Vector2Int(1, 2);
            so.buildCost = 20000;
            so.isElevatorShaft = true;
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        [Test]
        public void Elevator_type_flags_shaft()
        {
            var e = Elevator();
            Assert.IsTrue(e.isElevatorShaft);
            Assert.AreEqual(new Vector2Int(1, 2), e.size);
        }

        [Test]
        public void Place_elevator_1x2_and_reject_stairs_overlap()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(shaft.Type.isElevatorShaft);
            Assert.IsFalse(grid.CanPlace(Stairs(), new Vector2Int(0, 0)));
        }

        [TestCase(2, 2)]
        [TestCase(1, 31)]
        public void Place_elevator_rejects_invalid_initial_size(int width, int height)
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            TestPower.Energize(grid);
            var elevator = Elevator();
            elevator.size = new Vector2Int(width, height);

            Assert.IsFalse(grid.CanPlace(elevator, new Vector2Int(0, 0)));
            Assert.IsFalse(grid.TryPlace(elevator, new Vector2Int(0, 0), out _));
            TestPower.Energize(grid);
        }

        [Test]
        public void Extend_elevator_up_to_30_rejects_31()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(5, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.CanExtendElevator(shaft, 0, 29));
            Assert.IsTrue(grid.TryExtendElevator(shaft, 0, 29, out var added));
            TestPower.Energize(grid);
            Assert.AreEqual(28, added);
            Assert.IsFalse(grid.CanExtendElevator(shaft, 0, 30));
        }

        [Test]
        public void Extend_elevator_rejects_foreign_and_demolished_shafts()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            TestPower.Energize(grid);

            var foreignGrid = new TowerGrid();
            foreignGrid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(foreignGrid.TryPlace(
                Elevator(),
                new Vector2Int(5, 0),
                out var foreignShaft));
            Assert.IsFalse(grid.CanExtendElevator(foreignShaft, 0, 2));
            Assert.IsFalse(grid.TryExtendElevator(foreignShaft, 0, 2, out _));
            TestPower.Energize(grid);

            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(5, 0), out var demolishedShaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryDemolishAt(new Vector2Int(5, 0), out _));
            Assert.IsFalse(grid.CanExtendElevator(demolishedShaft, 0, 2));
            Assert.IsFalse(grid.TryExtendElevator(demolishedShaft, 0, 2, out _));
            TestPower.Energize(grid);
        }

        [Test]
        public void Elevator_rejects_stairs_cell()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Stairs(), new Vector2Int(0, 0), out _));
            TestPower.Energize(grid);
            Assert.IsFalse(grid.CanPlace(Elevator(), new Vector2Int(0, 0)));
        }

        [Test]
        public void Demolish_elevator_restores_room_built_behind_it()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out var lobby);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var shaft));
            Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, 1), out var office));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 1), out var shaftCell));
            Assert.AreSame(shaft, shaftCell);

            Assert.IsTrue(grid.TryDemolishAt(new Vector2Int(0, 0), out _));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 0), out var lobbyCell));
            Assert.AreSame(lobby, lobbyCell);
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 1), out var officeCell));
            Assert.AreSame(office, officeCell);
        }

        [Test]
        public void SyncFromGrid_creates_runtime_for_each_elevator_shaft()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(3, 0), out var first));
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(8, -1), out var second));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);

            Assert.AreEqual(2, system.Shafts.Count);
            var firstRuntime = system.Shafts.Single(s => s.RoomInstanceId == first.InstanceId);
            Assert.AreEqual(3, firstRuntime.X);
            Assert.AreEqual(0, firstRuntime.MinFloor);
            Assert.AreEqual(1, firstRuntime.MaxFloor);
            Assert.AreEqual(0, firstRuntime.Car.Floor);
            Assert.IsTrue(firstRuntime.UpQueues.ContainsKey(0));
            Assert.IsTrue(firstRuntime.DownQueues.ContainsKey(1));

            var secondRuntime = system.Shafts.Single(s => s.RoomInstanceId == second.InstanceId);
            Assert.AreEqual(-1, secondRuntime.MinFloor);
            Assert.AreEqual(0, secondRuntime.MaxFloor);
            Assert.AreEqual(0, secondRuntime.Car.Floor);
        }

        [Test]
        public void FindServing_requires_both_floors_and_optional_matching_x()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(3, 0), out var shortShaft));
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(8, 0), out var tallShaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(tallShaft, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);

            Assert.AreEqual(tallShaft.InstanceId, system.FindServing(0, 4).RoomInstanceId);
            Assert.AreEqual(tallShaft.InstanceId, system.FindServing(8, 0, 4).RoomInstanceId);
            Assert.IsNull(system.FindServing(3, 0, 4));
            Assert.IsNull(system.FindServing(-1, 4));
        }

        [Test]
        public void TryEnqueue_adds_agent_only_to_matching_floor_direction_and_shaft()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(3, 0), out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];

            Assert.IsTrue(system.TryEnqueue(99, 3, 1, ElevatorDirection.Down));
            Assert.AreEqual(99, shaft.DownQueues[1].Dequeue());
            Assert.IsFalse(system.TryEnqueue(99, 3, 2, ElevatorDirection.Down));
            Assert.IsFalse(system.TryEnqueue(99, 4, 1, ElevatorDirection.Down));
            Assert.IsFalse(system.TryEnqueue(99, 3, 1, ElevatorDirection.None));
        }

        [Test]
        public void Elevator_car_moves_toward_queued_floor()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.IsTrue(system.TryEnqueue(99, shaft.X, 4, ElevatorDirection.Down));

            for (var i = 0; i < 20; i++)
                system.Tick(1f);

            Assert.AreEqual(4, shaft.Car.Floor);
        }

        [Test]
        public void Elevator_boards_only_up_to_capacity_and_alights_at_destination()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            for (var id = 1; id <= ElevatorCar.Capacity + 1; id++)
            {
                system.SetPassengerDestination(id, 2);
                Assert.IsTrue(system.TryEnqueue(id, shaft.X, 0, ElevatorDirection.Up));
            }

            system.Tick(ElevatorCar.DoorDwellMinutes);

            Assert.AreEqual(ElevatorCar.Capacity, shaft.Car.PassengerIds.Count);
            Assert.AreEqual(1, shaft.UpQueues[0].Count);

            // Floor 1 is passed; floor 2 is the stop.
            system.Tick(
                ElevatorCar.MinutesPerPassingFloor + ElevatorCar.MinutesPerFloor);

            Assert.AreEqual(2, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.DoorsOpen, shaft.Car.State);
            Assert.IsEmpty(shaft.Car.PassengerIds);
        }

        [Test]
        public void Elevator_passes_intermediate_floors_faster_than_stop_approach()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            system.SetPassengerDestination(1, 4);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

            // Board at lobby.
            system.Tick(ElevatorCar.DoorDwellMinutes);
            Assert.AreEqual(1, shaft.Car.PassengerIds.Count);
            Assert.AreEqual(ElevatorCarState.Idle, shaft.Car.State);

            // Not enough time at stop-approach rate for three floors, but enough if
            // floors 1–3 are passed at the faster rate and only 4 uses approach.
            var passTrip =
                3 * ElevatorCar.MinutesPerPassingFloor + ElevatorCar.MinutesPerFloor;
            Assert.Less(passTrip, 3 * ElevatorCar.MinutesPerFloor);

            system.Tick(passTrip - 0.01f);
            Assert.AreEqual(3, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);

            system.Tick(0.01f + ElevatorCar.MinutesPerFloor + ElevatorCar.DoorDwellMinutes);
            Assert.AreEqual(4, shaft.Car.Floor);
            Assert.That(
                shaft.Car.State,
                Is.EqualTo(ElevatorCarState.DoorsOpen).Or.EqualTo(ElevatorCarState.Idle));
            Assert.IsEmpty(shaft.Car.PassengerIds);
        }

        [Test]
        public void Elevator_uses_approach_rate_when_next_floor_is_a_stop()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            system.SetPassengerDestination(1, 1);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

            system.Tick(ElevatorCar.DoorDwellMinutes);
            Assert.Contains(1, shaft.Car.PassengerIds);

            // Next floor is the destination — passing rate alone must not arrive.
            system.Tick(ElevatorCar.MinutesPerPassingFloor);
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);

            system.Tick(ElevatorCar.MinutesPerFloor - ElevatorCar.MinutesPerPassingFloor);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.DoorsOpen, shaft.Car.State);
        }

        [Test]
        public void Router_uses_stairs_when_span_le_3()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(Stairs(), new Vector2Int(0, 0), out _));
            TestPower.Energize(grid);

            var router = new TransitRouter(new StairsPathfinder(), new ElevatorSystem());
            router.Rebuild(grid);

            Assert.IsTrue(router.TryPlanTrip(
                new Vector2Int(5, 0),
                new Vector2Int(5, 1),
                out var legs));
            Assert.AreEqual(1, legs.Count);
            Assert.AreEqual(TransitLegKind.Stairs, legs[0].Kind);
            Assert.Greater(legs[0].Cells.Count, 1);
        }

        [Test]
        public void Router_needs_elevator_when_span_gt_3()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            TestPower.Energize(grid);
            for (var floor = 1; floor <= 4; floor++)
                Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, floor), out _));
                TestPower.Energize(grid);

            var router = new TransitRouter(new StairsPathfinder(), new ElevatorSystem());
            router.Rebuild(grid);
            Assert.IsFalse(router.TryPlanTrip(
                new Vector2Int(5, 0),
                new Vector2Int(5, 4),
                out _));

            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);
            router.Rebuild(grid);

            Assert.IsTrue(router.TryPlanTrip(
                new Vector2Int(5, 0),
                new Vector2Int(5, 4),
                out var legs));
            Assert.AreEqual(
                new[] { TransitLegKind.Walk, TransitLegKind.Elevator, TransitLegKind.Walk },
                legs.Select(leg => leg.Kind));
            Assert.AreEqual(0, legs[1].ElevatorX);
            Assert.AreEqual(0, legs[1].EntryFloor);
            Assert.AreEqual(4, legs[1].ExitFloor);
            CollectionAssert.AreEqual(
                new[] { new Vector2Int(0, 0), new Vector2Int(0, 4) },
                legs[1].Cells);
        }

        [Test]
        public void Resize_elevator_grows_and_shrinks_geometrically()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(5, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.CanResizeElevator(shaft, 0, 4));
            Assert.IsTrue(grid.TryResizeElevator(shaft, 0, 4, out var grown));
            Assert.AreEqual(3, grown);

            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(5, 0), out shaft));
            Assert.IsTrue(grid.CanResizeElevator(shaft, 0, 2));
            Assert.IsTrue(grid.TryResizeElevator(shaft, 0, 2, out var shrunk));
            Assert.AreEqual(-2, shrunk);
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(5, 2), out var top));
            Assert.IsTrue(top.Type.isElevatorShaft);
            Assert.IsFalse(grid.TryGetRoomAt(new Vector2Int(5, 3), out _));
        }

        [Test]
        public void Resize_elevator_rejects_span_below_two()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(5, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryResizeElevator(shaft, 0, 3, out _));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(5, 0), out shaft));
            Assert.IsFalse(grid.CanResizeElevator(shaft, 0, 0));
        }

        [Test]
        public void Shrink_restores_room_built_behind_removed_floors()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryResizeElevator(shaft, 0, 2, out _));
            // 1-wide office sits only behind the shaft cell (no side support needed).
            var behind = ScriptableObject.CreateInstance<RoomTypeSO>();
            behind.id = "office_narrow";
            behind.category = RoomCategory.Office;
            behind.size = Vector2Int.one;
            behind.allowAboveGround = true;
            Assert.IsTrue(grid.TryPlace(behind, new Vector2Int(0, 2), out var office));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 2), out shaft));
            Assert.IsTrue(grid.TryResizeElevator(shaft, 0, 1, out _));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 2), out var restored));
            Assert.AreSame(office, restored);
        }

        [Test]
        public void Maintenance_blocks_enqueue_and_routing_but_drains()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            Assert.IsTrue(system.TryEnqueue(1, 0, 0, ElevatorDirection.Up));
            system.SetPassengerDestination(1, 4);
            Assert.IsTrue(system.TrySetMaintenance(shaft.RoomInstanceId, true));
            Assert.IsFalse(system.TryEnqueue(2, 0, 0, ElevatorDirection.Up));
            Assert.IsNull(system.FindServing(0, 4));

            for (var i = 0; i < 40; i++)
                system.Tick(1f);

            Assert.IsTrue(system.IsDrained(shaft));
        }

        [Test]
        public void Router_skips_maintenance_shaft()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            TestPower.Energize(grid);
            for (var floor = 1; floor <= 4; floor++)
                Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, floor), out _));
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var elevators = new ElevatorSystem();
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            Assert.IsTrue(router.TryPlanTrip(new Vector2Int(5, 0), new Vector2Int(5, 4), out _));

            Assert.IsTrue(elevators.TrySetMaintenance(elevators.Shafts[0].RoomInstanceId, true));
            Assert.IsFalse(router.TryPlanTrip(new Vector2Int(5, 0), new Vector2Int(5, 4), out _));
        }

        [Test]
        public void Correction_window_allows_shrink_toward_previous_bounds()
        {
            var window = new ElevatorCorrectionWindow(7, 0, 1, nowRealtime: 100f);
            Assert.IsTrue(window.AllowsResize(0, 4, 0, 2, 105f));
            Assert.IsTrue(window.AllowsResize(0, 4, 0, 1, 109f));
            Assert.IsFalse(window.AllowsResize(0, 4, 1, 4, 105f));
            Assert.IsFalse(window.AllowsResize(0, 4, 0, 1, 110f));
        }

        [Test]
        public void CanVacateFloors_blocks_when_queue_on_removed_floor()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            Assert.IsTrue(system.TryEnqueue(9, 0, 4, ElevatorDirection.Down));
            Assert.IsFalse(system.CanVacateFloors(shaft, 0, 1));
            Assert.IsTrue(system.CanVacateFloors(shaft, 0, 4));
        }

        [Test]
        public void RemoveFromQueues_also_ejects_car_passengers()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 3, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            shaft.Car.PassengerIds.Add(42);
            system.SetPassengerDestination(42, 3);
            Assert.IsTrue(system.TryEnqueue(42, 0, 0, ElevatorDirection.Up));

            Assert.IsTrue(system.RemoveFromQueues(42));
            Assert.IsFalse(shaft.Car.PassengerIds.Contains(42));
            Assert.AreEqual(-1, system.GetQueueIndex(shaft, 0, ElevatorDirection.Up, 42));
        }

        [Test]
        public void DoorsOpen_ejects_passengers_without_destination()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            shaft.Car.Floor = 0;
            shaft.Car.PassengerIds.Add(7); // ghost — no destination recorded
            Assert.IsTrue(system.TryEnqueue(8, 0, 0, ElevatorDirection.Up));
            system.SetPassengerDestination(8, 2);

            // Idle with a queue forces doors open / board cycle.
            system.Tick(1f);

            Assert.IsFalse(
                shaft.Car.PassengerIds.Contains(7),
                "Ghost passengers without a destination must be ejected on doors open.");
            Assert.LessOrEqual(shaft.Car.Floor, shaft.MaxFloor);
            Assert.GreaterOrEqual(shaft.Car.Floor, shaft.MinFloor);
        }

        [Test]
        public void Moving_clamps_car_inside_shaft_bounds()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            shaft.Car.Floor = shaft.MaxFloor;
            shaft.Car.Direction = ElevatorDirection.Up;
            shaft.Car.State = ElevatorCarState.Moving;
            shaft.Car.StateMinutes = 0f;
            // Ghost passenger keeps PassengerIds non-empty so empty-queue stop logic won't fire.
            shaft.Car.PassengerIds.Add(99);

            system.Tick(ElevatorCar.MinutesPerFloor);

            Assert.AreEqual(shaft.MaxFloor, shaft.Car.Floor);
            Assert.LessOrEqual(shaft.Car.Floor, shaft.MaxFloor);
        }

        [Test]
        public void Stop_approach_continuous_floor_eases()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            system.SetPassengerDestination(1, 1);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

            system.Tick(ElevatorCar.DoorDwellMinutes);
            Assert.Contains(1, shaft.Car.PassengerIds);

            system.Tick(ElevatorCar.MinutesPerFloor * 0.25f);
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.IsTrue(shaft.Car.LegUsesEase);
            Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.25f), shaft.Car.ContinuousFloor, 0.02f);

            system.Tick(ElevatorCar.MinutesPerFloor * 0.25f);
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.IsTrue(shaft.Car.LegUsesEase);
            Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.5f), shaft.Car.ContinuousFloor, 0.02f);
        }

        [Test]
        public void Down_stop_approach_continuous_floor_eases()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            const int startFloor = 4;
            shaft.Car.Floor = startFloor;
            shaft.Car.ContinuousFloor = startFloor;
            shaft.Car.State = ElevatorCarState.Idle;

            system.SetPassengerDestination(1, 3);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, startFloor, ElevatorDirection.Down));

            system.Tick(ElevatorCar.DoorDwellMinutes);
            Assert.Contains(1, shaft.Car.PassengerIds);

            system.Tick(ElevatorCar.MinutesPerFloor * 0.25f);
            Assert.AreEqual(startFloor, shaft.Car.Floor);
            Assert.AreEqual(ElevatorDirection.Down, shaft.Car.Direction);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.IsTrue(shaft.Car.LegUsesEase);
            Assert.AreEqual(
                startFloor - CutawayPresentation.EaseInOutQuad(0.25f),
                shaft.Car.ContinuousFloor,
                0.02f);
        }

        [Test]
        public void Departing_leg_eases_then_later_pass_is_linear()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            system.SetPassengerDestination(1, 4);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

            system.Tick(ElevatorCar.DoorDwellMinutes);
            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.IsTrue(shaft.Car.LegUsesEase);
            Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.25f), shaft.Car.ContinuousFloor, 0.02f);

            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(0, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.IsTrue(shaft.Car.LegUsesEase);
            Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.5f), shaft.Car.ContinuousFloor, 0.02f);

            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.5f);
            Assert.AreEqual(1, shaft.Car.Floor);
            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.IsFalse(shaft.Car.LegUsesEase);
            Assert.AreEqual(1.25f, shaft.Car.ContinuousFloor, 0.02f);

            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.IsFalse(shaft.Car.LegUsesEase);
            Assert.AreEqual(1.5f, shaft.Car.ContinuousFloor, 0.02f);
        }

        [Test]
        public void Later_passing_floor_continuous_floor_is_linear()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
            TestPower.Energize(grid);

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            system.SetPassengerDestination(1, 4);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

            system.Tick(ElevatorCar.DoorDwellMinutes);
            Assert.AreEqual(1, shaft.Car.PassengerIds.Count);

            system.Tick(ElevatorCar.MinutesPerPassingFloor);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);

            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.AreEqual(1.25f, shaft.Car.ContinuousFloor, 0.02f);

            system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.25f);
            Assert.AreEqual(1, shaft.Car.Floor);
            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.AreEqual(1.5f, shaft.Car.ContinuousFloor, 0.02f);
        }
    }
}
