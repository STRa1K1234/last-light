using System.Collections.Generic;
using System.Linq;
using LastLight.Core;
using NUnit.Framework;

namespace LastLight.Core.Tests
{
    /// <summary>Проверяет, что сценарий кампании соблюдает правила спецификации.</summary>
    public class ContentTests
    {
        static CampaignData C => DefaultCampaign.Create();

        static IEnumerable<VesselData> All(CampaignData c) => c.nights.SelectMany(n => n.vessels);

        [Test]
        public void Roster_matches_presentation()
        {
            var c = C;
            Assert.That(c.nights.Count, Is.EqualTo(Rules.Nights));
            var ids = c.nights.Select(n => string.Join(",", n.vessels.Select(v => v.id))).ToArray();
            Assert.That(ids, Is.EqualTo(new[]
            {
                "gull,buoy,wave",
                "north,frost,shore",
                "zarya,echo,home",
            }));
            var kinds = All(c).ToDictionary(v => v.id, v => v.kind);
            Assert.That(kinds.Where(k => k.Value == VesselKind.Mimic).Select(k => k.Key),
                Is.EquivalentTo(new[] { "wave", "frost", "echo" }));
            var cargo = All(c).ToDictionary(v => v.id, v => v.cargo);
            Assert.That(cargo["gull"], Is.EqualTo(CargoType.People));
            Assert.That(cargo["buoy"], Is.EqualTo(CargoType.Fuel));
            Assert.That(cargo["north"], Is.EqualTo(CargoType.Materials));
            Assert.That(cargo["shore"], Is.EqualTo(CargoType.People));
            Assert.That(cargo["zarya"], Is.EqualTo(CargoType.Fuel));
            Assert.That(cargo["home"], Is.EqualTo(CargoType.People));
            // подражатель заявляет полезный груз — у всех есть текст груза
            Assert.That(All(c).All(v => !string.IsNullOrWhiteSpace(v.cargoText)));
            Assert.That(c.echoVesselId, Is.EqualTo("echo"));
            Assert.That(c.nights.Select(n => n.title),
                Is.EqualTo(new[] { "Первые голоса", "Знакомые позывные", "Последний корабль" }));
        }

        [Test]
        public void Only_gull_is_tutorial()
        {
            Assert.That(All(C).Where(v => v.tutorial).Select(v => v.id), Is.EqualTo(new[] { "gull" }));
        }

        [Test]
        public void Every_vessel_has_full_texts()
        {
            foreach (var v in All(C))
            {
                foreach (var s in new[] { v.id, v.callsign, v.vesselType, v.hail, v.intro, v.guideLine, v.refuseLine,
                             v.dawnRefused, v.dawnLost, v.dawnFog })
                    Assert.That(s, Is.Not.Null.And.Not.Empty, v.id);
                Assert.That(v.kind == VesselKind.Human ? v.dawnArrived : v.dawnIncident, Is.Not.Null.And.Not.Empty, v.id);
                Assert.That(v.topics.Select(t => t.kind),
                    Is.EquivalentTo(new[] { TopicKind.Route, TopicKind.Crew, TopicKind.Incident }), v.id);
                Assert.That(v.topics.All(t => !string.IsNullOrWhiteSpace(t.question) && !string.IsNullOrWhiteSpace(t.answer)), v.id);
                Assert.That(v.checks.Select(t => t.type),
                    Is.EquivalentTo(new[] { CheckType.Registry, CheckType.Lamp, CheckType.Inspection }), v.id);
                Assert.That(v.checks.All(k => !string.IsNullOrWhiteSpace(k.result)), v.id);
            }
        }

        static List<(string source, string clue)> Clues(VesselData v)
        {
            var list = new List<(string, string)>();
            foreach (var t in v.topics) if (!string.IsNullOrEmpty(t.clueId)) list.Add(("topic:" + t.kind, t.clueId));
            foreach (var k in v.checks) if (!string.IsNullOrEmpty(k.clueId)) list.Add(("check:" + k.type, k.clueId));
            return list;
        }

        [Test]
        public void Mimics_have_two_clues_in_different_sources_and_any_two_checks_find_one()
        {
            foreach (var v in All(C).Where(v => v.kind == VesselKind.Mimic))
            {
                var clues = Clues(v);
                Assert.That(clues.Select(x => x.source).Distinct().Count(), Is.GreaterThanOrEqualTo(2), v.id);
                var checkClues = v.checks.Where(k => !string.IsNullOrEmpty(k.clueId)).Select(k => k.type).ToList();
                Assert.That(checkClues.Count, Is.GreaterThanOrEqualTo(2),
                    v.id + ": любые две проверки из трёх должны находить хотя бы одну улику");
            }
        }

        [Test]
        public void Humans_have_at_most_one_suspicious_detail_with_explanation()
        {
            foreach (var v in All(C).Where(v => v.kind == VesselKind.Human))
            {
                var clues = Clues(v);
                Assert.That(clues.Count, Is.LessThanOrEqualTo(1), v.id);
                foreach (var (_, clue) in clues)
                    Assert.That(v.followUps.Any(f => f.triggerClueId == clue), v.id + ": нет объясняющего доп. ответа");
            }
        }

        [Test]
        public void Every_clue_unlocks_a_follow_up_and_every_follow_up_has_a_clue()
        {
            foreach (var v in All(C))
            {
                var clueIds = Clues(v).Select(x => x.clue).ToList();
                Assert.That(clueIds.Distinct().Count(), Is.EqualTo(clueIds.Count), v.id + ": повтор id улики");
                foreach (var clue in clueIds)
                    Assert.That(v.followUps.Any(f => f.triggerClueId == clue), v.id + ": " + clue);
                foreach (var f in v.followUps)
                {
                    Assert.That(clueIds, Does.Contain(f.triggerClueId), v.id);
                    Assert.That(f.question, Is.Not.Null.And.Not.Empty);
                    Assert.That(f.answer, Is.Not.Null.And.Not.Empty);
                }
            }
        }

        [Test]
        public void Clue_ids_are_unique_across_campaign()
        {
            var ids = All(C).SelectMany(v => Clues(v).Select(x => x.clue)).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
        }

        [Test]
        public void Lamp_answers_match_shift_codes()
        {
            var c = C;
            foreach (var n in c.nights)
            {
                Assert.That(n.lampCode, Is.Not.EqualTo(n.oldLampCode));
                Assert.That(n.signs.Any(s => s.Contains(n.lampCode)), "памятка ночи " + n.number + " должна назвать код");
                foreach (var v in n.vessels)
                {
                    var lamp = v.Check(CheckType.Lamp);
                    bool suspicious = !string.IsNullOrEmpty(lamp.clueId);
                    if (suspicious) Assert.That(lamp.result, Does.Not.Contain("«" + n.lampCode + "»"), v.id);
                    else Assert.That(lamp.result, Does.Contain("«" + n.lampCode + "»"), v.id);
                }
                foreach (var v in n.vessels.Where(v => v.kind == VesselKind.Mimic && !string.IsNullOrEmpty(v.Check(CheckType.Lamp).clueId)))
                    Assert.That(v.Check(CheckType.Lamp).result, Does.Contain("«" + n.oldLampCode + "»"),
                        v.id + ": подражатель повторяет код прошлой смены");
            }
            // код прошлой смены — это действительно код предыдущей ночи
            for (int i = 1; i < c.nights.Count; i++)
                Assert.That(c.nights[i].oldLampCode, Is.EqualTo(c.nights[i - 1].lampCode));
        }

        static int Deviations(VesselLook l) =>
            (l.lights != LightsState.Correct ? 1 : 0) + (l.flag != FlagState.Port ? 1 : 0) + (l.reflection != ReflectionState.Normal ? 1 : 0);

        [Test]
        public void Silhouette_matches_inspection_result()
        {
            foreach (var v in All(C))
            {
                bool clue = !string.IsNullOrEmpty(v.Check(CheckType.Inspection).clueId);
                int dev = Deviations(v.look);
                if (v.kind == VesselKind.Human) Assert.That(dev, Is.EqualTo(clue ? 1 : 0), v.id);
                else Assert.That(dev > 0, Is.EqualTo(clue), v.id);
            }
        }

        [Test]
        public void Vessel_seeds_are_distinct()
        {
            var seeds = All(C).Select(v => v.look.seed).ToList();
            Assert.That(seeds.Distinct().Count(), Is.EqualTo(seeds.Count));
        }

        [Test]
        public void Nights_have_briefing_texts_and_endings_exist()
        {
            var c = C;
            Assert.That(c.intro, Is.Not.Null.And.Not.Empty);
            Assert.That(c.tutorialHint, Is.Not.Null.And.Not.Empty);
            foreach (var n in c.nights)
            {
                Assert.That(n.warning, Is.Not.Null.And.Not.Empty);
                Assert.That(n.signs.Count, Is.GreaterThanOrEqualTo(3));
            }
            foreach (EndingKind k in new[] { EndingKind.Evacuation, EndingKind.TooLittleLight, EndingKind.EmptyHarbor, EndingKind.HarborFallen })
            {
                Assert.That(c.Ending(k), Is.Not.Null, k.ToString());
                Assert.That(c.Ending(k).title, Is.Not.Null.And.Not.Empty);
                Assert.That(c.Ending(k).text, Is.Not.Null.And.Not.Empty);
            }
            Assert.That(c.Ending(EndingKind.Evacuation).title, Is.EqualTo("Эвакуация"));
            Assert.That(c.Ending(EndingKind.TooLittleLight).title, Is.EqualTo("Слишком мало света"));
            Assert.That(c.Ending(EndingKind.EmptyHarbor).title, Is.EqualTo("Пустая гавань"));
            foreach (var s in new[] { c.echoAdmitted, c.echoRefused, c.echoLost, c.incidentsNone, c.incidentsSome, c.incidentsMany })
                Assert.That(s, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void Callbacks_reference_vessels_of_earlier_nights()
        {
            var c = C;
            for (int i = 0; i < c.nights.Count; i++)
            {
                var earlier = c.nights.Take(i).SelectMany(n => n.vessels).Select(v => v.id).ToList();
                foreach (var cb in c.nights[i].callbacks)
                {
                    Assert.That(earlier, Does.Contain(cb.vesselId), "ночь " + (i + 1));
                    Assert.That(cb.text, Is.Not.Null.And.Not.Empty);
                }
            }
            Assert.That(c.nights[1].callbacks.Count + c.nights[2].callbacks.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Briefing_callbacks_follow_journal_outcomes()
        {
            var m = new NightManager(C);
            m.BeginCampaign();
            m.EndBriefing();
            // ночь 1: Чайку проводим, Бакену и Волне отказываем
            m.OpenContact(); m.Contact.Accept(); m.Guide();
            for (int i = 0; i < 20 && m.Phase == Phase.Guiding; i++) m.TickGuide(1f, true, true);
            m.NextVessel();
            m.OpenContact(); m.Contact.Accept(); m.Refuse(); m.NextVessel();
            m.OpenContact(); m.Contact.Accept(); m.Refuse(); m.NextVessel();
            m.ToDawn(); m.EndDawn(); m.ChoosePrep(PrepChoice.Refuel);

            var lines = m.BriefingCallbacks();
            var expected = m.Night.callbacks
                .Where(cb => (cb.vesselId == "gull" && cb.outcome == VesselOutcome.Arrived)
                          || (cb.vesselId != "gull" && cb.outcome == VesselOutcome.Refused))
                .Select(cb => cb.text);
            Assert.That(lines, Is.EquivalentTo(expected));
            Assert.That(lines, Is.Not.Empty);
        }

        [Test]
        public void Full_playthrough_with_perfect_play_reaches_evacuation()
        {
            var m = new NightManager(C);
            m.BeginCampaign();
            for (int night = 0; night < 3; night++)
            {
                m.EndBriefing();
                while (m.Phase == Phase.AwaitContact)
                {
                    m.OpenContact();
                    m.Contact.Accept();
                    if (m.CurrentVessel.kind == VesselKind.Human)
                    {
                        Assert.That(m.Guide(), Is.True, m.CurrentVessel.id);
                        while (m.Phase == Phase.Guiding) m.TickGuide(0.5f, true, true);
                    }
                    else m.Refuse();
                    m.NextVessel();
                }
                m.ToDawn();
                m.EndDawn();
                if (m.Phase == Phase.Prep) m.ChoosePrep(PrepChoice.Refuel);
            }
            Assert.That(m.Phase, Is.EqualTo(Phase.Ending));
            Assert.That(m.Ending.kind, Is.EqualTo(EndingKind.Evacuation));
            Assert.That(m.Ending.echo, Is.EqualTo(EchoFate.Refused));
            Assert.That(m.Resources.RescuedVessels, Is.EqualTo(6));
            Assert.That(m.Resources.RescuedPeople, Is.EqualTo(3));
            Assert.That(m.Ending.echoLine, Is.EqualTo(m.Data.echoRefused));
            Assert.That(m.Ending.incidentsLine, Is.EqualTo(m.Data.incidentsNone));
            Assert.That(m.Reports.Count, Is.EqualTo(3));
            Assert.That(m.Reports.All(r => r.lines.Count == 3));
        }
    }
}
