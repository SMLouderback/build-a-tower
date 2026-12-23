using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandParcelTests
    {
        [SetUp]
        public void SetUp() => LandParcel.ResetToStarter();

        [TearDown]
        public void TearDown() => LandParcel.ResetToStarter();

        [Test]
        public void Starter_bounds_are_minus_40_to_50()
        {
            Assert.AreEqual(-40, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
            Assert.AreEqual(-40, DirtBand.MinX);
            Assert.AreEqual(50, DirtBand.MaxX);
        }

        [Test]
        public void Left_buy_adds_20_cells_and_increments_count()
        {
            LandParcel.Current.ExpandLeft();
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(1, LandParcel.Current.PurchaseCount);
            Assert.IsTrue(DirtBand.Contains(new UnityEngine.Vector2Int(-60, -1)));
            Assert.IsFalse(DirtBand.Contains(new UnityEngine.Vector2Int(-61, -1)));
        }

        [Test]
        public void Right_buy_adds_20_cells_and_shares_count_with_left()
        {
            LandParcel.Current.ExpandLeft();
            LandParcel.Current.ExpandRight();
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(70, LandParcel.Current.MaxX);
            Assert.AreEqual(2, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void ContainsSpan_rejects_outside_owned_x()
        {
            Assert.IsTrue(LandParcel.Current.ContainsSpan(-5, 40));
            Assert.IsFalse(LandParcel.Current.ContainsSpan(-41, 0));
            Assert.IsFalse(LandParcel.Current.ContainsSpan(0, 51));
        }
    }
}