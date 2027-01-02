using System;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamEconomy : MonoBehaviour
    {
        public const int StartingCredits = 10000;
        const int StartingBalanceVersion = 1;
        internal const int StandardKit = 0, FieldJacket = 1, EvaSuit = 2;

        [Serializable] public sealed class AllyWallet { public string id; public int credits; }
        [Serializable] public sealed class State
        {
            public int credits=StartingCredits, jobs, playerOutfit, allyOutfit, vehicleThefts, reportedVehicleThefts;
            public int startingBalanceVersion;
            public float hunger=100f, solar=2f;
            public FoodState food;
            public HelixFishingState helixFishing;
            public System.Collections.Generic.List<AllyWallet> allyCredits = new();
            public System.Collections.Generic.List<string> keepWaterClothes = new();
            public bool ownPlayerJacket, ownAllyClothes, maximeStaysOnCarrier;
            public bool extendedShield;
            public string carrierSpouse;
            public System.Collections.Generic.List<string> carrierRecruits = new();
            public System.Collections.Generic.List<FieldTerminal.InventoryItem> inventory = new();
            public System.Collections.Generic.List<string> unlockedPanels=new(),lootedCaches=new();
            public System.Collections.Generic.List<ClothingPurchase> clothing = new();
            public System.Collections.Generic.List<string> savedClothing = new();
            public string wornPlayerClothing;
            public int recoveredClothing, recoveredParts;
        }

        public Light[] HomeLights;
        public State Data = new();
        public static FreeRoamEconomy Instance { get; private set; }
        public static float RestMultiplier => Instance ? Mathf.Lerp(.40f,1f,Instance.Data.hunger/70f) : 1f;
        public float OutputKw { get; private set; }
        bool lightsOn=true;

        void Awake()
        {
            Instance = this;
            EventManager.AddListener<EnemyKillEvent>(RecoverClassicEnemy);
        }

        void OnDestroy()
        {
            EventManager.RemoveListener<EnemyKillEvent>(RecoverClassicEnemy);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float hours=Time.deltaTime/60f;
            UpdateHouseholdFood();
            var sun=RenderSettings.sun;
            OutputKw=sun?Mathf.Max(0f,Vector3.Dot(-sun.transform.forward,Vector3.up))*2.2f:0f;
            Data.solar=Mathf.Clamp(Data.solar+(OutputKw-.35f)*hours,0f,5f);
            bool available=Data.solar>.015f||OutputKw>.35f;
            if(available==lightsOn)return;
            lightsOn=available;
            if(HomeLights!=null)
                foreach(var lamp in HomeLights) if(lamp) lamp.enabled=lightsOn;
        }

        internal void InitializeStartingBalance()
        {
            if (Data.startingBalanceVersion >= StartingBalanceVersion) return;
            Data.credits = Math.Max(Data.credits, StartingCredits);
            Data.startingBalanceVersion = StartingBalanceVersion;
        }

        public void Restore(State state)
        {
            if (state == null) return;
            Data = state;
            var shield=GetComponent<FreeRoamSession>()?.Player?.GetComponent<MainHubPlayerShield>();
            if (shield) shield.ExtendedProtection=state.extendedShield;
            InitializeStartingBalance();
        }

        public void FinishJob()
        {
            Data.credits+=35;
            Data.jobs++;
            Commit();
        }

        public bool BuyMeal(Health health,int price=12)
        {
            if(Data.credits<price||!health)return false;
            Data.credits-=price;
            EatFood(48f, foodPurchased: true);
            health.Heal(health.MaxHealth*.32f);
            Commit();
            return true;
        }

        public bool BuyPlayerJacket()
        {
            if(!Data.ownPlayerJacket)
            {
                if(Data.credits<38)return false;
                Data.credits-=38;
                Data.ownPlayerJacket=true;
            }
            Data.playerOutfit = Data.playerOutfit == FieldJacket ? StandardKit : FieldJacket;
            Data.wornPlayerClothing = null;
            Commit();
            return true;
        }

        public bool BuyAllyClothes(CompanionBedSleep ally)
        {
            if(!ally || (!Data.ownAllyClothes && Data.credits<30))return false;
            int choice=1-Data.allyOutfit;
            if(!ally.ApplyPurchasedOutfit(choice))return false;
            if(!Data.ownAllyClothes){Data.credits-=30;Data.ownAllyClothes=true;}
            Data.allyOutfit=choice;
            ClearStoreAllyOutfit(ally);
            Commit();
            return true;
        }

        public bool IsPanelUnlocked(string id)=>Data.unlockedPanels?.Contains(id)==true;
        public bool IsCacheLooted(string id)=>Data.lootedCaches?.Contains(id)==true;
        public void UnlockPanel(string id)
        {
            if(string.IsNullOrWhiteSpace(id)||IsPanelUnlocked(id))return;
            Data.unlockedPanels??=new();Data.unlockedPanels.Add(id);Commit();
        }
        public bool TryLootCache(string id,int credits)
        {
            if(string.IsNullOrWhiteSpace(id)||!IsPanelUnlocked(id)||IsCacheLooted(id))return false;
            Data.lootedCaches??=new();Data.lootedCaches.Add(id);
            Data.credits+=Mathf.Clamp(credits,0,10000);Commit();return true;
        }
        public void Commit()=>GetComponent<FreeRoamSession>()?.SaveNow();
    }
}
