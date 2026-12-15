namespace LastLight.Core
{
    public enum VesselKind { Human, Mimic }
    public enum CargoType { People, Fuel, Materials }
    public enum CheckType { Registry, Lamp, Inspection }
    public enum TopicKind { Route, Crew, Incident }
    public enum DecisionKind { None, Guide, Refuse, LostInFog }
    public enum GuideResult { None, Arrived, LostInDarkness, TimedOut }
    public enum TrustMark { None, Trust, Suspect }
    public enum PrepChoice { Refuel, Fortify }
    public enum EndingKind { None, Evacuation, TooLittleLight, EmptyHarbor, HarborFallen }
    public enum EchoFate { Unknown, Admitted, Refused, Lost }
    public enum VesselOutcome { Pending, Arrived, Refused, Fog, Lost }
    public enum ContactState { Hailing, Active, Decided }
    public enum Speaker { Vessel, Keeper, System, Static }

    public enum Phase
    {
        Intro,          // вступительный текст
        Briefing,       // предупреждение порта перед первой ночью
        AwaitContact,   // судно ждёт на схеме, нужно открыть радио
        Contact,        // идёт радиоконтакт
        Guiding,        // проводка лучом
        VesselResult,   // короткая сводка по судну
        NightEnd,       // три контакта завершены
        Dawn,           // отчёт порта
        Prep,           // подготовка перед ночами 2 и 3
        Ending          // финал
    }

    public enum HullType { Trawler, Tanker, Tug, Yacht, Ferry, Launch }
    public enum LightsState { Correct, AllWhite, Missing, Misplaced }
    public enum FlagState { Port, None, Foreign, Torn }
    public enum ReflectionState { Normal, Missing, Wrong }

    public enum HorrorTrigger
    {
        OnAccept, OnTopicRoute, OnTopicCrew, OnTopicIncident, OnFollowUp,
        OnRegistry, OnLamp, OnInspection, OnRefuse, OnGuideStart, OnArrive, OnLost
    }

    public enum HorrorKind { Static, WindowFigure, EchoLine }
}
