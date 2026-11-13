using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Per-player credits; purchases and kill rewards go through this component.</summary>
    [DisallowMultipleComponent]
    public sealed class GunShopWallet : MonoBehaviour
    {
        [Min(0)] public int StartingCredits = 100;
        [Tooltip("Save credits between play sessions on this machine.")]
        public bool SaveCredits = true;

        public int Credits { get; private set; }
        public event Action<int> BalanceChanged;

        string SaveKey { get { return "FarAwayHome.GunShop.Credits"; } }

        void Awake()
        {
            Credits = SaveCredits ? PlayerPrefs.GetInt(SaveKey, StartingCredits) : StartingCredits;
            Credits = Mathf.Max(0, Credits);
        }

        public void Earn(int amount)
        {
            if (amount <= 0) return;
            Credits = (int)Math.Min(int.MaxValue, (long)Credits + amount);
            Persist();
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0 || Credits < amount) return false;
            Credits -= amount;
            Persist();
            return true;
        }

        public void Refund(int amount) { Earn(amount); }

        void Persist()
        {
            if (SaveCredits)
            {
                PlayerPrefs.SetInt(SaveKey, Credits);
                PlayerPrefs.Save();
            }
            BalanceChanged?.Invoke(Credits);
        }
    }
}
