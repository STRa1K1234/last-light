using System;
using System.Collections.Generic;

namespace LastLight.Core
{
    /// <summary>
    /// Один радиоконтакт: приём сигнала, три темы, доп. вопрос, две проверки, таймер решения,
    /// отметка доверия и необратимое решение. Время подаётся снаружи через <see cref="Tick"/>,
    /// поэтому пауза — это просто отсутствие вызовов.
    /// </summary>
    public class ContactSession
    {
        public VesselData Vessel { get; }
        public VesselRecord Record { get; }
        public ResourceState Resources { get; }
        public ContactState State { get; private set; } = ContactState.Hailing;
        public List<RadioLine> Log { get; } = new List<RadioLine>();

        public bool HasTimer => !Vessel.tutorial;
        public float TimeLeft { get; private set; } = Rules.DecisionTime;
        public CheckType? RunningCheck { get; private set; }
        public float CheckRemaining { get; private set; }
        public float CheckDuration => RunningCheck.HasValue ? Rules.CheckDuration(RunningCheck.Value) : 0;
        public int ChecksLeft => Rules.ChecksPerContact - Record.checks.Count;

        public event Action<HorrorEventData> Horror;
        public event Action<CheckData> CheckCompleted;
        public event Action<string> ClueFound;
        public event Action<RadioLine> LineAdded;
        public event Action<DecisionKind> Decided;

        public ContactSession(VesselData vessel, VesselRecord record, ResourceState resources)
        {
            Vessel = vessel;
            Record = record;
            Resources = resources;
            Say(Speaker.Static, vessel.hail);
        }

        public void Accept()
        {
            if (State != ContactState.Hailing) return;
            State = ContactState.Active;
            Record.contacted = true;
            TimeLeft = Rules.DecisionTime;
            Say(Speaker.Vessel, Vessel.intro);
            Fire(HorrorTrigger.OnAccept);
        }

        public void Tick(float dt)
        {
            if (State != ContactState.Active || dt <= 0) return;

            if (RunningCheck.HasValue)
            {
                CheckRemaining -= dt;
                if (CheckRemaining <= 0.0001f) CompleteCheck();
            }

            if (HasTimer && State == ContactState.Active)
            {
                TimeLeft -= dt;
                if (TimeLeft <= 0)
                {
                    TimeLeft = 0;
                    RunningCheck = null;
                    CheckRemaining = 0;
                    Decide(DecisionKind.LostInFog);
                    Say(Speaker.System, "Сигнал тонет в тумане. Судно больше не отвечает.");
                }
            }
        }

        // ---------- радио ----------

        public bool IsTopicOpen(TopicKind kind) => Record.topics.Contains(kind);

        public bool CanOpenTopic(TopicKind kind) =>
            State == ContactState.Active && !IsTopicOpen(kind) && Vessel.Topic(kind) != null;

        /// <summary>Открывает тему один раз. Возвращает данные темы или null, если нельзя.</summary>
        public TopicData OpenTopic(TopicKind kind)
        {
            if (!CanOpenTopic(kind)) return null;
            var topic = Vessel.Topic(kind);
            Record.topics.Add(kind);
            Say(Speaker.Keeper, topic.question);
            Say(Speaker.Vessel, topic.answer);
            AddClue(topic.clueId);
            Fire(kind == TopicKind.Route ? HorrorTrigger.OnTopicRoute
                : kind == TopicKind.Crew ? HorrorTrigger.OnTopicCrew
                : HorrorTrigger.OnTopicIncident);
            return topic;
        }

        /// <summary>Доп. вопросы, открытые найденными уликами. Пусто, если доп. вопрос уже задан.</summary>
        public List<FollowUpData> AvailableFollowUps()
        {
            var list = new List<FollowUpData>();
            if (State != ContactState.Active || Record.AskedFollowUp) return list;
            foreach (var f in Vessel.followUps)
                if (Record.clues.Contains(f.triggerClueId)) list.Add(f);
            return list;
        }

        public bool AskFollowUp(FollowUpData followUp)
        {
            if (followUp == null || !AvailableFollowUps().Contains(followUp)) return false;
            Record.followUpClue = followUp.triggerClueId;
            Say(Speaker.Keeper, followUp.question);
            Say(Speaker.Vessel, followUp.answer);
            Fire(HorrorTrigger.OnFollowUp);
            return true;
        }

        // ---------- проверки ----------

        public bool CanStartCheck(CheckType type) =>
            State == ContactState.Active && !RunningCheck.HasValue && ChecksLeft > 0
            && !Record.checks.Contains(type) && Vessel.Check(type) != null && Resources.CanAfford(type);

        /// <summary>Выбор сразу тратит попытку (и топливо для осмотра); результат — по истечении длительности.</summary>
        public bool StartCheck(CheckType type)
        {
            if (!CanStartCheck(type)) return false;
            Record.checks.Add(type);
            Resources.SpendFuel(Rules.CheckFuelCost(type));
            RunningCheck = type;
            CheckRemaining = Rules.CheckDuration(type);
            return true;
        }

        public bool IsCheckDone(CheckType type) => Record.checks.Contains(type) && RunningCheck != type;

        void CompleteCheck()
        {
            var type = RunningCheck.Value;
            RunningCheck = null;
            CheckRemaining = 0;
            var data = Vessel.Check(type);
            Say(Speaker.System, data.result);
            AddClue(data.clueId);
            CheckCompleted?.Invoke(data);
            Fire(type == CheckType.Registry ? HorrorTrigger.OnRegistry
                : type == CheckType.Lamp ? HorrorTrigger.OnLamp
                : HorrorTrigger.OnInspection);
        }

        // ---------- решение ----------

        public void SetMark(TrustMark mark) => Record.mark = mark;

        public bool CanDecide => State == ContactState.Active && !RunningCheck.HasValue;
        public bool CanGuide => CanDecide && Resources.CanStartGuide;

        public bool DecideGuide()
        {
            if (!CanGuide) return false;
            Decide(DecisionKind.Guide);
            Say(Speaker.Vessel, Vessel.guideLine);
            Fire(HorrorTrigger.OnGuideStart);
            return true;
        }

        public bool DecideRefuse()
        {
            if (!CanDecide) return false;
            Decide(DecisionKind.Refuse);
            Say(Speaker.Vessel, Vessel.refuseLine);
            Fire(HorrorTrigger.OnRefuse);
            return true;
        }

        void Decide(DecisionKind kind)
        {
            State = ContactState.Decided;
            Record.decision = kind;
            Decided?.Invoke(kind);
        }

        // ---------- служебное ----------

        public void Fire(HorrorTrigger trigger)
        {
            foreach (var h in Vessel.horror)
                if (h.trigger == trigger) Horror?.Invoke(h);
        }

        void AddClue(string clueId)
        {
            if (string.IsNullOrEmpty(clueId) || Record.clues.Contains(clueId)) return;
            Record.clues.Add(clueId);
            ClueFound?.Invoke(clueId);
        }

        void Say(Speaker speaker, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var line = new RadioLine(speaker, text);
            Log.Add(line);
            LineAdded?.Invoke(line);
        }
    }
}
