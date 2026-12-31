using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FreeRoamEconomy
    {
        [Serializable]
        public sealed class ClothingPurchase
        {
            public string sku, wearer;
            public bool equipped;
        }

        internal readonly struct ClothingProduct
        {
            public readonly string Id, Name;
            public readonly int Price, AllyOutfit;
            public readonly Color Swatch;
            public bool Womenswear => AllyOutfit < CompanionBedSleep.StoreSlateJacket;
            public bool Lingerie => AllyOutfit is CompanionBedSleep.StorePlum or CompanionBedSleep.StoreIvory;

            public ClothingProduct(string id, string name, int price, Color swatch, int allyOutfit)
            {
                Id = id;
                Name = name;
                Price = price;
                Swatch = swatch;
                AllyOutfit = allyOutfit;
            }
        }

        internal static readonly ClothingProduct[] ClothingCatalog =
        {
            new("cw-slate", "Slate field jacket", 89, new Color(.22f,.33f,.49f), CompanionBedSleep.StoreSlateJacket),
            new("cw-russet", "Russet field jacket", 89, new Color(.60f,.27f,.16f), CompanionBedSleep.StoreRussetJacket),
            new("cw-sage", "Sage field jacket", 89, new Color(.30f,.44f,.35f), CompanionBedSleep.StoreSageJacket),
            new("cw-casual", "T-shirt and trousers", 52, new Color(.80f,.76f,.64f), 1),
            new("cw-active", "Tank and leggings", 60, new Color(.30f,.40f,.48f), CompanionBedSleep.StoreTraining),
            new("cw-skirt", "T-shirt and skirt", 64, new Color(.63f,.44f,.52f), CompanionBedSleep.StoreSkirt),
            new("cw-plum", "Plum lingerie set", 37, new Color(.42f,.21f,.37f), CompanionBedSleep.StorePlum),
            new("cw-ivory", "Ivory lingerie set", 37, new Color(.91f,.85f,.73f), CompanionBedSleep.StoreIvory),
        };
        internal const int ClothingResalePrice = 24, PartsResalePrice = 12;

        internal static Color PlayerJacketColor(Color fallback)
        {
            var economy = Instance;
            if (!economy || economy.Data.playerOutfit != FieldJacket) return fallback;
            string sku = economy.Data.wornPlayerClothing;
            foreach (var product in ClothingCatalog)
                if (!product.Womenswear && product.Id == sku) return product.Swatch;
            return fallback;
        }

        internal bool OwnsClothing(ClothingProduct product, CompanionBedSleep ally) =>
            Data.clothing?.Exists(item => item.sku == product.Id && item.wearer == ClothingWearer(product, ally)) == true;

        internal bool IsWearingClothing(ClothingProduct product, CompanionBedSleep ally)
        {
            if (!ally && !product.Womenswear)
                return Data.playerOutfit == FieldJacket && Data.wornPlayerClothing == product.Id;
            return ally && ally.WornStoreFit == product.AllyOutfit &&
                Data.clothing?.Exists(item => item.equipped && item.sku == product.Id &&
                    item.wearer == ClothingWearer(product, ally)) == true;
        }

        static string ClothingWearer(ClothingProduct product, CompanionBedSleep ally) =>
            ally ? FieldTerminal.AllyInventoryId(ally) : product.Womenswear ? null : "player";

        internal string OrderClothing(ClothingProduct product, CompanionBedSleep ally, bool equip)
        {
            var wearer = ClothingWearer(product, ally);
            if (wearer == null) return "Choose an available ally.";
            if (ally && !ally.CanWearStoreOutfit(product.AllyOutfit))
                return "This outfit does not fit the active ally's model.";

            Data.clothing ??= new();
            var owned = Data.clothing.Find(item => item.sku == product.Id && item.wearer == wearer);
            if (owned == null && Data.credits < product.Price) return "Not enough credits.";
            if (equip && ally && !ally.ApplyPurchasedOutfit(product.AllyOutfit))
                return "The ally cannot change outfits right now.";

            if (owned == null)
            {
                owned = new ClothingPurchase { sku = product.Id, wearer = wearer };
                Data.clothing.Add(owned);
                Data.credits -= product.Price;
            }
            if (equip)
            {
                foreach (var item in Data.clothing)
                    if (item.wearer == wearer) item.equipped = item == owned;
                if (!ally)
                {
                    Data.playerOutfit = FieldJacket;
                    Data.wornPlayerClothing = product.Id;
                }
            }
            Commit();
            return equip ? product.Name + " equipped." : product.Name + " delivered to wardrobe.";
        }

        internal void ClearStoreAllyOutfit(CompanionBedSleep ally)
        {
            if (!ally || Data.clothing == null) return;
            string wearer = FieldTerminal.AllyInventoryId(ally);
            foreach (var item in Data.clothing)
                if (item.wearer == wearer) item.equipped = false;
        }

        internal void RestoreStoreAllyOutfit(CompanionBedSleep ally)
        {
            if (!ally || Data.clothing == null) return;
            string wearer = FieldTerminal.AllyInventoryId(ally);
            var purchase = Data.clothing.Find(item => item.equipped && item.wearer == wearer);
            if (purchase == null) return;
            foreach (var product in ClothingCatalog)
                if (product.Id == purchase.sku && ally.CanWearStoreOutfit(product.AllyOutfit))
                    ally.ApplyPurchasedOutfit(product.AllyOutfit);
        }

        internal string SellRecovered(bool clothing)
        {
            int amount = clothing ? Data.recoveredClothing : Data.recoveredParts;
            if (amount <= 0) return "No recovered stock to sell.";
            int value = clothing ? ClothingResalePrice : PartsResalePrice;
            if (clothing) Data.recoveredClothing--;
            else Data.recoveredParts--;
            Data.credits += value;
            Commit();
            return $"Sold one {(clothing ? "recovered outfit" : "salvage item")} for {value} credits.";
        }

        void RecoverClassicEnemy(EnemyKillEvent defeat)
        {
            if (!defeat.Enemy || !defeat.Enemy.TryGetComponent<Health>(out var health)) return;
            var rig = defeat.Enemy.GetComponentInChildren<Animator>();
            RewardDefeat(health, rig && rig.isHuman);
        }

        internal void RewardDefeat(Health enemy, bool hasClothing, int assaultSlot = -1)
        {
            if (!enemy || !enemy.LastDamageSource || !TryGetComponent<FreeRoamSession>(out var session) || !session.Player)
                return;
            var source = enemy.LastDamageSource;
            if (source.TryGetComponent<WeaponController>(out var weapon) && weapon.Owner) source = weapon.Owner;
            if (source.GetComponentInParent<PlayerCharacterController>() != session.Player) return;

            if (assaultSlot >= 0) session.RewardAssault(assaultSlot);
            int bounty = Mathf.Clamp(Mathf.RoundToInt(enemy.MaxHealth * .18f), 8, 35);
            Data.credits += bounty;
            RecoveredEnemyGoods.Drop(enemy, session.Player, hasClothing);
            Commit();
            session.Notify($"+{bounty} credits. Search the recovered kit to collect loot.");
        }

        internal void CollectRecovered(bool clothing)
        {
            if (clothing) Data.recoveredClothing++;
            Data.recoveredParts++;
            Commit();
            GetComponent<FreeRoamSession>()?.Notify(clothing
                ? "Recovered an outfit and a salvage item." : "Recovered a salvage item.");
        }
    }
}
