using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class LandEdgeMarkersTests
    {
        [SetUp]
        public void SetUp() => LandParcel.ResetToStarter();

        [Test]
        public void LeftSignPosition_AtMinXMinusHalf()
        {
            Assert.AreEqual(new Vector3(-40.5f, 0f, 0f), LandEdgeMarkers.LeftSignPosition());
        }

        [Test]
        public void RightSignPosition_AtMaxXPlusHalf()
        {
            Assert.AreEqual(new Vector3(50.5f, 0f, 0f), LandEdgeMarkers.RightSignPosition());
        }

        [Test]
        public void Positions_follow_parcel_after_left_buy()
        {
            LandParcel.Current.ExpandLeft();
            Assert.AreEqual(new Vector3(-60.5f, 0f, 0f), LandEdgeMarkers.LeftSignPosition());
            Assert.AreEqual(new Vector3(50.5f, 0f, 0f), LandEdgeMarkers.RightSignPosition());
            LandParcel.ResetToStarter();
        }

        [Test]
        public void TryHit_selects_left_sign_near_starter_edge()
        {
            Assert.IsTrue(LandEdgeMarkers.TryHit(new Vector3(-40.5f, 0.4f, 0f), out var side));
            Assert.AreEqual(LandSide.Left, side);
        }

        [Test]
        public void TryHit_selects_right_sign_near_starter_edge()
        {
            LandParcel.ResetToStarter();
            Assert.IsTrue(LandEdgeMarkers.TryHit(new Vector3(50.5f, 0.4f, 0f), out var side));
            Assert.AreEqual(LandSide.Right, side);
        }
    }
}
