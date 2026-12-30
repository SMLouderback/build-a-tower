using UnityEngine;

namespace BuildATower
{
    public static class PowerHudFormat
    {
        static readonly string[] LevelNumerals = { "I", "II", "III", "IV", "V", "VI" };

        public static string FormatPower(int use, int capacity) => $"Power {use}/{capacity}";

        public static string FormatWater(float pressurePercent) =>
            $"Water {Mathf.RoundToInt(pressurePercent)}%";

        public static string FormatClean(float stored) =>
            $"Clean {Mathf.RoundToInt(stored)}%";

        public static string FormatRoomCost(int cost) => $"Power {cost}";

        public static string FormatPlant(int level, int output) =>
            $"Breaker {LevelLabel(level)} · {output}";

        public static string FormatPump(int level, int supply) =>
            $"Pump {LevelLabel(level)} · {supply}";

        public static string FormatTreatment(int level, int output) =>
            $"Treatment {LevelLabel(level)} · {output}";

        public static string FormatUpgrade(int nextLevel, int days, int fee) =>
            $"Upgrade to {LevelLabel(nextLevel)} · {days} days · ${fee:N0}";

        public static string FormatUpgradeProgress(int nextLevel, float minutesRemaining)
        {
            var minutes = Mathf.Max(0f, minutesRemaining);
            if (minutes >= 1440f)
            {
                var days = Mathf.CeilToInt(minutes / 1440f);
                var dayWord = days == 1 ? "day" : "days";
                return $"Upgrading to {LevelLabel(nextLevel)} · {days} {dayWord} left";
            }

            var hours = Mathf.Max(1, Mathf.CeilToInt(minutes / 60f));
            var hourWord = hours == 1 ? "hour" : "hours";
            return $"Upgrading to {LevelLabel(nextLevel)} · {hours} {hourWord} left";
        }

        static string LevelLabel(int level)
        {
            if (level <= 0)
                return "Built";
            if (level >= 1 && level <= LevelNumerals.Length)
                return LevelNumerals[level - 1];
            return level.ToString();
        }
    }
}
