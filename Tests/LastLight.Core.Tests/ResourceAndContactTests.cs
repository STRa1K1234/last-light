using System.Linq;
using LastLight.Core;
using NUnit.Framework;

namespace LastLight.Core.Tests
{
    public class ResourceStateTests
    {
        [Test]
        public void StartsAtHundredHundred()
        {
            var r = new ResourceState();
            Assert.AreEqual(100f, r.Fuel);
            Assert.AreEqual(100f, r.Harbor);
            Assert.AreEqual(0, r.RescuedVessels);
        }

        [Test]
        public void FuelAndHarborAreCappedAt100AndNeverNegative()
        {
            var r = new ResourceState();
            r.AddFuel(50); r.AddHarbor(20);
            Assert.AreEqual(100f, r.Fuel);
            Assert.AreEqual(100f, r.Harbor);
            r.SpendFuel(500);
            Assert.AreEqual(0f, r.Fuel);
        }

        [Test]
        public void InspectionAndGuideAvailabilityFollowThresholds()
        {
            var r = new ResourceState { Fuel = 4.99f };
            Assert.IsFalse(r.CanAfford(CheckType.Inspection));
            Assert.IsTrue(r.CanAfford(CheckType.Registry));
            r.Fuel = 5f;
            Assert.IsTrue(r.CanAfford(CheckType.Inspection));
            r.Fuel = 19.9f;
            Assert.IsFalse(r.CanStartGuide);
            r.Fuel = 20f;
            Assert.IsTrue(r.CanStartGuide);
        }

        [Test]
        public void PrepChoicesAddFiftyFuelOrTwentyHarbor()
        {
            var r = new ResourceState { Fuel = 30, Harbor = 50 };
            r.ApplyPrep(PrepChoice.Refuel);
            Assert.AreEqual(80f, r.Fuel);
            r.ApplyPrep(PrepChoice.Fortify);
            Assert.AreEqual(70f, r.Harbor);
        }
    }

    public class ContactSessionTests
    {
        static ContactSession Make(VesselKind kind = VesselKind.Mimic, bool tutorial = false, float fuel = 100)
        {
            var res = new ResourceState { Fuel = fuel };
            return new ContactSession(TestData.Vessel("v", kind, CargoType.Fuel, tutorial), new VesselRecord("v"), res);
        }

        [Test]
        public void TimerStartsOnlyAfterAcceptAndIs150()
        {
            var s = Make();
            Assert.AreEqual(ContactState.Hailing, s.State);
            s.Tick(100);
            Assert.AreEqual(ContactState.Hailing, s.State);
            s.Accept();
            Assert.IsTrue(s.HasTimer);
            Assert.AreEqual(150f, s.TimeLeft, 0.001f);
        }

        [Test]
        public void TutorialHasNoTimer()
        {
            var s = Make(tutorial: true);
            s.Accept();
            Assert.IsFalse(s.HasTimer);
            s.Tick(1000);
            Assert.AreEqual(ContactState.Active, s.State);
        }

        [Test]
        public void TimerRunningOutLosesVesselInFog()
        {
            var s = Make();
            s.Accept();
            s.StartCheck(CheckType.Registry);
            s.Tick(149.9f);
            Assert.AreEqual(ContactState.Active, s.State);
            s.Tick(0.2f);
            Assert.AreEqual(ContactState.Decided, s.State);
            Assert.AreEqual(DecisionKind.LostInFog, s.Record.decision);
            Assert.IsNull(s.RunningCheck);
        }

        [Test]
        public void TopicOpensOnlyOnceAndIsLoggedInRecord()
        {
            var s = Make();
            s.Accept();
            Assert.IsNotNull(s.OpenTopic(TopicKind.Route));
            Assert.IsNull(s.OpenTopic(TopicKind.Route));
            Assert.AreEqual(1, s.Record.topics.Count(t => t == TopicKind.Route));
            Assert.IsTrue(s.IsTopicOpen(TopicKind.Route));
        }

        [Test]
        public void TopicsNeedAcceptedSignal()
        {
            var s = Make();
            Assert.IsNull(s.OpenTopic(TopicKind.Route));
        }

        [Test]
        public void FollowUpAppearsOnlyAfterClueAndCanBeAskedOnce()
        {
            var s = Make();
            s.Accept();
            Assert.AreEqual(0, s.AvailableFollowUps().Count);
            s.OpenTopic(TopicKind.Route);                         // улика v-route
            s.StartCheck(CheckType.Registry); s.Tick(10);         // улика v-reg
            Assert.AreEqual(2, s.AvailableFollowUps().Count);
            var fu = s.AvailableFollowUps()[1];
            Assert.IsTrue(s.AskFollowUp(fu));
            Assert.AreEqual(0, s.AvailableFollowUps().Count);
            Assert.IsFalse(s.AskFollowUp(s.Vessel.followUps[0]));
            Assert.AreEqual("v-reg", s.Record.followUpClue);
        }

        [Test]
        public void TwoChecksMaxNoRepeatsAndSpentImmediately()
        {
            var s = Make();
            s.Accept();
            Assert.IsTrue(s.StartCheck(CheckType.Registry));
            Assert.AreEqual(1, s.ChecksLeft);
            Assert.IsFalse(s.CanStartCheck(CheckType.Lamp), "одна проверка за раз");
            s.Tick(10);
            Assert.IsFalse(s.CanStartCheck(CheckType.Registry), "повтор запрещён");
            Assert.IsTrue(s.StartCheck(CheckType.Lamp));
            s.Tick(10);
            Assert.AreEqual(0, s.ChecksLeft);
            Assert.IsFalse(s.CanStartCheck(CheckType.Inspection));
            CollectionAssert.AreEqual(new[] { CheckType.Registry, CheckType.Lamp }, s.Record.checks);
        }

        [Test]
        public void ChecksTakeTheirDurations()
        {
            var s = Make();
            s.Accept();
            s.StartCheck(CheckType.Inspection);
            s.Tick(4.9f);
            Assert.AreEqual(CheckType.Inspection, s.RunningCheck);
            s.Tick(0.1f);
            Assert.IsNull(s.RunningCheck);
            s.StartCheck(CheckType.Lamp);
            s.Tick(9.9f);
            Assert.AreEqual(CheckType.Lamp, s.RunningCheck);
            Assert.AreEqual(0.1f, s.CheckRemaining, 0.01f);
        }

        [Test]
        public void InspectionCostsFiveFuelAndIsBlockedBelowFive()
        {
            var s = Make(fuel: 7);
            s.Accept();
            Assert.IsTrue(s.StartCheck(CheckType.Inspection));
            Assert.AreEqual(2f, s.Resources.Fuel, 0.001f);

            var poor = Make(fuel: 4);
            poor.Accept();
            Assert.IsFalse(poor.CanStartCheck(CheckType.Inspection));
            Assert.IsFalse(poor.StartCheck(CheckType.Inspection));
            Assert.AreEqual(2, poor.ChecksLeft);
            Assert.AreEqual(4f, poor.Resources.Fuel);
        }

        [Test]
        public void DecisionIsIrreversibleAndGuideNeedsTwentyFuel()
        {
            var poor = Make(fuel: 19);
            poor.Accept();
            Assert.IsFalse(poor.CanGuide);
            Assert.IsFalse(poor.DecideGuide());
            Assert.IsTrue(poor.DecideRefuse());
            Assert.AreEqual(DecisionKind.Refuse, poor.Record.decision);
            Assert.IsFalse(poor.DecideGuide());
            Assert.IsFalse(poor.DecideRefuse());

            var s = Make();
            s.Accept();
            Assert.IsTrue(s.DecideGuide());
            Assert.AreEqual(DecisionKind.Guide, s.Record.decision);
            Assert.IsFalse(s.DecideRefuse());
        }

        [Test]
        public void NoDecisionWhileCheckRunning()
        {
            var s = Make();
            s.Accept();
            s.StartCheck(CheckType.Lamp);
            Assert.IsFalse(s.CanDecide);
            s.Tick(10);
            Assert.IsTrue(s.CanDecide);
        }

        [Test]
        public void MarkDoesNotChangeTypeAndCanBeToggled()
        {
            var s = Make(VesselKind.Human);
            s.SetMark(TrustMark.Suspect);
            Assert.AreEqual(TrustMark.Suspect, s.Record.mark);
            s.SetMark(TrustMark.Trust);
            Assert.AreEqual(TrustMark.Trust, s.Record.mark);
            Assert.AreEqual(VesselKind.Human, s.Vessel.kind);
        }

        [Test]
        public void RadioLogKeepsHailIntroQuestionAndAnswer()
        {
            var s = Make();
            s.Accept();
            s.OpenTopic(TopicKind.Crew);
            var texts = s.Log.Select(l => l.text).ToList();
            CollectionAssert.IsSubsetOf(new[] { "hail v", "intro v", "q-crew", "a-crew" }, texts);
        }

        [Test]
        public void HorrorEventsFireOnTriggers()
        {
            var v = TestData.Vessel("v", VesselKind.Mimic, CargoType.Fuel);
            v.horror.Add(new HorrorEventData { trigger = HorrorTrigger.OnTopicCrew, kind = HorrorKind.Static });
            var s = new ContactSession(v, new VesselRecord("v"), new ResourceState());
            HorrorEventData fired = null;
            s.Horror += e => fired = e;
            s.Accept();
            s.OpenTopic(TopicKind.Route);
            Assert.IsNull(fired);
            s.OpenTopic(TopicKind.Crew);
            Assert.AreEqual(HorrorKind.Static, fired.kind);
        }
    }
}
