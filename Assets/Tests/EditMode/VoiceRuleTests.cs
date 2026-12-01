using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fonda.Tests
{
    public class VoiceRuleTests
    {
        [Test]
        public void ALineNeverInterruptsAnEqualOne_ButAMoreImportantOneDoes()
        {
            Assert.IsTrue(VoiceRule.CanPlay(false, 5, 1), "quiet: anything plays");
            Assert.IsFalse(VoiceRule.CanPlay(true, 2, 2), "equal priority waits its turn");
            Assert.IsFalse(VoiceRule.CanPlay(true, 3, 1), "a less important line gives way");
            Assert.IsTrue(VoiceRule.CanPlay(true, 2, 3), "a more important line cuts in");
        }

        [Test]
        public void Priorities_TheTipThanksGivesWayFirst_TheOpeningAndHerGrumblesCutAnything()
        {
            int tip = VoiceRule.PriorityOf(VoiceLine.Tip);
            foreach (VoiceLine line in System.Enum.GetValues(typeof(VoiceLine)))
                if (line != VoiceLine.Tip) Assert.Greater(VoiceRule.PriorityOf(line), tip, line + " beats the tip thanks");
            Assert.Greater(VoiceRule.PriorityOf(VoiceLine.Sauce), VoiceRule.PriorityOf(VoiceLine.Order));
            Assert.Greater(VoiceRule.PriorityOf(VoiceLine.Coin), VoiceRule.PriorityOf(VoiceLine.Combo));
            Assert.Greater(VoiceRule.PriorityOf(VoiceLine.Opening), VoiceRule.PriorityOf(VoiceLine.Coin));
        }

        [Test]
        public void PickVariant_NeverRepeatsTheLastOne_AndCoversTheOthers()
        {
            Assert.AreEqual(-1, VoiceRule.PickVariant(0, -1, 0.5f));
            Assert.AreEqual(0, VoiceRule.PickVariant(1, 0, 0.9f), "one variant: it repeats, there is no other");
            for (int last = -1; last < 3; last++)
            {
                var seen = new System.Collections.Generic.HashSet<int>();
                for (float r = 0f; r < 1f; r += 0.01f)
                {
                    int pick = VoiceRule.PickVariant(3, last, r);
                    Assert.IsTrue(pick >= 0 && pick < 3);
                    Assert.AreNotEqual(last, pick);
                    seen.Add(pick);
                }
                Assert.AreEqual(last < 0 ? 3 : 2, seen.Count, "every other variant can come up (last = " + last + ")");
            }
            Assert.AreEqual(2, VoiceRule.PickVariant(3, -1, 1f), "a random of exactly 1 stays in range");
        }

        [Test]
        public void TheHintComesOnceAndOnlyAfterTheWait()
        {
            Assert.IsFalse(VoiceRule.HintDue(5.9f, 6f, false));
            Assert.IsTrue(VoiceRule.HintDue(6f, 6f, false));
            Assert.IsFalse(VoiceRule.HintDue(30f, 6f, true), "already remembered");
        }

        [Test]
        public void TheChildTheStudentAndTheStingyLeaveLittle_TheRestDoNot()
        {
            var little = new[] { "Child", "Student", "Stingy" };
            var profiles = AssetDatabase.FindAssets("t:CustomerProfile", new[] { "Assets/Data/Customers" })
                .Select(g => AssetDatabase.LoadAssetAtPath<CustomerProfile>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            Assert.AreEqual(8, profiles.Count);
            foreach (var p in profiles)
                Assert.AreEqual(little.Any(n => p.name == n), p.LeavesLittle, p.name);
        }

        [Test]
        public void TheVoiceSet_HasEveryClip_WithEveryDishOnTheMenu()
        {
            var set = AssetDatabase.LoadAssetAtPath<GrandmaVoiceSet>("Assets/Data/GrandmaVoiceSet.asset");
            Assert.IsNotNull(set, "run Tools > Fonda > Build Fonda Scene");
            Assert.IsNotNull(set.Opening);
            Assert.AreEqual(6, set.Orders.Count);
            Assert.AreEqual(6, set.Hints.Count);
            foreach (var entry in set.Orders.Concat(set.Hints))
            {
                Assert.IsNotNull(entry.recipe);
                Assert.IsNotNull(entry.clip, entry.recipe != null ? entry.recipe.name : "?");
            }
            Assert.AreEqual(6, set.Orders.Select(o => o.recipe).Distinct().Count(), "one order line per dish");
            Assert.AreEqual(3, set.Combos.Count(c => c != null));
            Assert.AreEqual(2, set.Tips.Count(c => c != null));
            Assert.AreEqual(2, set.CoinsThrown.Count(c => c != null));
            Assert.IsNotNull(set.SauceBadTip);
            Assert.IsNotNull(set.SauceSlip);
            Assert.Greater(set.HintAfterSeconds, 0f);
        }

        [Test]
        public void TheOrderReadingsAreWhispered_QuieterThanTheOtherLines()
        {
            var set = AssetDatabase.LoadAssetAtPath<GrandmaVoiceSet>("Assets/Data/GrandmaVoiceSet.asset");
            Assert.IsNotNull(set);
            float Rms(AudioClip clip)
            {
                var data = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(data, 0));
                double sum = 0;
                foreach (var s in data) sum += s * s;
                return Mathf.Sqrt((float)(sum / data.Length));
            }
            float whisper = set.Orders.Max(o => Rms(o.clip));
            float normal = new[] { set.Opening, set.Combos[0], set.Tips[0], set.CoinsThrown[0], set.SauceSlip }.Min(Rms);
            Assert.Less(whisper, normal * 0.5f, "the readings are at least 6 dB below her other lines");
        }
    }
}
