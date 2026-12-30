using System.Collections;
using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BuildATower.Tests
{
    public sealed class TowerSandboxBuildSmokeTests
    {
        [UnityTest]
        public IEnumerator Lobby_office_stairs_agents_and_bulldoze()
        {
            GameSession.ResetForTests();
            GameSession.EnsureDefault();
            SceneManager.LoadScene("TowerSandbox", LoadSceneMode.Single);
            yield return null;

            var build = Object.FindAnyObjectByType<BuildController>();
            Assert.That(build, Is.Not.Null, "TowerSandbox must contain a BuildController.");
            var hud = Object.FindAnyObjectByType<TowerHudController>();
            Assert.That(hud, Is.Not.Null, "TowerSandbox must contain a TowerHudController.");
            var sim = Object.FindAnyObjectByType<TowerSimulation>();
            Assert.That(sim, Is.Not.Null, "TowerSimulation should auto-attach.");
            // Normal rent is overpriced at 0★ (40% demand). 1★ makes midnight rent reliable.
            sim.Stars.ForceStars(1);

            // Scene UIDocument is inactive; the live HUD is TowerHudController.
            hud.enabled = false;
            hud.enabled = true;
            Assert.That(hud.isActiveAndEnabled, Is.True, "TowerHudController must survive disable and re-enable.");

            var office = Resources.FindObjectsOfTypeAll<RoomTypeSO>()
                .First(room => room.id == OfficeLuxury.BaseId);
            var stairs = Resources.FindObjectsOfTypeAll<RoomTypeSO>()
                .First(room => room.id == "stairs");
            var startingFunds = build.Wallet.Balance;
            var officeCell = new Vector2Int(0, 1);

            build.SelectLobbyTool();
            Assert.That(build.TryPlaceLobby(0, 20), Is.True);
            var afterLobby = build.Wallet.Balance;
            Assert.That(afterLobby, Is.LessThan(startingFunds));
            Assert.That(
                build.SelectedRoomType,
                Is.Not.Null.And.Matches<RoomTypeSO>(t => t.isLobby),
                "Lobby tool must stay selected after placing a lobby section.");

            build.SetRoomType(office);
            Assert.That(
                build.TryPlaceSelected(officeCell),
                Is.True,
                "Small office should place on floor 1. Help: " + build.HelpText);

            build.SetRoomType(stairs);
            Assert.That(build.TryPlaceSelected(new Vector2Int(0, 0)), Is.True);
            Assert.That(build.Grid.TryGetRoomAt(new Vector2Int(0, 0), out var at), Is.True);
            Assert.That(at.Type.isStairs, Is.True);

            yield return null;
            Assert.That(sim.Agents.Agents.Count, Is.GreaterThan(0));
            Assert.That(sim.Clock, Is.Not.Null);
            Assert.That(
                sim.Pathfinder.TryFindPath(new Vector2Int(5, 0), officeCell, out _),
                Is.True,
                "Stairs should connect the lobby to floor 1.");
            RoomInstance officeRoom = null;
            foreach (var room in build.Grid.Rooms)
            {
                if (room?.Type != null && room.Type.id == OfficeLuxury.BaseId)
                {
                    officeRoom = room;
                    break;
                }
            }
            Assert.That(officeRoom, Is.Not.Null, "Floor 1 should hold the small office.");
            for (var i = 0; i < 30 && (!officeRoom.Powered || !OfficeHasHomeAgent(sim, officeRoom)); i++)
                yield return null;
            Assert.That(officeRoom.Powered, Is.True, "Office must be powered before midnight rent.");
            Assert.That(OfficeHasHomeAgent(sim, officeRoom), Is.True, "Office must have a home worker before midnight rent.");

            var beforeMidnight = build.Wallet.Balance;
            sim.Economy.OnNewDay(
                build.Grid,
                sim.Agents.Agents,
                build.Wallet,
                currentStars: sim.Stars.CurrentStars);
            Assert.That(sim.Economy.LastIncome, Is.GreaterThan(0), "Occupied office should pay rent at midnight.");
            Assert.That(build.Wallet.Balance, Is.GreaterThan(beforeMidnight));

            // Cell (0,1) is owned by stairs; bulldoze an uncovered office cell.
            Assert.That(build.TryDemolishAt(new Vector2Int(2, 1)), Is.True);
            var officeStillPresent = false;
            foreach (var room in build.Grid.Rooms)
            {
                if (room?.Type != null && room.Type.id == OfficeLuxury.BaseId)
                {
                    officeStillPresent = true;
                    break;
                }
            }
            Assert.That(officeStillPresent, Is.False, "Bulldoze should remove the small office.");
        }

        [UnityTest]
        public IEnumerator Elevator_place_extend_and_route_beyond_stairs()
        {
            GameSession.ResetForTests();
            GameSession.EnsureDefault();
            SceneManager.LoadScene("TowerSandbox", LoadSceneMode.Single);
            yield return null;

            var build = Object.FindAnyObjectByType<BuildController>();
            Assert.That(build, Is.Not.Null, "TowerSandbox must contain a BuildController.");
            var sim = Object.FindAnyObjectByType<TowerSimulation>();
            Assert.That(sim, Is.Not.Null, "TowerSimulation should auto-attach.");

            var elevator = Resources.FindObjectsOfTypeAll<RoomTypeSO>()
                .First(room => room.id == "elevator_normal");

            Assert.That(build.TryPlaceLobby(0, 20), Is.True);

            Assert.That(
                sim.Router.TryPlanTrip(new Vector2Int(5, 0), new Vector2Int(5, 4), out _),
                Is.False,
                "A 4-floor trip should not route before any shaft exists.");

            sim.Stars.ForceStars(1);
            build.SetRoomType(elevator);
            Assert.That(build.TryPlaceSelected(new Vector2Int(5, 0)), Is.True);
            Assert.That(build.Grid.TryGetRoomAt(new Vector2Int(5, 0), out var shaftCell), Is.True);
            Assert.That(shaftCell.Type.isElevatorShaft, Is.True);

            Assert.That(build.TryExtendElevator(shaftCell, 0, 4), Is.True);
            Assert.That(build.Grid.TryGetRoomAt(new Vector2Int(5, 4), out var top), Is.True);
            Assert.That(top.Type.isElevatorShaft, Is.True);

            yield return null;
            Assert.That(
                sim.Router.TryPlanTrip(new Vector2Int(5, 0), new Vector2Int(5, 4), out var legs),
                Is.True,
                "The extended shaft should let a 4-floor trip route.");
            Assert.That(
                legs.Any(leg => leg.Kind == TransitLegKind.Elevator),
                Is.True,
                "A trip taller than the stairs span must include an elevator leg.");
        }

        static bool OfficeHasHomeAgent(TowerSimulation sim, RoomInstance office)
        {
            foreach (var agent in sim.Agents.Agents)
            {
                if (agent != null && agent.HomeRoom == office)
                    return true;
            }

            return false;
        }
    }
}
