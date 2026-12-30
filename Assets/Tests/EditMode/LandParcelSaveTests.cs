using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandParcelSaveTests
    {
        [SetUp]
        public void SetUp() => LandParcel.ResetToStarter();

        [TearDown]
        public void TearDown() => LandParcel.ResetToStarter();

        [Test]
        public void Restore_missing_land_fields_uses_starter_parcel()
        {
            LandParcel.Current.ExpandRight();
            LandParcel.RestoreFromSave(false, 0, 0, 0);
            Assert.AreEqual(-40, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void Restore_saved_parcel_keeps_bought_edges()
        {
            LandParcel.RestoreFromSave(true, -60, 70, 2);
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(70, LandParcel.Current.MaxX);
            Assert.AreEqual(2, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void RestoreFromSave_invalid_min_greater_than_max_uses_starter_parcel()
        {
            LandParcel.RestoreFromSave(true, 10, 5, 3);
            Assert.AreEqual(-40, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
        }
    }
}