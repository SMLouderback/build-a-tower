using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public static class RoomBubbleLayout
    {
        public static readonly Color PanelColor = new(0.18f, 0.16f, 0.13f, 0.94f);
        public const float MinButtonHeight = 36f;

        public static int StatusLineBudget(
            float availableHeight,
            float statusLineHeight,
            float reservedControlsHeight)
        {
            if (statusLineHeight <= 0f)
                return 0;

            var slack = availableHeight - reservedControlsHeight;
            if (slack <= 0f)
                return 0;

            return Math.Max(0, (int)Mathf.Floor(slack / statusLineHeight));
        }

        public static IReadOnlyList<string> VisibleStatusLines(IReadOnlyList<string> lines, int budget)
        {
            if (lines == null || lines.Count == 0 || budget <= 0)
                return Array.Empty<string>();

            var take = Math.Min(budget, lines.Count);
            var result = new string[take];
            for (var i = 0; i < take; i++)
                result[i] = lines[i];
            return result;
        }
    }
}