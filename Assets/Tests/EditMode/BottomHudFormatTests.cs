using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class BottomHudFormatTests
    {
        [Test]
        public void FormatSave_uses_thousands_separator()
        {
            Assert.AreEqual("Cash $12,500", BottomHudFormat.FormatSave(12500));
            Assert.AreEqual("Cash $0", BottomHudFormat.FormatSave(0));
        }

        [Test]
        public void FormatCrime_rounds_to_nearest_integer()
        {
            Assert.AreEqual("Crime 12", BottomHudFormat.FormatCrime(12.4f));
            Assert.AreEqual("Crime 13", BottomHudFormat.FormatCrime(12.6f));
        }

        [Test]
        public void FormatIncome_prefixes_positive_dollar_amount()
        {
            Assert.AreEqual("+$1,250", BottomHudFormat.FormatIncome(1250));
            Assert.AreEqual("+$0", BottomHudFormat.FormatIncome(0));
        }

        [Test]
        public void FormatExpense_prefixes_negative_dollar_amount()
        {
            Assert.AreEqual("-$800", BottomHudFormat.FormatExpense(800));
            Assert.AreEqual("-$0", BottomHudFormat.FormatExpense(0));
        }

        [Test]
        public void FormatAverageProfit_shows_daily_average()
        {
            Assert.AreEqual("Avg $3,400/d", BottomHudFormat.FormatAverageProfit(3400f));
            Assert.AreEqual("Avg $0/d", BottomHudFormat.FormatAverageProfit(0f));
        }

        [Test]
        public void ColorForSignedMoney_uses_positive_negative_and_neutral()
        {
            Assert.AreEqual(BottomHudFormat.PositiveMoney, BottomHudFormat.ColorForSignedMoney(1f));
            Assert.AreEqual(BottomHudFormat.NegativeMoney, BottomHudFormat.ColorForSignedMoney(-1f));
            Assert.AreEqual(BottomHudFormat.NeutralMoney, BottomHudFormat.ColorForSignedMoney(0f));
        }

        [Test]
        public void IncomeColor_positive_is_greenish_zero_is_white()
        {
            Assert.AreEqual(BottomHudFormat.NeutralMoney, BottomHudFormat.IncomeColor(0));
            Assert.AreEqual(BottomHudFormat.PositiveMoney, BottomHudFormat.IncomeColor(10));
        }

        [Test]
        public void ExpenseColor_positive_is_reddish_zero_is_white()
        {
            Assert.AreEqual(BottomHudFormat.NeutralMoney, BottomHudFormat.ExpenseColor(0));
            Assert.AreEqual(BottomHudFormat.NegativeMoney, BottomHudFormat.ExpenseColor(10));
        }

        [Test]
        public void SaveFontSize_is_sixteen()
        {
            Assert.AreEqual(16, BottomHudFormat.SaveFontSize);
        }
    }
}