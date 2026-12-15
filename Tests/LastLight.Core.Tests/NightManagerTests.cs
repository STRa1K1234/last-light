using System.Linq;
using LastLight.Core;
using NUnit.Framework;

namespace LastLight.Core.Tests
{
    public enum Play { Arrive, Refuse, Fog, Lose }

    public class NightManagerTests
    {
        static NightManager Started()
        {
            var m = new NightManager(TestData.Campaign());
            m.BeginCampaign();
            m.EndBriefing();
            return m;
        }

        /// <summary>Проигрывает текущее судно от «Радио» до результата.</summary>
        static void PlayVessel(NightManager m, Play play)
        {
            Assert.AreEqual(Phase.AwaitContact, m.Phase);
            Assert.IsTrue(m.OpenContact());
            m.Contact.Accept();
            switch (play)
            {
                case Play.Refuse:
                    Assert.IsTrue(m.Refuse());
                    break;
                case Play.Fog:
                    Assume.That(m.Contact.HasTimer, "обучающий контакт не теряется в тумане");
                    for (int i = 0; i < 160; i++) m.Tick(1);
                    break;
                case Play.Arrive:
                    Assert.IsTrue(m.Guide());
                    for (int i = 0; i < 110 && m.Phase == Phase.Guiding; i++) m.TickGuide(0.1f, true, true);
                    break;
                case Play.Lose:
                    Assert.IsTrue(m.Guide());
                    for (int i = 0; i < 60 && m.Phase == Phase.Guiding; i++) m.TickGuide(0.1f, false, false);
                    break;
            }
            Assert.AreEqual(Phase.VesselResult, m.Phase);
            m.NextVessel();
        }

        static void PlayNight(NightManager m, Play a, Play b, Play c)
        {
            PlayVessel(m, a); PlayVessel(m, b); PlayVessel(m, c);
            Assert.AreEqual(Phase.NightEnd, m.Phase);
            m.ToDawn();
            Assert.AreEqual(Phase.Dawn, m.Phase);
        }

        static void NextNight(NightManager m, PrepChoice prep = PrepChoice.Refuel)
        {
            m.EndDawn();
            Assert.AreEqual(Phase.Prep, m.Phase);
            Assert.IsTrue(m.ChoosePrep(prep));
            Assert.AreEqual(Phase.Briefing, m.Phase);
            m.EndBriefing();
        }

        [Test]
        public void NewGameGoesIntroBriefingThenFirstContactWithoutPrep()
        {
            var m = new NightManager(TestData.Campaign());
            Assert.AreEqual(Phase.Intro, m.Phase);
            m.BeginCampaign();
            Assert.AreEqual(Phase.Briefing, m.Phase);
            Assert.AreEqual(0, m.NightIndex);
            m.EndBriefing();
            Assert.AreEqual(Phase.AwaitContact, m.Phase);
            Assert.AreEqual("gull", m.CurrentVessel.id);
            Assert.AreEqual(1, m.ContactNumber);
        }

        [Test]
        public void ActionsOutsideTheirPhaseAreIgnored()
        {
            var m = Started();
            Assert.IsFalse(m.Guide());
            Assert.IsFalse(m.Refuse());
            Assert.IsFalse(m.ChoosePrep(PrepChoice.Refuel));
            m.ToDawn();
            Assert.AreEqual(Phase.AwaitContact, m.Phase);
            Assert.IsTrue(m.OpenContact());
            Assert.IsFalse(m.OpenContact());
        }

        [Test]
        public void NightRunsThreeContactsThenDawnThenPrep()
        {
            var m = Started();
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            Assert.AreEqual(1, m.LastReport.night);
            m.EndDawn();
            Assert.AreEqual(Phase.Prep, m.Phase);
            m.ChoosePrep(PrepChoice.Fortify);
            Assert.AreEqual(1, m.NightIndex);
            Assert.AreEqual("north", m.Night.vessels[0].id);
        }

        [Test]
        public void HumanCargoIsAwardedOnceOnArrival()
        {
            var m = Started();
            PlayVessel(m, Play.Arrive);                       // gull, люди
            Assert.AreEqual(1, m.Resources.RescuedVessels);
            Assert.AreEqual(1, m.Resources.RescuedPeople);
            Assert.IsTrue(m.Journal.Get("gull").cargoDelivered);
            float before = m.Resources.Fuel;
            PlayVessel(m, Play.Arrive);                       // buoy, топливо: −20 за свет, +30
            Assert.AreEqual(before - 20 + 30, m.Resources.Fuel, 0.2f);
            Assert.AreEqual(2, m.Resources.RescuedVessels);
            Assert.AreEqual(1, m.Resources.RescuedPeople);
        }

        [Test]
        public void MaterialsGoToHarborAndAreCapped()
        {
            var m = Started();
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            NextNight(m);
            m.Resources.Harbor = 90;
            PlayVessel(m, Play.Arrive);                       // north, материалы
            Assert.AreEqual(100f, m.Resources.Harbor);
        }

        [Test]
        public void LostOrRefusedVesselsGiveNothing()
        {
            var m = Started();
            PlayVessel(m, Play.Lose);                         // gull, потерян в темноте
            PlayVessel(m, Play.Fog);                          // buoy, таймер истёк
            Assert.AreEqual(DecisionKind.LostInFog, m.Journal.Get("buoy").decision);
            Assert.AreEqual(0, m.Resources.RescuedVessels);
            Assert.AreEqual(0, m.Resources.RescuedPeople);
            Assert.AreEqual(2, m.Resources.LostVessels);
        }

        [Test]
        public void AdmittedMimicGivesNoCargoAndHitsHarborOnlyAtDawn()
        {
            var m = Started();
            PlayVessel(m, Play.Refuse);
            PlayVessel(m, Play.Refuse);
            PlayVessel(m, Play.Arrive);                       // wave — подражатель
            Assert.AreEqual(0, m.Resources.RescuedVessels);
            Assert.AreEqual(0, m.Resources.RescuedPeople);
            Assert.AreEqual(100f, m.Resources.Harbor);
            m.ToDawn();
            Assert.AreEqual(60f, m.Resources.Harbor);
            Assert.AreEqual(1, m.Resources.Incidents);
            Assert.AreEqual(1, m.LastReport.incidents);
            Assert.AreEqual(40f, m.LastReport.damage);
            CollectionAssert.Contains(m.LastReport.lines, "wave:incident");
        }

        [Test]
        public void DawnReportUsesVesselTextsForEachOutcome()
        {
            var m = Started();
            PlayVessel(m, Play.Arrive);
            PlayVessel(m, Play.Fog);
            PlayVessel(m, Play.Refuse);
            m.ToDawn();
            CollectionAssert.AreEqual(new[] { "gull:arrived", "buoy:fog", "wave:refused" }, m.LastReport.lines);
            Assert.AreEqual(1, m.LastReport.rescuedVessels);
            Assert.AreEqual(2, m.LastReport.lostVessels);
            Assert.AreEqual("warn2", m.LastReport.nextWarning);
        }

        [Test]
        public void HarborAtZeroEndsGameBeforePrep()
        {
            var m = Started();
            m.Resources.Harbor = 40;
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Arrive);
            Assert.AreEqual(0f, m.Resources.Harbor);
            m.EndDawn();
            Assert.AreEqual(Phase.Ending, m.Phase);
            Assert.AreEqual(EndingKind.HarborFallen, m.Ending.kind);
            Assert.IsFalse(m.ChoosePrep(PrepChoice.Fortify));
        }

        [Test]
        public void ThirdNightAlsoHasDawnAndFallenBeatsRescueCount()
        {
            var m = Started();
            PlayNight(m, Play.Arrive, Play.Arrive, Play.Refuse);
            NextNight(m);
            PlayNight(m, Play.Arrive, Play.Refuse, Play.Arrive);
            NextNight(m, PrepChoice.Refuel);
            m.Resources.Harbor = 30;
            PlayNight(m, Play.Arrive, Play.Arrive, Play.Arrive);  // echo впущено → −40 на 3-м рассвете
            Assert.AreEqual(6, m.Resources.RescuedVessels);
            Assert.AreEqual(Phase.Dawn, m.Phase);
            m.EndDawn();
            Assert.AreEqual(EndingKind.HarborFallen, m.Ending.kind);
        }

        [TestCase(4, EndingKind.Evacuation)]
        [TestCase(2, EndingKind.TooLittleLight)]
        [TestCase(1, EndingKind.TooLittleLight)]
        [TestCase(0, EndingKind.EmptyHarbor)]
        public void EndingDependsOnRescuedVessels(int rescued, EndingKind expected)
        {
            // спасаем первые `rescued` человеческих судов, остальным отказываем
            var m = Started();
            int left = rescued;
            for (int night = 0; night < 3; night++)
            {
                var plays = m.Night.vessels.Select(v =>
                {
                    if (v.kind == VesselKind.Human && left > 0) { left--; return Play.Arrive; }
                    return Play.Refuse;
                }).ToArray();
                PlayNight(m, plays[0], plays[1], plays[2]);
                if (night < 2) NextNight(m);
            }
            m.EndDawn();
            Assert.AreEqual(Phase.Ending, m.Phase);
            Assert.AreEqual(expected, m.Ending.kind);
            Assert.AreEqual(expected.ToString(), m.Ending.title);
        }

        [Test]
        public void EndingMentionsEchoFateAndIncidents()
        {
            var m = Started();
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            NextNight(m);
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            NextNight(m);
            PlayNight(m, Play.Refuse, Play.Arrive, Play.Refuse);
            m.EndDawn();
            Assert.AreEqual(EchoFate.Admitted, m.Ending.echo);
            Assert.AreEqual("ECHO-IN", m.Ending.echoLine);
            Assert.AreEqual("INC1", m.Ending.incidentsLine);
        }

        [Test]
        public void EchoRefusedAndNoIncidents()
        {
            var m = Started();
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            NextNight(m);
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            NextNight(m);
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Refuse);
            m.EndDawn();
            Assert.AreEqual(EchoFate.Refused, m.Ending.echo);
            Assert.AreEqual("ECHO-OUT", m.Ending.echoLine);
            Assert.AreEqual("INC0", m.Ending.incidentsLine);
        }

        [Test]
        public void TwoOrMoreIncidentsUseManyLine()
        {
            var m = Started();
            PlayNight(m, Play.Refuse, Play.Refuse, Play.Arrive);
            NextNight(m, PrepChoice.Fortify);
            PlayNight(m, Play.Refuse, Play.Arrive, Play.Refuse);
            Assert.AreEqual(2, m.Resources.Incidents);
            Assert.AreEqual(40f, m.Resources.Harbor);
            NextNight(m, PrepChoice.Fortify);
            PlayNight(m, Play.Refuse, Play.Lose, Play.Refuse);
            m.EndDawn();
            Assert.AreEqual(EchoFate.Lost, m.Ending.echo);
            Assert.AreEqual("ECHO-LOST", m.Ending.echoLine);
            Assert.AreEqual("INC3", m.Ending.incidentsLine);
        }

        [Test]
        public void SaveAtBriefingRestoresNightResourcesAndJournal()
        {
            var m = Started();
            PlayNight(m, Play.Arrive, Play.Refuse, Play.Refuse);
            m.EndDawn();
            m.ChoosePrep(PrepChoice.Fortify);
            Assert.IsTrue(m.CanSave);
            var save = m.CreateSave();

            m.Resources.Fuel = 1;                               // изменения после сохранения не должны протечь
            m.Journal.Get("gull").mark = TrustMark.Suspect;

            var r = NightManager.FromSave(TestData.Campaign(), save);
            Assert.AreEqual(Phase.Briefing, r.Phase);
            Assert.AreEqual(1, r.NightIndex);
            Assert.AreEqual(save.resources.Fuel, r.Resources.Fuel);
            Assert.AreNotEqual(1f, r.Resources.Fuel);
            Assert.AreEqual(1, r.Resources.RescuedVessels);
            Assert.AreEqual(GuideResult.Arrived, r.Journal.Get("gull").guideResult);
            Assert.AreEqual(TrustMark.None, r.Journal.Get("gull").mark);
            Assert.AreEqual(1, r.Reports.Count);
        }

        [Test]
        public void CannotSaveMidNight()
        {
            var m = Started();
            Assert.IsFalse(m.CanSave);
        }

        [Test]
        public void HorrorEventsAreForwardedFromContact()
        {
            var c = TestData.Campaign();
            c.nights[0].vessels[0].horror.Add(new HorrorEventData { trigger = HorrorTrigger.OnArrive, kind = HorrorKind.WindowFigure });
            var m = new NightManager(c);
            m.BeginCampaign(); m.EndBriefing();
            HorrorEventData got = null;
            m.Horror += h => got = h;
            PlayVessel(m, Play.Arrive);
            Assert.AreEqual(HorrorKind.WindowFigure, got.kind);
        }
    }
}
