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

        public VesselRecord() { }
        public VesselRecord(string id) { this.id = id; }

        public bool AskedFollowUp => !string.IsNullOrEmpty(followUpClue);
        public bool Arrived => guideResult == GuideResult.Arrived;
        public bool Finished => decision == DecisionKind.Refuse || decision == DecisionKind.LostInFog
                                || (decision == DecisionKind.Guide && guideResult != GuideResult.None);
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
