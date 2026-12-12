using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Shared IMGUI build chrome placement (tier dock popout aligns with family popout rules).
    /// </summary>
    public static class BuildChromeLayout
    {
        public static Rect PlaceTierDock(Rect buildDockRect, Vector2 tierSize, Vector2 screen, float gap = 4f)
        {
            var side = BuildMenuPopoutLayout.ChooseSide(buildDockRect, tierSize, screen.x, gap);
            var raw = BuildMenuPopoutLayout.Place(buildDockRect, tierSize, side, gap);
            return HudFloatingPanel.SoftClamp(raw, screen.x, screen.y);
        }
    }
}