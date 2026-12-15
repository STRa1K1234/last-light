using System;
using System.Collections.Generic;

namespace LastLight.Core
{
    // Все классы данных сериализуются и Unity (ScriptableObject), и JsonUtility:
    // только публичные поля, List<T>, enum, string, без словарей и наследования.

    [Serializable]
    public class TopicData
    {
        public TopicKind kind;
        public string question;
        public string answer;
        public string clueId = "";
    }

    [Serializable]
    public class FollowUpData
    {
        public string triggerClueId;
        public string question;
        public string answer;
    }

    [Serializable]
    public class CheckData
    {
        public CheckType type;
        public string result;
        public string clueId = "";
    }

    [Serializable]
    public class VesselLook
    {
        public HullType hull;
        public LightsState lights;
        public FlagState flag;
        public ReflectionState reflection;
        public int seed;
    }

    [Serializable]
    public class HorrorEventData
    {
        public HorrorTrigger trigger;
        public HorrorKind kind;
        public string text = "";
    }

    [Serializable]
    public class VesselData
    {
        public string id;
        public string callsign;
        public string vesselType;
        public VesselKind kind;
        public CargoType cargo;
        public string cargoText;
        public bool tutorial;

        public string hail;
        public string intro;
        public List<TopicData> topics = new List<TopicData>();
        public List<FollowUpData> followUps = new List<FollowUpData>();
        public List<CheckData> checks = new List<CheckData>();
        public VesselLook look = new VesselLook();
        public List<HorrorEventData> horror = new List<HorrorEventData>();

        public string guideLine;      // реплика после согласия провести
        public string refuseLine;     // реплика после отказа
        public string dawnArrived;    // отчёт порта: дошло
        public string dawnRefused;    // отчёт порта: отказ
        public string dawnLost;       // отчёт порта: потеряно при проводке
        public string dawnFog;        // отчёт порта: истёк таймер
        public string dawnIncident;   // отчёт порта: инцидент от допущенного подражателя

        public TopicData Topic(TopicKind kind)
        {
            foreach (var t in topics) if (t.kind == kind) return t;
            return null;
        }

        public CheckData Check(CheckType type)
        {
            foreach (var c in checks) if (c.type == type) return c;
            return null;
        }
    }

    [Serializable]
    public class NightData
    {
        public int number;
        public string title;
        public string warning;       // предупреждение порта перед этой ночью
        public string lampCode;      // действующий код лампы
        public string oldLampCode;   // отменённый код прошлой смены
        public List<string> signs = new List<string>();
        public List<VesselData> vessels = new List<VesselData>();
        /// <summary>Реплики порта на брифинге, зависящие от исходов прошлых судов (сюжетные флаги).</summary>
        public List<CallbackLine> callbacks = new List<CallbackLine>();
    }

    [Serializable]
    public class CallbackLine
    {
        public string vesselId;
        public VesselOutcome outcome;
        public string text;
    }

    [Serializable]
    public class EndingData
    {
        public EndingKind kind;
        public string title;
        public string text;
    }

    [Serializable]
    public class CampaignData
    {
        public string title;
        public string intro;
        public string tutorialHint;
        public string echoVesselId = "echo";
        public List<NightData> nights = new List<NightData>();
        public List<EndingData> endings = new List<EndingData>();
        public string echoAdmitted;
        public string echoRefused;
        public string echoLost;
        public string incidentsNone;
        public string incidentsSome;
        public string incidentsMany;

        public EndingData Ending(EndingKind kind)
        {
            foreach (var e in endings) if (e.kind == kind) return e;
            return null;
        }

        public VesselData FindVessel(string id)
        {
            foreach (var n in nights)
                foreach (var v in n.vessels)
                    if (v.id == id) return v;
            return null;
        }
    }
}
