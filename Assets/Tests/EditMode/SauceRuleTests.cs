using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Fonda.Tests
{
    public class SauceRuleTests
    {
        [TestCase(SauceReaction.Likes, 5f)]
        [TestCase(SauceReaction.Indifferent, 0f)]
        [TestCase(SauceReaction.Annoyed, -5f)]
        [TestCase(SauceReaction.VeryAnnoyed, -10f)]
        public void Patience_ChangesByTheShareOfTheMaximum(SauceReaction reaction, float expected)
        {
            Assert.AreEqual(expected, SauceRule.PatienceChange(reaction, 25f), 1e-4f);
        }

        [TestCase(SauceReaction.Likes, 1.25f)]
        [TestCase(SauceReaction.Indifferent, 1f)]
        [TestCase(SauceReaction.Annoyed, 0.75f)]
        [TestCase(SauceReaction.VeryAnnoyed, 0.5f)]
        public void Tip_IsMultipliedByTheReaction(SauceReaction reaction, float expected)
        {
            Assert.AreEqual(expected, SauceRule.TipMultiplier(reaction), 1e-4f);
        }

        [Test]
        public void ABalance_OverridesTheDefaults()
        {
            var balance = new SauceBalance { likesPatience = 0.5f, annoyedPatience = 0.1f, veryAnnoyedPatience = 0.3f,
                likesTip = 2f, annoyedTip = 0.9f, veryAnnoyedTip = 0.25f };

            Assert.AreEqual(10f, SauceRule.PatienceChange(SauceReaction.Likes, 20f, balance), 1e-4f);
            Assert.AreEqual(-2f, SauceRule.PatienceChange(SauceReaction.Annoyed, 20f, balance), 1e-4f);
            Assert.AreEqual(-6f, SauceRule.PatienceChange(SauceReaction.VeryAnnoyed, 20f, balance), 1e-4f);
            Assert.AreEqual(0f, SauceRule.PatienceChange(SauceReaction.Indifferent, 20f, balance), 1e-4f);
            Assert.AreEqual(2f, SauceRule.TipMultiplier(SauceReaction.Likes, balance), 1e-4f);
            Assert.AreEqual(0.9f, SauceRule.TipMultiplier(SauceReaction.Annoyed, balance), 1e-4f);
            Assert.AreEqual(0.25f, SauceRule.TipMultiplier(SauceReaction.VeryAnnoyed, balance), 1e-4f);
            Assert.AreEqual(1f, SauceRule.TipMultiplier(SauceReaction.Indifferent, balance), 1e-4f);
        }

        [Test]
        public void TheShiftSettings_StartWithTheGddSauceValues()
        {
            var settings = AssetDatabase.LoadAssetAtPath<DifficultySettings>("Assets/Data/DifficultySettings.asset");
            Assert.IsNotNull(settings);
            var sauce = settings.Sauce;
            Assert.IsNotNull(sauce);
            Assert.AreEqual(SauceRule.LikesPatience, sauce.likesPatience, 1e-4f);
            Assert.AreEqual(SauceRule.AnnoyedPatience, sauce.annoyedPatience, 1e-4f);
            Assert.AreEqual(SauceRule.VeryAnnoyedPatience, sauce.veryAnnoyedPatience, 1e-4f);
            Assert.AreEqual(SauceRule.LikesTip, sauce.likesTip, 1e-4f);
            Assert.AreEqual(SauceRule.AnnoyedTip, sauce.annoyedTip, 1e-4f);
            Assert.AreEqual(SauceRule.VeryAnnoyedTip, sauce.veryAnnoyedTip, 1e-4f);
        }

        [Test]
        public void OnlyAnnoyedCustomers_BreakTheCombo()
        {
            Assert.IsFalse(SauceRule.BreaksCombo(SauceReaction.Likes));
            Assert.IsFalse(SauceRule.BreaksCombo(SauceReaction.Indifferent));
            Assert.IsTrue(SauceRule.BreaksCombo(SauceReaction.Annoyed));
            Assert.IsTrue(SauceRule.BreaksCombo(SauceReaction.VeryAnnoyed));
        }

        [TestCase(1, 1.25f, 1)]
        [TestCase(2, 1.25f, 3)]
        [TestCase(3, 1.25f, 4)]
        [TestCase(1, 0.75f, 1)]
        [TestCase(2, 0.75f, 1)]
        [TestCase(3, 0.75f, 2)]
        [TestCase(1, 0.5f, 0)]
        [TestCase(3, 0.5f, 1)]
        [TestCase(2, 1f, 2)]
        [TestCase(0, 1.25f, 0)]
        public void Coins_AreScaledAndRounded_TowardsTheMultipliersDirection(int coins, float multiplier, int expected)
        {
            Assert.AreEqual(expected, SauceRule.ScaleCoins(coins, multiplier));
        }

        [Test]
        public void Cycle_AddPatience_StaysBetweenZeroAndTheMaximum_AndOnlyWhileWaiting()
        {
            var cycle = new CustomerCycle(20f, 3f);
            cycle.AddPatience(5f);
            Assert.AreEqual(20f, cycle.Patience, "not seated yet: nothing changes");

            cycle.Sit();
            cycle.Tick(10f);
            cycle.AddPatience(4f);
            Assert.AreEqual(14f, cycle.Patience, 1e-4f);
            cycle.AddPatience(100f);
            Assert.AreEqual(20f, cycle.Patience, 1e-4f, "never above the maximum");
            cycle.AddPatience(-100f);
            Assert.AreEqual(0f, cycle.Patience, 1e-4f, "never below zero");
            cycle.Tick(0.1f);
            Assert.AreEqual(CustomerState.Leaving, cycle.State, "with no patience left the customer leaves angry");
            Assert.IsTrue(cycle.LeftAngry);
        }

        [Test]
        public void Cycle_AddPatience_DoesNothingOnceServed()
        {
            var cycle = new CustomerCycle(20f, 3f);
            cycle.Sit();
            cycle.Tick(5f);
            cycle.Serve();

            cycle.AddPatience(-10f);

            Assert.AreEqual(15f, cycle.Patience, 1e-4f);
        }

        [Test]
        public void Seat_LeaveTip_AppliesTheMultiplier_BeforeTheComboBonus()
        {
            var root = new GameObject("Root");
            try
            {
                var seat = new GameObject("Seat").AddComponent<BarSeat>();
                seat.transform.SetParent(root.transform);
                var spot = new GameObject("CoinSpot").transform;
                spot.SetParent(root.transform);
                var prefab = new GameObject("Coin");
                prefab.transform.SetParent(root.transform);
                prefab.AddComponent<Rigidbody>();
                prefab.AddComponent<XRGrabInteractable>();
                var so = new SerializedObject(seat);
                so.FindProperty("coinSpot").objectReferenceValue = spot;
                so.FindProperty("coinPrefab").objectReferenceValue = prefab.AddComponent<TipCoin>();
                so.ApplyModifiedPropertiesWithoutUndo();

                var served = new CustomerCycle(25f, 3f);
                served.Sit();
                served.Serve(); // full patience: the 3 coins of the default range

                var pleased = seat.LeaveTip(served, 1, null, SauceRule.LikesTip);
                foreach (var c in pleased) c.transform.SetParent(root.transform);
                Assert.AreEqual(5, pleased.Count, "3 × 1.25 = 4, plus 1 for the combo");

                var annoyed = seat.LeaveTip(served, 1, null, SauceRule.VeryAnnoyedTip);
                foreach (var c in annoyed) c.transform.SetParent(root.transform);
                Assert.AreEqual(2, annoyed.Count, "3 × 0.5 = 1, plus 1 for the combo");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EveryCustomerType_HasASauceReaction_AndALine()
        {
            var profiles = AssetDatabase.FindAssets("t:CustomerProfile", new[] { "Assets/Data/Customers" })
                .Select(g => AssetDatabase.LoadAssetAtPath<CustomerProfile>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            Assert.AreEqual(8, profiles.Count);
            foreach (var p in profiles) Assert.IsFalse(string.IsNullOrEmpty(p.SauceLine), p.DisplayName + " has no line");

            SauceReaction Of(string type) => AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset").SauceReaction;
            Assert.AreEqual(SauceReaction.Annoyed, Of("Office"));
            Assert.AreEqual(SauceReaction.Indifferent, Of("Grandpa"));
            Assert.AreEqual(SauceReaction.Likes, Of("Child"));
            Assert.AreEqual(SauceReaction.Indifferent, Of("Regular"));
            Assert.AreEqual(SauceReaction.Annoyed, Of("Worker"));
            Assert.AreEqual(SauceReaction.Indifferent, Of("Student"));
            Assert.AreEqual(SauceReaction.Likes, Of("Tourist"));
            Assert.AreEqual(SauceReaction.VeryAnnoyed, Of("Stingy"));
        }
    }
}
