using System.Collections.Generic;
using LastLight.Core;

namespace LastLight.Core.Tests
{
    /// <summary>Маленькая искусственная кампания для тестов правил (не зависит от текстов).</summary>
    public static class TestData
    {
        public static VesselData Vessel(string id, VesselKind kind, CargoType cargo, bool tutorial = false)
        {
            var v = new VesselData
            {
                id = id, callsign = id, vesselType = "тест", kind = kind, cargo = cargo, cargoText = cargo.ToString(),
                tutorial = tutorial, hail = "hail " + id, intro = "intro " + id,
                guideLine = "g", refuseLine = "r",
                dawnArrived = id + ":arrived", dawnRefused = id + ":refused", dawnLost = id + ":lost",
                dawnFog = id + ":fog", dawnIncident = id + ":incident",
            };
            v.topics.Add(new TopicData { kind = TopicKind.Route, question = "q-route", answer = "a-route", clueId = kind == VesselKind.Mimic ? id + "-route" : "" });
            v.topics.Add(new TopicData { kind = TopicKind.Crew, question = "q-crew", answer = "a-crew" });
            v.topics.Add(new TopicData { kind = TopicKind.Incident, question = "q-inc", answer = "a-inc" });
            v.checks.Add(new CheckData { type = CheckType.Registry, result = "reg", clueId = kind == VesselKind.Mimic ? id + "-reg" : "" });
            v.checks.Add(new CheckData { type = CheckType.Lamp, result = "lamp" });
            v.checks.Add(new CheckData { type = CheckType.Inspection, result = "insp" });
            if (kind == VesselKind.Mimic)
            {
                v.followUps.Add(new FollowUpData { triggerClueId = id + "-route", question = "fq1", answer = "fa1" });
                v.followUps.Add(new FollowUpData { triggerClueId = id + "-reg", question = "fq2", answer = "fa2" });
            }
            return v;
        }

        /// <summary>Состав как в презентации: Н1 люди(обуч.)/топливо/подражатель, Н2 материалы/подражатель/люди, Н3 топливо/подражатель(echo)/люди.</summary>
        public static CampaignData Campaign()
        {
            var c = new CampaignData
            {
                title = "t", intro = "intro", tutorialHint = "hint", echoVesselId = "echo",
                echoAdmitted = "ECHO-IN", echoRefused = "ECHO-OUT", echoLost = "ECHO-LOST",
                incidentsNone = "INC0", incidentsSome = "INC1", incidentsMany = "INC3",
            };
            c.nights.Add(Night(1, Vessel("gull", VesselKind.Human, CargoType.People, true), Vessel("buoy", VesselKind.Human, CargoType.Fuel), Vessel("wave", VesselKind.Mimic, CargoType.People)));
            c.nights.Add(Night(2, Vessel("north", VesselKind.Human, CargoType.Materials), Vessel("frost", VesselKind.Mimic, CargoType.Fuel), Vessel("shore", VesselKind.Human, CargoType.People)));
            c.nights.Add(Night(3, Vessel("dawn", VesselKind.Human, CargoType.Fuel), Vessel("echo", VesselKind.Mimic, CargoType.People), Vessel("home", VesselKind.Human, CargoType.People)));
            foreach (EndingKind k in new[] { EndingKind.Evacuation, EndingKind.TooLittleLight, EndingKind.EmptyHarbor, EndingKind.HarborFallen })
                c.endings.Add(new EndingData { kind = k, title = k.ToString(), text = k + "-text" });
            return c;
        }

        static NightData Night(int n, params VesselData[] vessels)
        {
            var night = new NightData { number = n, title = "night" + n, warning = "warn" + n, lampCode = "Д-К", oldLampCode = "К-Д" };
            night.signs.Add("sign" + n);
            night.vessels.AddRange(vessels);
            return night;
        }
    }
}
