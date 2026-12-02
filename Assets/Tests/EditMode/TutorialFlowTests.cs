using NUnit.Framework;

namespace Fonda.Tests
{
    public class TutorialFlowTests
    {
        [Test]
        public void StartsWaitingForTheFirstCustomer()
        {
            var flow = new TutorialFlow();

            Assert.AreEqual(TutorialStep.WaitingForCustomer, flow.Step);
            Assert.IsTrue(flow.Active);
        }

        [Test]
        public void FollowsTheCustomer_BuildDeliverCollect_ThenEnds()
        {
            var flow = new TutorialFlow();

            flow.CustomerSat();
            Assert.AreEqual(TutorialStep.Assemble, flow.Step);
            flow.DishDelivered();
            Assert.AreEqual(TutorialStep.Delivered, flow.Step);
            flow.TipLeft();
            Assert.AreEqual(TutorialStep.Collect, flow.Step);
            flow.TipBanked();
            Assert.AreEqual(TutorialStep.Done, flow.Step);
            Assert.IsFalse(flow.Active);
        }

        [Test]
        public void ACustomerWhoLeavesWithoutTheDish_SendsItBackToWaiting()
        {
            var flow = new TutorialFlow();
            flow.CustomerSat();

            flow.SeatFreed();

            Assert.AreEqual(TutorialStep.WaitingForCustomer, flow.Step);
        }

        [Test]
        public void AServedCustomerWhoLeavesNoCoins_SendsItBackToWaiting()
        {
            var flow = new TutorialFlow();
            flow.CustomerSat();
            flow.DishDelivered();

            flow.SeatFreed(); // the served customer stands up without leaving coins: TipLeft never comes
            Assert.AreEqual(TutorialStep.WaitingForCustomer, flow.Step);

            flow.CustomerSat();
            Assert.AreEqual(TutorialStep.Assemble, flow.Step, "the next customer teaches the build again");
        }

        [Test]
        public void TheSeatFreedAfterTheCoins_DoesNotRewind()
        {
            var flow = new TutorialFlow();
            flow.CustomerSat();
            flow.DishDelivered();
            flow.TipLeft();

            flow.SeatFreed(); // the served customer stands up after leaving coins

            Assert.AreEqual(TutorialStep.Collect, flow.Step);
        }

        [Test]
        public void StepsOutOfOrderAreIgnored()
        {
            var flow = new TutorialFlow();

            flow.DishDelivered();
            flow.TipLeft();
            flow.TipBanked();
            Assert.AreEqual(TutorialStep.WaitingForCustomer, flow.Step, "nothing happens before a customer sits");

            flow.CustomerSat();
            flow.TipBanked();
            Assert.AreEqual(TutorialStep.Assemble, flow.Step, "a coin in the jar does not skip the dish");
        }

        [Test]
        public void ANewCustomerWhileCoinsWait_StartsTheBuildAgain()
        {
            var flow = new TutorialFlow();
            flow.CustomerSat();
            flow.DishDelivered();
            flow.TipLeft();

            flow.CustomerSat();

            Assert.AreEqual(TutorialStep.Assemble, flow.Step);
        }

        [Test]
        public void WhenSceneOneEnds_TheTutorialEndsInAnyStep()
        {
            foreach (var phase in new[] { ShiftPhase.Normal, ShiftPhase.Rush, ShiftPhase.Closed })
            {
                var flow = new TutorialFlow();
                flow.CustomerSat();
                flow.PhaseChanged(phase);
                Assert.AreEqual(TutorialStep.Done, flow.Step, phase.ToString());
            }

            var stays = new TutorialFlow();
            stays.PhaseChanged(ShiftPhase.Opening);
            Assert.AreEqual(TutorialStep.WaitingForCustomer, stays.Step);
        }

        [Test]
        public void OnceDone_ItStaysDone()
        {
            var flow = new TutorialFlow();
            flow.PhaseChanged(ShiftPhase.Normal);

            flow.CustomerSat();
            flow.SeatFreed();

            Assert.AreEqual(TutorialStep.Done, flow.Step);
        }
    }
}
