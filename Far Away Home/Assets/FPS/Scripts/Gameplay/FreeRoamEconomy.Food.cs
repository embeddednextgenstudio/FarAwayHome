using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal enum FishingDisposition { Keep, Sell, Release }

    [Serializable]
    public sealed class HelixFishingState
    {
        [Serializable]
        public sealed class Record { public string id; public int caught; public float bestKg; }
        public List<Record> records = new();
        public int total, released, derbyCatches, derbyDay = -1;
        internal Record Find(string id) => records?.Find(record => record != null && record.id == id);
    }

    internal static class HelixCatch
    {
        internal const int DerbyTarget = 5, DerbyReward = 140;
        internal static readonly (string Id, string Name, float MinKg, float MaxKg, float Strength, float RunSpeed, int Rate)[] Species =
        {
            ("glassfin", "Glassfin", .25f, .8f, .75f, 2.8f, 13),
            ("rustback", "Rustback perch", .5f, 1.65f, .95f, 2.45f, 18),
            ("basalt", "Basalt trout", 1.1f, 3.65f, 1.15f, 2.2f, 24),
            ("aurora", "Aurora sturgeon", 3.4f, 7.8f, 1.34f, 1.85f, 32)
        };
        internal static int SaleValue(int species, float kg) => Mathf.RoundToInt(8f + kg * Species[species].Rate);
    }

    public sealed partial class FreeRoamEconomy
    {
        internal const double DayHours = 24d;
        internal const double WeekHours = 7d * DayHours;
        internal const double SickAfter = WeekHours + DayHours;
        const float FallbackHoursPerSecond = .02f;
        internal const string Milk = "baby-milk";
        internal const string Fruit = "garden-fruit", Greens = "garden-greens", Salad = "fresh-salad",
            FruitBowl = "fruit-bowl", Stew = "vegetable-stew", LakeFish = "lake-helix-fish";

        [Serializable] public sealed class FoodState
        {
            public double hours, lastMeal, lastPurchase, lastHouseholdMeal;
            public int lastHarvestDay = -1;
            public bool playerSick, householdSick;
            public double lastReminderAt = -WeekHours;
            public double lastMilkPurchase;
            public bool milkReminded;
        }

        internal FoodState Food => Data.food ??= new FoodState();
        internal int HarvestDay => (int)(Food.hours / DayHours);
        internal bool CanHarvest => Food.lastHarvestDay < HarvestDay;
        internal static bool IsKitchenFood(string id) => id == Fruit || id == Greens || id == LakeFish || IsPrepared(id);
        internal static bool CanGiftFood(string id) => IsKitchenFood(id) || id == "ration";
        internal static bool IsPrepared(string id) => id == Salad || id == FruitBowl || id == Stew;

        internal static string FoodName(string id) => id switch
        {
            Fruit => "Garden fruit", Greens => "Fresh greens", Salad => "Garden salad",
            FruitBowl => "Fruit bowl", Stew => "Vegetable stew", Milk => "Baby milk",
            LakeFish => "Lake Helix fish", _ => "Food"
        };

        internal static float Nourishment(string id) => id == Fruit || id == Greens ? 30f : id == LakeFish ? 36f : id == Stew ? 85f : 65f;

        internal HelixFishingState HelixFishing => Data.helixFishing ??= new HelixFishingState();

        internal bool RecordHelixCatch(int species, float kg, FishingDisposition disposition, out int credits, out bool prize)
        {
            credits = 0;
            prize = false;
            if (!TryGetComponent<FreeRoamSession>(out var session) || !session.CanManageSaves ||
                (uint)species >= HelixCatch.Species.Length || !float.IsFinite(kg) || kg <= 0f) return false;

            var stats = HelixFishing;
            var id = HelixCatch.Species[species].Id;
            var entry = stats.Find(id);
            if (entry == null)
            {
                entry = new HelixFishingState.Record { id = id };
                (stats.records ??= new()).Add(entry);
            }
            entry.caught++;
            entry.bestKg = Mathf.Max(entry.bestKg, kg);
            stats.total++;
            if (disposition == FishingDisposition.Keep)
                (Data.inventory ??= new()).Add(new FieldTerminal.InventoryItem { Item = LakeFish });
            else if (disposition == FishingDisposition.Sell)
                credits = HelixCatch.SaleValue(species, kg);
            else stats.released++;

            int day = HarvestDay;
            if (stats.derbyDay != day)
            {
                stats.derbyDay = day;
                stats.derbyCatches = 0;
            }
            stats.derbyCatches++;
            if (stats.derbyCatches == HelixCatch.DerbyTarget)
            {
                prize = true;
                credits += HelixCatch.DerbyReward;
            }
            Data.credits += credits;
            Commit();
            return true;
        }

        void UpdateHouseholdFood()
        {
            var session = GetComponent<FreeRoamSession>();
            if (!session || !session.Player || session.Player.IsDead || session.OpeningInProgress ||
                Time.timeScale <= 0f || PhotoMode.IsActive || MarsInvasion.CapturesInput) return;

            var world = Social.SocialWorld.Instance;
            float rate = world ? world.HoursPerRealSecond : FallbackHoursPerSecond;
            Food.hours += Time.deltaTime * Mathf.Max(0f, rate);
            Data.hunger = Mathf.Max(0f, Data.hunger - Time.deltaTime * rate * (100f / (float)SickAfter));
            if (Food.hours - Food.lastPurchase >= WeekHours && Food.hours - Food.lastReminderAt >= WeekHours)
            {
                Food.lastReminderAt = Food.hours;
                session.Notify("Weekly groceries are due · Visit a food store.");
            }
            if (!Food.playerSick && Food.hours - Food.lastMeal >= SickAfter)
            {
                Food.playerSick = true;
                ApplyMildSickness(session.Player.GetComponent<Health>());
                session.Notify("You feel unwell from missing meals. Eat at home or buy a meal.");
                Commit();
            }
            if (!Food.householdSick && Food.hours - Food.lastHouseholdMeal >= SickAfter &&
                CompanionBedSleep.ActiveResidents.Count > 0)
            {
                Food.householdSick = true;
                foreach (var ally in CompanionBedSleep.ActiveResidents)
                    if (ally && !ally.IsSeparated && ally.HomeInterior && (!world || !world.AllyFedRecently(ally, SickAfter)))
                        ApplyMildSickness(ally.GetComponent<Health>());
                if (!Food.playerSick) session.Notify("The household needs a meal · Serve food from the kitchen.");
                Commit();
            }
        }

        internal static void ApplyMildSickness(Health health)
        {
            if (health && health.CurrentHealth > 0f)
                health.CurrentHealth = Mathf.Min(health.CurrentHealth, health.MaxHealth * .5f);
        }

        internal bool BuyMilk()
        {
            if (Data.credits < 5) return false;
            Data.credits -= 5;
            (Data.inventory ??= new()).Add(new FieldTerminal.InventoryItem { Item = Milk });
            Food.lastMilkPurchase = Food.hours;
            Food.milkReminded = false;
            MarkFoodPurchase();
            Commit();
            return true;
        }

        internal void MarkFoodPurchase()
        {
            Food.lastPurchase = Food.hours;
        }

        internal void EatFood(float nourishment, bool foodPurchased = false)
        {
            Food.lastMeal = Food.hours;
            Food.playerSick = false;
            if (foodPurchased) MarkFoodPurchase();
            Data.hunger = Mathf.Min(100f, Data.hunger + nourishment);
        }

        internal void FeedHousehold(string meal, Health playerHealth)
        {
            EatFood(Nourishment(meal));
            Food.lastHouseholdMeal = Food.hours;
            Food.householdSick = false;
            if (playerHealth) playerHealth.Heal(playerHealth.MaxHealth * .25f);
            foreach (var ally in CompanionBedSleep.ActiveResidents)
                if (ally && !ally.IsSeparated && ally.HomeInterior && ally.TryGetComponent<Health>(out var health))
                    health.Heal(health.MaxHealth * .25f);
        }

        internal bool Harvest()
        {
            if (!CanHarvest) return false;
            Food.lastHarvestDay = HarvestDay;
            var items = Data.inventory ??= new List<FieldTerminal.InventoryItem>();
            for (int i = 0; i < 2; i++)
            {
                items.Add(new FieldTerminal.InventoryItem { Item = Fruit });
                items.Add(new FieldTerminal.InventoryItem { Item = Greens });
            }
            Commit();
            return true;
        }
    }
}
