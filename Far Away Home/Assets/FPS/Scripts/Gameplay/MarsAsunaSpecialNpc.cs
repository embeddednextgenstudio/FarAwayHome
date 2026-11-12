using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Story NPC marker for Asuna. Companion recruitment is deliberately locked
    /// until a future mission system explicitly enables it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MarsAsunaSpecialNpc : MonoBehaviour
    {
        public enum AsunaState { MedicalBayResident, CompanionUnlocked, Recruited }

        [Header("Story identity")]
        public string DisplayName = "Asuna";
        [TextArea] public string Background =
            "Medical and field-support specialist stationed in the ship's Medical Bay.";
        [TextArea] public string Introduction =
            "I'm Asuna. I help keep the crew alive out here. We can talk when things calm down.";

        [Header("Future companion integration")]
        [SerializeField] AsunaState state = AsunaState.MedicalBayResident;
        public AsunaState State { get { return state; } }
        public bool CanRecruit { get { return state == AsunaState.CompanionUnlocked; } }
        public bool IsRecruited { get { return state == AsunaState.Recruited; } }

        public void UnlockCompanion()
        {
            if (state == AsunaState.MedicalBayResident)
                state = AsunaState.CompanionUnlocked;
        }

        public bool TryRecruit()
        {
            if (!CanRecruit) return false;
            state = AsunaState.Recruited;
            // Future mission integration should attach the game's actual companion AI.
            return true;
        }
    }
}
