using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class UxPolishP1Tests
    {
        [Test]
        public void Hotkeys_map_pause_speed_tools_and_lenses()
        {
            Assert.AreEqual(TowerHotkeyAction.TogglePause, TowerHotkeys.Resolve(KeyCode.Space));
            Assert.AreEqual(TowerHotkeyAction.Speed1, TowerHotkeys.Resolve(KeyCode.Alpha1));
            Assert.AreEqual(TowerHotkeyAction.Speed5, TowerHotkeys.Resolve(KeyCode.Alpha5));
            Assert.AreEqual(1440f, TowerHotkeys.SpeedForAction(TowerHotkeyAction.Speed5), 0.001f);
            Assert.AreEqual(TowerHotkeyAction.SelectTool, TowerHotkeys.Resolve(KeyCode.V));
            Assert.AreEqual(TowerHotkeyAction.DemolishTool, TowerHotkeys.Resolve(KeyCode.X));
            Assert.AreEqual(TowerHotkeyAction.DemolishTool, TowerHotkeys.Resolve(KeyCode.Delete));
            Assert.AreEqual(TowerHotkeyAction.CycleMapLens, TowerHotkeys.Resolve(KeyCode.M, shiftHeld: false));
            Assert.AreEqual(TowerHotkeyAction.ClearMapLens, TowerHotkeys.Resolve(KeyCode.M, shiftHeld: true));
            Assert.AreEqual(TowerHotkeyAction.ClearMapLens, TowerHotkeys.Resolve(KeyCode.Alpha0));
            Assert.AreEqual(TowerHotkeyAction.ToggleTierDock, TowerHotkeys.Resolve(KeyCode.T));
        }

        [Test]
        public void Map_lens_cycle_wraps_through_all_diagnostic_modes()
        {
            var mode = TowerMapMode.Off;
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Crime, mode);
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Noise, mode);
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Traffic, mode);
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Economic, mode);
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Maintenance, mode);
            mode = TowerHotkeys.NextMapMode(mode);
            Assert.AreEqual(TowerMapMode.Off, mode);
        }

        [Test]
        public void Room_state_visuals_distinguish_blackout_broken_vacant_and_occupied()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "office_upper_standard";
            type.category = RoomCategory.Office;
            type.luxuryBand = LuxuryBand.Upper;
            type.size = new Vector2Int(4, 1);

            var room = new RoomInstance(1, type, Vector2Int.zero, type.size);
            room.Powered = false;
            var blackout = RoomStateVisuals.ApplyRoomState(Color.white, room, occupied: true, time: 0.5f);
            Assert.Less(blackout.r, 0.5f);

            room.Powered = true;
            var occupied = RoomStateVisuals.ApplyRoomState(Color.white, room, occupied: true, time: 0.5f);
            var vacant = RoomStateVisuals.ApplyRoomState(Color.white, room, occupied: false, time: 0.5f);
            Assert.Less(occupied.r, vacant.r);

            room.Condition = 0;
            var broken = RoomStateVisuals.ApplyRoomState(Color.white, room, occupied: true, time: 0.5f);
            Assert.Greater(broken.r, broken.b);

            Object.DestroyImmediate(type);
        }

        [Test]
        public void BuildChromeLayout_PlaceTierDock_prefers_right_with_build_popout_gap()
        {
            var dock = new Rect(500f, 100f, 100f, 300f);
            var tierSize = ClassTierBuildDock.PreferredPanelSize;
            var rect = BuildChromeLayout.PlaceTierDock(dock, tierSize, new Vector2(1200f, 600f), gap: 4f);
            Assert.AreEqual(604f, rect.x, 0.01f);
            Assert.AreEqual(100f, rect.y, 0.01f);
            Assert.AreEqual(tierSize.x, rect.width, 0.01f);
            Assert.AreEqual(tierSize.y, rect.height, 0.01f);
        }

        [Test]
        public void BuildChromeLayout_PlaceTierDock_flips_left_when_right_clips()
        {
            var dock = new Rect(700f, 100f, 100f, 300f);
            var tierSize = ClassTierBuildDock.PreferredPanelSize;
            var rect = BuildChromeLayout.PlaceTierDock(dock, tierSize, new Vector2(800f, 600f), gap: 4f);
            Assert.AreEqual(416f, rect.x, 0.01f);
            Assert.AreEqual(100f, rect.y, 0.01f);
        }
    }
}
