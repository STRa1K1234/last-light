using LastLight.Core;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Данные кампании (суда, ночи, финалы) как ассет. Создаётся из DefaultCampaign в редакторе.</summary>
    [CreateAssetMenu(menuName = "Last Light/Campaign", fileName = "Campaign")]
    public class CampaignAsset : ScriptableObject
    {
        public CampaignData data;
    }
}
