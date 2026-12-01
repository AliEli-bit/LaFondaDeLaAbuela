using NUnit.Framework;
using UnityEngine;

namespace Fonda.Tests
{
    public class ArrivalRuleTests
    {
        [Test]
        public void WithAFreeSeat_AndRoomAtTheBar_TheCustomerSits()
        {
            Assert.AreEqual(ArrivalAction.Seat, ArrivalRule.Decide(seated: 1, maxSeated: 3, freeSeat: 2, waiting: 0, maxWaiting: 1));
        }

        [Test]
        public void WithAFreeSeat_ButTheSceneAllowsNoMore_NobodyComesIn()
        {
            // Scene 2 allows two at the bar at once even though there are three seats; nobody waits on foot there.
            Assert.AreEqual(ArrivalAction.None, ArrivalRule.Decide(2, 2, 1, 0, 0));
            Assert.AreEqual(ArrivalAction.None, ArrivalRule.Decide(2, 2, 1, 0, 1), "a free seat never sends anyone to wait on foot");
        }

        [Test]
        public void WithEverySeatTaken_ThePeakHourCustomerWaitsOnFoot_OnlyOne()
        {
            Assert.AreEqual(ArrivalAction.Stand, ArrivalRule.Decide(3, 3, -1, 0, 1));
            Assert.AreEqual(ArrivalAction.None, ArrivalRule.Decide(3, 3, -1, 1, 1), "the waiting place has room for one");
        }

        [Test]
        public void BeforeThePeakHour_NobodyWaitsOnFoot()
        {
            Assert.AreEqual(ArrivalAction.None, ArrivalRule.Decide(3, 3, -1, 0, 0));
        }

        [Test]
        public void DifficultySettings_AllowsOneCustomerWaitingOnFoot_OnlyInThePeakHour()
        {
            var settings = ScriptableObject.CreateInstance<DifficultySettings>();
            try
            {
                Assert.AreEqual(0, settings.MaxWaiting(ShiftPhase.Opening));
                Assert.AreEqual(0, settings.MaxWaiting(ShiftPhase.Normal));
                Assert.AreEqual(1, settings.MaxWaiting(ShiftPhase.Rush));
                Assert.AreEqual(0, settings.MaxWaiting(ShiftPhase.Closed));
            }
            finally { Object.DestroyImmediate(settings); }
        }
    }
}
