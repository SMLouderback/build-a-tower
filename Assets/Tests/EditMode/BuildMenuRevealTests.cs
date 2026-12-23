using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class BuildMenuRevealTests
    {
        [Test]
        public void Classify_shows_current_and_lower_stars()
        {
            Assert.AreEqual(BuildMenuReveal.State.Available, BuildMenuReveal.Classify(1, 0));
            Assert.AreEqual(BuildMenuReveal.State.Available, BuildMenuReveal.Classify(1, 1));
        }

        [Test]
        public void Classify_teases_only_the_next_star()
        {
            Assert.AreEqual(BuildMenuReveal.State.Teaser, BuildMenuReveal.Classify(1, 2));
            Assert.AreEqual(BuildMenuReveal.State.Hidden, BuildMenuReveal.Classify(1, 3));
            Assert.AreEqual(BuildMenuReveal.State.Hidden, BuildMenuReveal.Classify(0, 2));
        }

        [Test]
        public void IsVisible_includes_available_and_teaser()
        {
            Assert.IsTrue(BuildMenuReveal.IsVisible(1, 1));
            Assert.IsTrue(BuildMenuReveal.IsVisible(1, 2));
            Assert.IsFalse(BuildMenuReveal.IsVisible(1, 3));
        }

        [Test]
        public void IsTeaser_is_true_only_for_next_star()
        {
            Assert.IsFalse(BuildMenuReveal.IsTeaser(1, 1));
            Assert.IsTrue(BuildMenuReveal.IsTeaser(1, 2));
            Assert.IsFalse(BuildMenuReveal.IsTeaser(1, 3));
        }
    }
}