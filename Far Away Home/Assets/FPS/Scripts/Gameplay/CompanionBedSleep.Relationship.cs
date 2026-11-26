using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        internal bool IsSeparated => PlayerPrefs.GetInt(AffectionKey + ".Separated") != 0;
        internal bool HasEstablishedRelationship => PlayerPrefs.GetInt(AffectionKey + ".Established") != 0;
        internal static bool IsDesignerSlotSeparated(int slot) =>
            PlayerPrefs.GetInt("FarAwayHome.Affection.Designer." + slot + ".Separated") != 0;

        void RecordPartnerAttention()
        {
            string key = AffectionKey + ".Established";
            if (PlayerPrefs.GetInt(key) != 0) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }
    }
}
