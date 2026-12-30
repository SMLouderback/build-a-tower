using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Always-visible land price and Buy control while a For Sale sign is selected.
    /// The floating Info panel can sit off-screen, so this sits above the bottom status bar.
    /// </summary>
    public sealed class LandBuyHud : MonoBehaviour
    {
        const float Width = 280f;
        const float Height = 36f;

        public static LandBuyHud Ensure(BuildController build)
        {
            if (build == null) return null;
            var hud = build.GetComponent<LandBuyHud>();
            if (hud == null)
                hud = build.gameObject.AddComponent<LandBuyHud>();
            return hud;
        }

        void OnGUI()
        {
            var build = GetComponent<BuildController>();
            if (build == null || !build.HasLandSelection) return;

            var barH = 62f;
            var rect = new Rect(12f, Screen.height - barH - Height - 16f, Width, Height);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(
                new Rect(rect.x + 8f, rect.y + 8f, 180f, 20f),
                $"Land ${build.NextLandPrice:N0}");
            if (GUI.Button(new Rect(rect.xMax - 78f, rect.y + 6f, 70f, 24f), "Buy"))
                build.TryBuySelectedLand();
        }
    }
}
