using System;
using System.Collections.Generic;

namespace LastLight.Core
{
    /// <summary>Отчёт порта на рассвете после ночи.</summary>
    [Serializable]
    public class DawnReport
    {
        public int night;                                  // 1..3 — после какой ночи
        public List<string> lines = new List<string>();    // сообщения о судах этой ночи
        public int incidents;                              // инцидентов на этом рассвете
        public float damage;                               // ущерб гавани на этом рассвете
        public int rescuedVessels;                         // всего к этому рассвету
        public int rescuedPeople;
        public int lostVessels;
        public float harborAfter;
        public float fuelAfter;
        public string nextWarning;                         // предупреждение перед следующей ночью (null после 3-й)

        public DawnReport Clone()
        {
            var c = (DawnReport)MemberwiseClone();
            c.lines = new List<string>(lines);
            return c;
        }
    }

    /// <summary>Итог игры с текстом финала, судьбой Эха и строкой об инцидентах.</summary>
    [Serializable]
    public class EndingResult
    {
        public EndingKind kind;
        public string title;
        public string text;
        public EchoFate echo;
        public string echoLine;
        public string incidentsLine;
        public int rescuedVessels;
        public int rescuedPeople;
        public int lostVessels;
        public int incidents;
        public float harbor;
    }

    /// <summary>Контрольная точка в начале ночи (фаза брифинга). Сохраняется в JSON слоем Unity.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int nightIndex;
        public ResourceState resources = new ResourceState();
        public List<VesselRecord> records = new List<VesselRecord>();
        public List<DawnReport> reports = new List<DawnReport>();

        public bool IsValid => version == CurrentVersion && nightIndex >= 0 && nightIndex < Rules.Nights && resources != null;
    }
}
