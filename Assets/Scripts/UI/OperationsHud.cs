using UnityEngine;

namespace BuildATower
{
    public static class OperationsHud
    {
        public const float MinButtonHeight = 36f;
        public const string ClosedLabel = "▶ Operations";
        public const string OpenLabel = "▼ Operations";

        public static string Sentence(SecurityStance stance) =>
            SecurityStanceRules.Sentence(stance);
    }
}