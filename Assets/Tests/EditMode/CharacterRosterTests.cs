using NUnit.Framework;

namespace BuildATower.Tests
{
    public class CharacterRosterTests
    {
        [TestCase(CharacterClass.OfficeWorker)]
        [TestCase(CharacterClass.HotelGuest)]
        [TestCase(CharacterClass.CondoResident)]
        [TestCase(CharacterClass.StreetVisitor)]
        [TestCase(CharacterClass.EventVisitor)]
        public void Each_class_has_one_pattern_per_sprite(CharacterClass kind)
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            var count = CharacterRoster.CountFor(kind);
            for (var i = 0; i < count; i++)
            {
                var variant = CharacterRoster.VariantId(kind, i);
                var pattern = CharacterRoster.PatternFor(kind, i);
                Assert.IsFalse(string.IsNullOrEmpty(variant));
                Assert.IsFalse(string.IsNullOrEmpty(pattern.Id));
                Assert.Greater(pattern.Speed, 0f);
                Assert.Greater(pattern.Span, 0f);
                Assert.IsTrue(ids.Add(pattern.Id), pattern.Id);
            }

            Assert.AreEqual(count, ids.Count);
        }
    }
}
