using UnityEngine;

namespace BuildATower
{
    public enum TowerHotkeyAction
    {
        None,
        TogglePause,
        Speed1,
        Speed2,
        Speed3,
        Speed4,
        Speed5,
        SelectTool,
        DemolishTool,
        CycleMapLens,
        ClearMapLens,
        ToggleTierDock
    }

    /// <summary>
    /// Pure keyboard-shortcut mapping for live tower play.
    /// Kept stateless so it can be unit-tested in EditMode without an Input loop.
    /// </summary>
    public static class TowerHotkeys
    {
        public static readonly float[] SpeedPresets = { 1f, 5f, 60f, 360f, 1440f };

        static readonly TowerMapMode[] LensCycle =
        {
            TowerMapMode.Off,
            TowerMapMode.Crime,
            TowerMapMode.Noise,
            TowerMapMode.Traffic,
            TowerMapMode.Economic,
            TowerMapMode.Maintenance
        };

        public static TowerHotkeyAction Resolve(KeyCode key, bool shiftHeld = false) => key switch
        {
            KeyCode.Space => TowerHotkeyAction.TogglePause,
            KeyCode.Alpha1 or KeyCode.Keypad1 => TowerHotkeyAction.Speed1,
            KeyCode.Alpha2 or KeyCode.Keypad2 => TowerHotkeyAction.Speed2,
            KeyCode.Alpha3 or KeyCode.Keypad3 => TowerHotkeyAction.Speed3,
            KeyCode.Alpha4 or KeyCode.Keypad4 => TowerHotkeyAction.Speed4,
            KeyCode.Alpha5 or KeyCode.Keypad5 => TowerHotkeyAction.Speed5,
            KeyCode.V => TowerHotkeyAction.SelectTool,
            KeyCode.X or KeyCode.Delete => TowerHotkeyAction.DemolishTool,
            KeyCode.M => shiftHeld ? TowerHotkeyAction.ClearMapLens : TowerHotkeyAction.CycleMapLens,
            KeyCode.Alpha0 or KeyCode.Keypad0 => TowerHotkeyAction.ClearMapLens,
            KeyCode.T => TowerHotkeyAction.ToggleTierDock,
            _ => TowerHotkeyAction.None
        };

        public static float SpeedForAction(TowerHotkeyAction action) => action switch
        {
            TowerHotkeyAction.Speed1 => SpeedPresets[0],
            TowerHotkeyAction.Speed2 => SpeedPresets[1],
            TowerHotkeyAction.Speed3 => SpeedPresets[2],
            TowerHotkeyAction.Speed4 => SpeedPresets[3],
            TowerHotkeyAction.Speed5 => SpeedPresets[4],
            _ => 0f
        };

        public static TowerMapMode NextMapMode(TowerMapMode current)
        {
            for (var i = 0; i < LensCycle.Length; i++)
            {
                if (LensCycle[i] == current)
                    return LensCycle[(i + 1) % LensCycle.Length];
            }

            return TowerMapMode.Crime;
        }
    }
}
