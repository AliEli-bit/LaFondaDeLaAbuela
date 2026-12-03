using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Fonda.Tests
{
    /// <summary>
    /// Food thrown at a customer: each type takes it the way it takes sauce (the same <see cref="SauceRule"/> values),
    /// with its own line.
    /// </summary>
    public class FoodReactionTests
    {
        static CustomerProfile Load(string type) =>
            AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset");

        [TestCase("Office", SauceReaction.Annoyed)]
        [TestCase("Grandpa", SauceReaction.Indifferent)]
        [TestCase("Child", SauceReaction.Likes)]
        [TestCase("Regular", SauceReaction.Indifferent)]
        [TestCase("Worker", SauceReaction.Annoyed)]
        [TestCase("Student", SauceReaction.Indifferent)]
        [TestCase("Tourist", SauceReaction.Likes)]
        [TestCase("Stingy", SauceReaction.VeryAnnoyed)]
        public void EveryCustomerType_HasAFoodReaction_AndItsOwnLine(string type, SauceReaction expected)
        {
            var profile = Load(type);
            Assert.IsNotNull(profile, type);
            Assert.AreEqual(expected, profile.FoodReaction, type);
            Assert.IsFalse(string.IsNullOrEmpty(profile.FoodLine), type + " has no food line");
            Assert.AreNotEqual(profile.SauceLine, profile.FoodLine, type + " says something of its own about food");
        }

        [Test]
        public void BuilderDefaults_GiveEachType_TheSameReactionToFoodAsToSauce_WithItsOwnLine()
        {
            Assert.AreEqual(8, FondaCoreLoopBuilder.CustomerProfiles.Length);
            foreach (var d in FondaCoreLoopBuilder.CustomerProfiles)
            {
                Assert.AreEqual(d.Sauce, d.Food, d.Type);
                Assert.IsFalse(string.IsNullOrEmpty(d.FoodLine), d.Type);
                Assert.AreNotEqual(d.SauceLine, d.FoodLine, d.Type);
            }
        }

        [Test]
        public void TheProfileAssets_MatchTheBuilderDefaults()
        {
            foreach (var d in FondaCoreLoopBuilder.CustomerProfiles)
            {
                var profile = Load(d.Type);
                Assert.AreEqual(d.Food, profile.FoodReaction, d.Type);
                Assert.AreEqual(d.FoodLine, profile.FoodLine, d.Type);
            }
        }

        [Test]
        public void ANewProfile_DoesNotCareAboutFood()
        {
            var profile = UnityEngine.ScriptableObject.CreateInstance<CustomerProfile>();
            try { Assert.AreEqual(SauceReaction.Indifferent, profile.FoodReaction); }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        // The effects reuse the sauce rule: a pleased customer stays in the combo, an annoyed one breaks it.
        [Test]
        public void OnlyAnnoyedTypes_BreakTheCombo_WhenHitByFood()
        {
            var breakers = FondaCoreLoopBuilder.CustomerProfiles.Where(d => SauceRule.BreaksCombo(d.Food)).Select(d => d.Type);
            CollectionAssert.AreEquivalent(new[] { "Office", "Worker", "Stingy" }, breakers);
        }
    }
}
