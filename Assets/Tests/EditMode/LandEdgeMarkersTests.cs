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
    }
}
