using System;
using System.Collections.Generic;

namespace LastLight.Core
{
    /// <summary>
    /// Машина состояний кампании:
    /// Intro → [Briefing → (AwaitContact → Contact → Guiding? → VesselResult) ×3 → NightEnd → Dawn → Prep]×3 → Ending.
    /// Перед первой ночью подготовки нет; после третьей ночи тоже рассвет; гавань ≤ 0 на рассвете — поражение
    /// до подготовки. Время приходит снаружи (<see cref="Tick"/>, <see cref="TickGuide"/>), пауза — отсутствие тиков.
    /// </summary>
    public class NightManager
    {
        public CampaignData Data { get; }
        public Phase Phase { get; private set; } = Phase.Intro;
        public int NightIndex { get; private set; }
        public int VesselIndex { get; private set; }
        public ResourceState Resources { get; private set; } = new ResourceState();
        public Journal Journal { get; private set; } = new Journal();
        public List<DawnReport> Reports { get; private set; } = new List<DawnReport>();

        public ContactSession Contact { get; private set; }
        public BeamGuide Beam { get; private set; }
        public EndingResult Ending { get; private set; }

        public NightData Night => Data.nights[NightIndex];
        public VesselData CurrentVessel => VesselIndex < Night.vessels.Count ? Night.vessels[VesselIndex] : null;
        public VesselRecord CurrentRecord => CurrentVessel == null ? null : Journal.Get(CurrentVessel.id);
        /// <summary>Номер контакта в ночи, 1..3.</summary>
        public int ContactNumber => Math.Min(VesselIndex + 1, Night.vessels.Count);
        public bool IsLastNight => NightIndex >= Data.nights.Count - 1;
        public DawnReport LastReport => Reports.Count > 0 ? Reports[Reports.Count - 1] : null;
        public bool CanSave => Phase == Phase.Briefing;

        public event Action<Phase> PhaseChanged;
        public event Action<HorrorEventData> Horror;
        public event Action<GuideResult> GuideFinished;

        public NightManager(CampaignData data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public static NightManager FromSave(CampaignData data, SaveData save)
        {
            var m = new NightManager(data);
            if (save == null || !save.IsValid || save.nightIndex >= data.nights.Count) return m;
            m.NightIndex = save.nightIndex;
            m.Resources = save.resources.Clone();
            m.Journal = new Journal();
            foreach (var r in save.records) m.Journal.records.Add(r.Clone());
            m.Reports = new List<DawnReport>();
            foreach (var r in save.reports) m.Reports.Add(r.Clone());
            m.VesselIndex = 0;
            m.Phase = Phase.Briefing;
            return m;
        }

        public SaveData CreateSave()
        {
            var s = new SaveData { nightIndex = NightIndex, resources = Resources.Clone() };
            foreach (var r in Journal.records) s.records.Add(r.Clone());
            foreach (var r in Reports) s.reports.Add(r.Clone());
            return s;
        }

        /// <summary>Реплики брифинга текущей ночи, чьи условия выполнены журналом.</summary>
        public List<string> BriefingCallbacks()
        {
            var list = new List<string>();
            foreach (var c in Night.callbacks)
                if (Journal.Has(c.vesselId) && Journal.Get(c.vesselId).Outcome == c.outcome && !string.IsNullOrEmpty(c.text))
                    list.Add(c.text);
            return list;
        }

        // ---------- переходы ----------

        public void BeginCampaign()
        {
            if (Phase != Phase.Intro) return;
            NightIndex = 0;
            SetPhase(Phase.Briefing);
        }

        public void EndBriefing()
        {
            if (Phase != Phase.Briefing) return;
            VesselIndex = 0;
            SetPhase(Phase.AwaitContact);
        }

        /// <summary>Кнопка «Радио»: открыть контакт с очередным судном.</summary>
        public bool OpenContact()
        {
            if (Phase != Phase.AwaitContact || CurrentVessel == null) return false;
            Contact = new ContactSession(CurrentVessel, CurrentRecord, Resources);
            Contact.Horror += h => Horror?.Invoke(h);
            Beam = null;
            SetPhase(Phase.Contact);
            return true;
        }

        public void Tick(float dt)
        {
            if (Phase != Phase.Contact || Contact == null) return;
            Contact.Tick(dt);
            if (Contact.State == ContactState.Decided && Contact.Record.decision == DecisionKind.LostInFog)
                FinishVessel();
        }

        /// <summary>«Провести»: решение необратимо, начинается проводка лучом.</summary>
        public bool Guide()
        {
            if (Phase != Phase.Contact || Contact == null || !Contact.DecideGuide()) return false;
            Beam = new BeamGuide(Resources);
            Beam.Finished += OnGuideFinished;
            SetPhase(Phase.Guiding);
            return true;
        }

        /// <summary>«Отказать»: груз и спасение не начисляются.</summary>
        public bool Refuse()
        {
            if (Phase != Phase.Contact || Contact == null || !Contact.DecideRefuse()) return false;
            FinishVessel();
            return true;
        }

        public void TickGuide(float dt, bool lightHeld, bool shipInBeam)
        {
            if (Phase != Phase.Guiding || Beam == null) return;
            Beam.Tick(dt, lightHeld, shipInBeam);
        }

        void OnGuideFinished(GuideResult result)
        {
            var record = CurrentRecord;
            record.guideResult = result;
            if (result == GuideResult.Arrived) DeliverCargo(CurrentVessel, record);
            Contact.Fire(result == GuideResult.Arrived ? HorrorTrigger.OnArrive : HorrorTrigger.OnLost);
            GuideFinished?.Invoke(result);
            FinishVessel();
        }

        void DeliverCargo(VesselData vessel, VesselRecord record)
        {
            if (record.cargoDelivered || vessel.kind != VesselKind.Human) return;
            record.cargoDelivered = true;
            Resources.RescuedVessels++;
            switch (vessel.cargo)
            {
                case CargoType.People: Resources.RescuedPeople++; break;
                case CargoType.Fuel: Resources.AddFuel(Rules.CargoFuel); break;
                case CargoType.Materials: Resources.AddHarbor(Rules.CargoMaterials); break;
            }
        }

        void FinishVessel()
        {
            if (Phase == Phase.VesselResult) return;
            if (CurrentRecord.Outcome != VesselOutcome.Arrived) Resources.LostVessels++;
            SetPhase(Phase.VesselResult);
        }

        public void NextVessel()
        {
            if (Phase != Phase.VesselResult) return;
            Contact = null;
            Beam = null;
            VesselIndex++;
            SetPhase(VesselIndex < Night.vessels.Count ? Phase.AwaitContact : Phase.NightEnd);
        }

        /// <summary>Скрытые последствия ночи: инциденты подражателей и отчёт порта.</summary>
        public void ToDawn()
        {
            if (Phase != Phase.NightEnd) return;
            var report = new DawnReport { night = Night.number };
            foreach (var v in Night.vessels)
            {
                var r = Journal.Get(v.id);
                if (r.reported) continue;
                r.reported = true;
                switch (r.Outcome)
                {
                    case VesselOutcome.Arrived:
                        if (v.kind == VesselKind.Mimic && !r.incidentApplied)
                        {
                            r.incidentApplied = true;
                            Resources.Incidents++;
                            report.incidents++;
                            float before = Resources.Harbor;
                            Resources.AddHarbor(-Rules.MimicDamage);
                            report.damage += before - Resources.Harbor;
                            Add(report, v.dawnIncident);
                        }
                        else Add(report, v.dawnArrived);
                        break;
                    case VesselOutcome.Refused: Add(report, v.dawnRefused); break;
                    case VesselOutcome.Fog: Add(report, v.dawnFog); break;
                    default: Add(report, v.dawnLost); break;
                }
            }
            report.rescuedVessels = Resources.RescuedVessels;
            report.rescuedPeople = Resources.RescuedPeople;
            report.lostVessels = Resources.LostVessels;
            report.harborAfter = Resources.Harbor;
            report.fuelAfter = Resources.Fuel;
            report.nextWarning = IsLastNight ? null : Data.nights[NightIndex + 1].warning;
            Reports.Add(report);
            SetPhase(Phase.Dawn);
        }

        static void Add(DawnReport report, string line)
        {
            if (!string.IsNullOrEmpty(line)) report.lines.Add(line);
        }

        public void EndDawn()
        {
            if (Phase != Phase.Dawn) return;
            if (Resources.Harbor <= 0) Finish(EndingKind.HarborFallen);
            else if (IsLastNight) Finish(Resources.RescuedVessels >= Rules.EvacuationThreshold ? EndingKind.Evacuation
                : Resources.RescuedVessels > 0 ? EndingKind.TooLittleLight : EndingKind.EmptyHarbor);
            else SetPhase(Phase.Prep);
        }

        public bool ChoosePrep(PrepChoice choice)
        {
            if (Phase != Phase.Prep) return false;
            Resources.ApplyPrep(choice);
            NightIndex++;
            VesselIndex = 0;
            SetPhase(Phase.Briefing);
            return true;
        }

        // ---------- финал ----------

        public EchoFate Echo
        {
            get
            {
                if (!Journal.Has(Data.echoVesselId)) return EchoFate.Unknown;
                switch (Journal.Get(Data.echoVesselId).Outcome)
                {
                    case VesselOutcome.Arrived: return EchoFate.Admitted;
                    case VesselOutcome.Lost: return EchoFate.Lost;
                    case VesselOutcome.Refused:
                    case VesselOutcome.Fog: return EchoFate.Refused;
                    default: return EchoFate.Unknown;
                }
            }
        }

        void Finish(EndingKind kind)
        {
            var data = Data.Ending(kind);
            var echo = Echo;
            Ending = new EndingResult
            {
                kind = kind,
                title = data?.title ?? kind.ToString(),
                text = data?.text ?? "",
                echo = echo,
                echoLine = echo == EchoFate.Admitted ? Data.echoAdmitted
                    : echo == EchoFate.Refused ? Data.echoRefused
                    : echo == EchoFate.Lost ? Data.echoLost : "",
                incidentsLine = Resources.Incidents == 0 ? Data.incidentsNone
                    : Resources.Incidents == 1 ? Data.incidentsSome : Data.incidentsMany,
                rescuedVessels = Resources.RescuedVessels,
                rescuedPeople = Resources.RescuedPeople,
                lostVessels = Resources.LostVessels,
                incidents = Resources.Incidents,
                harbor = Resources.Harbor,
            };
            SetPhase(Phase.Ending);
        }

        void SetPhase(Phase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
