// Ephemeral Unity MCP script: ForceStars + lay out all offices / hotels / condos
// for visual QA without grinding star unlocks.
//
// Floors: lobby @0, offices @1, hotels @2, condos @3.
// One scaffold cell between each room; remaining lobby span filled with scaffold
// so upper floors have continuous support.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildATower;
using UnityEngine;

public static class AllRoomsGalleryLayout
{
    // Catalog living rooms only (exclude premium_* / legacy menu ids).
    static readonly string[] Offices =
    {
        "office_micro",
        "office_studio",
        "office_base",
        "office_mid_standard",
        "office_mid_clinic",
        "office_mid_team",
        "office_upper_standard",
        "office_upper_corner",
        "office_upper_floor",
    };

    static readonly string[] Hotels =
    {
        "hotel_base",
        "hotel_accessible",
        "hotel_mid_standard",
        "hotel_mid_extended",
        "hotel_studio",
        "hotel_junior_suite",
        "hotel_upper_standard",
        "hotel_upper_king",
        "hotel_upper_suite",
    };

    static readonly string[] Condos =
    {
        "condo_studio",
        "condo_alcove",
        "condo_base",
        "condo_mid_standard",
        "condo_mid_loft",
        "condo_mid_family",
        "condo_upper_standard",
        "condo_upper_corner",
        "condo_upper_penthouse",
    };

    public static string Run()
    {
        if (!UnityEditor.EditorApplication.isPlaying)
            return "FAIL: enter play mode first";

        var build = Object.FindAnyObjectByType<BuildController>();
        if (build == null)
            return "FAIL: no BuildController (open TowerSandbox)";

        var sim = Object.FindAnyObjectByType<TowerSimulation>();
        if (sim == null)
            return "FAIL: no TowerSimulation";

        build.InitializeTower();
        sim = Object.FindAnyObjectByType<TowerSimulation>();
        if (sim?.Stars == null)
            return "FAIL: Stars missing after InitializeTower";

        sim.Stars.ForceStars(5);
        build.Wallet.RestoreBalance(50_000_000);

        var registry = RoomTypeRegistry.Create(build, build.Grid);
        var officeTypes = ResolveAll(registry, Offices);
        var hotelTypes = ResolveAll(registry, Hotels);
        var condoTypes = ResolveAll(registry, Condos);
        if (officeTypes.Count != Offices.Length ||
            hotelTypes.Count != Hotels.Length ||
            condoTypes.Count != Condos.Length)
        {
            return $"FAIL: resolve counts o/h/c={officeTypes.Count}/{hotelTypes.Count}/{condoTypes.Count}";
        }

        var officeW = RowWidth(officeTypes);
        var hotelW = RowWidth(hotelTypes);
        var condoW = RowWidth(condoTypes);
        var span = Mathf.Max(officeW, Mathf.Max(hotelW, condoW));
        var lobbyMin = 0;
        var lobbyMax = span - 1;

        if (!build.TryPlaceLobby(lobbyMin, lobbyMax))
            return $"FAIL: TryPlaceLobby({lobbyMin},{lobbyMax})";

        var placed = new List<string>();
        var failed = new List<string>();

        // Continuous scaffold decks (tool must be Scaffold), then rooms punch through.
        FillScaffoldFloor(build, 1, lobbyMin, lobbyMax, failed);
        PlaceRow(build, sim, officeTypes, floor: 1, startX: 0, placed, failed);

        FillScaffoldFloor(build, 2, lobbyMin, lobbyMax, failed);
        PlaceRow(build, sim, hotelTypes, floor: 2, startX: 0, placed, failed);

        FillScaffoldFloor(build, 3, lobbyMin, lobbyMax, failed);
        PlaceRow(build, sim, condoTypes, floor: 3, startX: 0, placed, failed);

        // Transit lobby→floor 3 + basement breaker capacity, then energize/fill.
        // Stairs are 2 wide — park at the right edge of the lobby span.
        var stairX = Mathf.Max(lobbyMin, lobbyMax - 1);
        PlaceStairsStack(build, sim, registry, stairX, placed, failed);
        PlaceBreakerRooms(build, sim, registry, lobbyMin, count: 1, placed, failed);
        sim.Power();
        FrameAndRepaint(build);

        var powered = 0;
        var living = 0;
        foreach (var room in build.Grid.Rooms)
        {
            if (room?.Type == null || room.Type.isScaffolding) continue;
            if (room.Type.category is not (RoomCategory.Office or RoomCategory.Hotel or RoomCategory.Condo))
                continue;
            living++;
            if (room.Powered) powered++;
        }

        var sb = new StringBuilder();
        sb.Append("OK gallery");
        sb.Append(" lobby=").Append(lobbyMin).Append("..").Append(lobbyMax);
        sb.Append(" spans o/h/c=").Append(officeW).Append('/').Append(hotelW).Append('/').Append(condoW);
        sb.Append(" living_powered=").Append(powered).Append('/').Append(living);
        sb.Append(" placed=").Append(placed.Count);
        sb.Append(" [").Append(string.Join(", ", placed)).Append(']');
        if (failed.Count > 0)
            sb.Append(" FAILED=[").Append(string.Join("; ", failed)).Append(']');
        return sb.ToString();
    }

    static void PlaceStairsStack(
        BuildController build,
        TowerSimulation sim,
        RoomTypeRegistry registry,
        int stairX,
        List<string> placed,
        List<string> failed)
    {
        if (!registry.TryResolve("stairs", out var stairs) || stairs == null)
        {
            failed.Add("stairs: unresolved");
            return;
        }

        // 2×2 stacks at y=0,1,2 cover lobby through condo floor.
        foreach (var y in new[] { 0, 1, 2 })
        {
            if (sim.Stars != null && !sim.Stars.CanBuild(stairs))
            {
                failed.Add($"stairs@({stairX},{y}): stars");
                continue;
            }

            build.SetRoomType(stairs);
            if (!build.TryPlaceSelected(new Vector2Int(stairX, y)))
            {
                failed.Add($"stairs@({stairX},{y}): CanPlace");
                continue;
            }

            placed.Add($"stairs@({stairX},{y})");
        }
    }

    static void PlaceBreakerRooms(
        BuildController build,
        TowerSimulation sim,
        RoomTypeRegistry registry,
        int startX,
        int count,
        List<string> placed,
        List<string> failed)
    {
        if (!registry.TryResolve("service_power", out var plant) || plant == null)
        {
            failed.Add("service_power: unresolved");
            return;
        }

        var width = Mathf.Max(1, plant.size.x);
        var x = startX;
        for (var i = 0; i < count; i++)
        {
            if (sim.Stars != null && !sim.Stars.CanBuild(plant))
            {
                failed.Add($"service_power@({x},-1): stars");
                break;
            }

            build.SetRoomType(plant);
            if (!build.TryPlaceSelected(new Vector2Int(x, -1)))
            {
                failed.Add($"service_power@({x},-1): CanPlace");
                x += width;
                continue;
            }

            placed.Add($"service_power@({x},-1)");
            x += width;
        }
    }

    static List<RoomTypeSO> ResolveAll(RoomTypeRegistry registry, string[] ids)
    {
        var list = new List<RoomTypeSO>(ids.Length);
        foreach (var id in ids)
        {
            if (!registry.TryResolve(id, out var type) || type == null)
                continue;
            list.Add(type);
        }
        return list;
    }

    static int RowWidth(List<RoomTypeSO> types)
    {
        var w = 0;
        for (var i = 0; i < types.Count; i++)
        {
            w += Mathf.Max(1, types[i].size.x);
            if (i < types.Count - 1)
                w += 1; // scaffold gap
        }
        return w;
    }

    static void FillScaffoldFloor(
        BuildController build,
        int floor,
        int minX,
        int maxX,
        List<string> failed)
    {
        build.SelectScaffoldTool();
        for (var x = minX; x <= maxX; x++)
        {
            var cell = new Vector2Int(x, floor);
            if (build.Grid.TryGetRoomAt(cell, out _))
                continue;
            // Prefer controller path (wallet + paint); fall back to grid if tool gate flakes.
            if (build.TryPlaceScaffoldAt(cell))
                continue;
            if (build.Grid.TryPlaceScaffold(cell, out var room))
            {
                var view = Object.FindAnyObjectByType<TilemapTowerView>();
                view?.PaintRoom(room);
                continue;
            }

            failed.Add($"scaffold@({x},{floor})");
        }
    }

    static void PlaceRow(
        BuildController build,
        TowerSimulation sim,
        List<RoomTypeSO> types,
        int floor,
        int startX,
        List<string> placed,
        List<string> failed)
    {
        var x = startX;
        for (var i = 0; i < types.Count; i++)
        {
            var type = types[i];
            var w = Mathf.Max(1, type.size.x);
            if (sim.Stars != null && !sim.Stars.CanBuild(type))
            {
                failed.Add($"{type.id}@({x},{floor}): stars");
                x += w + 1;
                continue;
            }

            build.SetRoomType(type);
            if (!build.TryPlaceSelected(new Vector2Int(x, floor)))
            {
                failed.Add($"{type.id}@({x},{floor}): CanPlace");
                x += w + 1;
                continue;
            }

            placed.Add($"{type.id}@({x},{floor})");
            x += w;
            if (i < types.Count - 1)
                x += 1; // leave / keep the scaffold gap
        }
    }

    static void FrameAndRepaint(BuildController build)
    {
        var cam = Camera.main;
        if (cam != null && build?.Grid != null)
        {
            var rooms = build.Grid.Rooms.Where(r => r?.Type != null && !r.Type.isScaffolding).ToList();
            if (rooms.Count > 0)
            {
                var minX = rooms.Min(r => r.Origin.x);
                var maxX = rooms.Max(r => r.Origin.x + r.Size.x);
                var minY = rooms.Min(r => r.Origin.y);
                var maxY = rooms.Max(r => r.Origin.y + r.Size.y);
                var cx = (minX + maxX) * 0.5f;
                var cy = (minY + maxY) * 0.5f;
                var spanX = Mathf.Max(8f, maxX - minX + 4f);
                var spanY = Mathf.Max(6f, maxY - minY + 4f);
                var halfH = Mathf.Max(spanY * 0.55f, spanX * 0.35f);
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Clamp(halfH, 6f, 48f);
                var p = cam.transform.position;
                cam.transform.position = new Vector3(cx, cy, p.z);
            }
        }

        var view = Object.FindAnyObjectByType<TilemapTowerView>();
        if (view != null && build.Grid != null)
        {
            foreach (var room in build.Grid.Rooms)
                view.PaintRoom(room);
        }
    }
}
