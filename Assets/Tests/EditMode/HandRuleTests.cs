using NUnit.Framework;

namespace Fonda.Tests
{
    public class HandRuleTests
    {
        [Test]
        public void AnOpenHand_IsALittleCurled_LikeARealOne()
        {
            foreach (FingerKind kind in System.Enum.GetValues(typeof(FingerKind)))
            {
                float rest = HandRule.Target(kind, 0f, 0f);
                Assert.Greater(rest, 0f, kind + " is not flat");
                Assert.Less(rest, 0.3f, kind + " is not closed");
            }
        }

        [Test]
        public void TheGrip_ClosesEveryFinger_TheThumbLessThanTheOthers()
        {
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Index, 1f, 0f), 1e-4f);
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Middle, 1f, 0f), 1e-4f);
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Ring, 1f, 0f), 1e-4f);
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Little, 1f, 0f), 1e-4f);
            Assert.Less(HandRule.Target(FingerKind.Thumb, 1f, 0f), 1f);
            Assert.Greater(HandRule.Target(FingerKind.Thumb, 1f, 0f), HandRule.Target(FingerKind.Thumb, 0f, 0f));
        }

        [Test]
        public void TheTrigger_ClosesOnlyTheIndex()
        {
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Index, 0f, 1f), 1e-4f);
            foreach (var kind in new[] { FingerKind.Middle, FingerKind.Ring, FingerKind.Little, FingerKind.Thumb })
                Assert.AreEqual(HandRule.Target(kind, 0f, 0f), HandRule.Target(kind, 0f, 1f), 1e-4f, kind + " stays put");
        }

        [Test]
        public void InputOutOfRange_IsClamped()
        {
            Assert.AreEqual(1f, HandRule.Target(FingerKind.Middle, 5f, 0f), 1e-4f);
            Assert.AreEqual(HandRule.Target(FingerKind.Middle, 0f, 0f), HandRule.Target(FingerKind.Middle, -3f, 0f), 1e-4f);
            Assert.AreEqual(0f, HandRule.GripFor(-1f, false));
            Assert.AreEqual(1f, HandRule.GripFor(2f, false));
        }

        [Test]
        public void HoldingSomething_MeansAFullGrip_WhateverTheInputSays()
        {
            Assert.AreEqual(1f, HandRule.GripFor(0f, true));
            Assert.AreEqual(0.4f, HandRule.GripFor(0.4f, false), 1e-4f);
        }

        [Test]
        public void Approach_GetsThereSmoothly_WithoutOvershooting()
        {
            float c = 0f;
            for (int i = 0; i < 200; i++)
            {
                float next = HandRule.Approach(c, 1f, 14f, 0.016f);
                Assert.GreaterOrEqual(next, c);
                Assert.LessOrEqual(next, 1f);
                c = next;
            }
            Assert.AreEqual(1f, c, 1e-3f);
            Assert.AreEqual(0.3f, HandRule.Approach(0.3f, 0.9f, 0f, 0.016f), "no speed, no move");
            Assert.Less(HandRule.Approach(0f, 1f, 14f, 0.016f), 0.5f, "one frame is only a step");
        }
    }
}
