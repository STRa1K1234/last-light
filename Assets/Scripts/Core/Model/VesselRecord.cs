using System;
using System.Collections.Generic;

namespace LastLight.Core
{
    /// <summary>Карточка судна в журнале: что спросил игрок, что проверил, как решил. Истинный тип здесь не хранится.</summary>
    [Serializable]
    public class VesselRecord
    {
        public string id;
        public bool contacted;
        public List<TopicKind> topics = new List<TopicKind>();
        public List<CheckType> checks = new List<CheckType>();
        public List<string> clues = new List<string>();
        public string followUpClue = "";
        public TrustMark mark;
        public DecisionKind decision;
        public GuideResult guideResult;
        public bool cargoDelivered;
        public bool incidentApplied;
        public bool reported;

        public VesselRecord() { }
        public VesselRecord(string id) { this.id = id; }

        public bool AskedFollowUp => !string.IsNullOrEmpty(followUpClue);
        public bool Arrived => guideResult == GuideResult.Arrived;
        public bool Finished => Outcome != VesselOutcome.Pending;

        public VesselOutcome Outcome
        {
            get
            {
                switch (decision)
                {
                    case DecisionKind.Refuse: return VesselOutcome.Refused;
                    case DecisionKind.LostInFog: return VesselOutcome.Fog;
                    case DecisionKind.Guide:
                        if (guideResult == GuideResult.Arrived) return VesselOutcome.Arrived;
                        return guideResult == GuideResult.None ? VesselOutcome.Pending : VesselOutcome.Lost;
                    default: return VesselOutcome.Pending;
                }
            }
        }

        public VesselRecord Clone()
        {
            var c = (VesselRecord)MemberwiseClone();
            c.topics = new List<TopicKind>(topics);
            c.checks = new List<CheckType>(checks);
            c.clues = new List<string>(clues);
            return c;
        }
    }

    /// <summary>Журнал: карточки всех судов, с которыми был контакт.</summary>
    [Serializable]
    public class Journal
    {
        public List<VesselRecord> records = new List<VesselRecord>();

        public VesselRecord Get(string id)
        {
            foreach (var r in records) if (r.id == id) return r;
            var created = new VesselRecord(id);
            records.Add(created);
            return created;
        }

        public bool Has(string id)
        {
            foreach (var r in records) if (r.id == id) return true;
            return false;
        }

        public Journal Clone()
        {
            var j = new Journal();
            foreach (var r in records) j.records.Add(r.Clone());
            return j;
        }
    }

    [Serializable]
    public class RadioLine
    {
        public Speaker speaker;
        public string text;
        public RadioLine() { }
        public RadioLine(Speaker speaker, string text) { this.speaker = speaker; this.text = text; }
    }
}
