using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Bottom status-bar copy and money colors. IMGUI draws these strings directly.
    /// </summary>
    public static class BottomHudFormat
    {
        public static readonly Color PositiveMoney = new Color(0.25f, 0.85f, 0.40f);
        public static readonly Color NegativeMoney = new Color(0.95f, 0.32f, 0.28f);
        public static readonly Color NeutralMoney = Color.white;

        public const int SaveFontSize = 16;

        public static string FormatSave(int balance) => $"Cash ${balance:N0}";

        public static string FormatCrime(float averageCrime) =>
            $"Crime {Mathf.RoundToInt(averageCrime)}";

        public static string FormatIncome(int income) => $"+${income:N0}";

        public static string FormatExpense(int expense) => $"-${expense:N0}";

        public static string FormatAverageProfit(float averageDailyProfit) =>
            $"Avg ${averageDailyProfit:N0}/d";

        public static Color ColorForSignedMoney(float amount)
        {
            if (amount > 0f) return PositiveMoney;
            if (amount < 0f) return NegativeMoney;
            return NeutralMoney;
        }

        public static Color IncomeColor(int income) =>
            income > 0 ? PositiveMoney : NeutralMoney;

        public static Color ExpenseColor(int expense) =>
            expense > 0 ? NegativeMoney : NeutralMoney;
    }
}
