using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class RoomBubbleLayoutTests
    {
        [Test]
        public void Status_lines_drop_from_the_bottom_and_controls_keep_their_budget()
        {
            var lines = new[] { "Name", "Rent", "Warning", "Conference" };
            Assert.AreEqual(2, RoomBubbleLayout.StatusLineBudget(100f, 20f, 60f));
            var shown = RoomBubbleLayout.VisibleStatusLines(lines, 2);
            CollectionAssert.AreEqual(new[] { "Name", "Rent" }, shown);
            Assert.AreEqual(0, RoomBubbleLayout.StatusLineBudget(50f, 20f, 60f));
            Assert.GreaterOrEqual(RoomBubbleLayout.MinButtonHeight, 36f);
        }
    }
}