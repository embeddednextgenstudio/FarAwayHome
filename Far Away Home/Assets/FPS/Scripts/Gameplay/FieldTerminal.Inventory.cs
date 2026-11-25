using System;
using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        [Serializable]
        public sealed class InventoryItem
        {
            public string Item, Holder;
            public float Ammo;
            public int Reserve;
        }

        const string Ration = "ration", Water = "water", Jacket = "field-jacket";
        readonly List<(Transform Crate, string Key)> storage = new();
        float nextStorageScan;
        int inventoryPane;
        string inventoryMessage;
        Material lockerMaterial, lockerTrim;
        static string ItemTitle(string item, FreeRoamSession session)
        {
            switch (item)
            {
                case Ration: return "Field ration";
                case Water: return "Water canister";
                case FreeRoamEconomy.Milk: return "Baby milk · use from Family or kitchen";
                case Jacket: return "Field jacket";
                case string food when FreeRoamEconomy.IsKitchenFood(food): return FreeRoamEconomy.FoodName(item);
                default:
                    var entry = Array.Find(session.WeaponCatalog, x => x.Id == item);
                    return entry.Prefab ? entry.Prefab.name : "Stored weapon";
            }
        }

        void ScanHomeStorage()
        {
            if (Time.unscaledTime < nextStorageScan) return;
            nextStorageScan = Time.unscaledTime + 5f;
            foreach (var home in FindObjectsByType<HomeCompanionComputer>(FindObjectsInactive.Include))
            {
                if (!home || !home.ArrivalPoint || home.gameObject.scene != gameObject.scene) continue;
                var anchor = home.ArrivalPoint;
                string key = $"home:{home.name}:{anchor.position.x:0}:{anchor.position.z:0}";
                if (storage.Exists(x => x.Key == key)) continue;
                var point = anchor.position + anchor.right * 1.45f;
                if (!Physics.Raycast(point + Vector3.up * 1.7f, Vector3.down, out var ground, 3.5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(ground.point.y - anchor.position.y) > 1.1f || ground.normal.y < .65f) continue;
                point = ground.point;
                if (Physics.CheckBox(point + Vector3.up * .28f, new Vector3(.46f, .23f, .30f), anchor.rotation,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "Home inventory locker";
                crate.transform.SetParent(home.transform, true);
                crate.transform.SetPositionAndRotation(point + Vector3.up * .255f, anchor.rotation);
                crate.transform.localScale = new Vector3(.94f, .51f, .61f);
                PaintLocker(crate, false);
                var lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lid.name = "Locker lid and latch strip";
                lid.transform.SetParent(crate.transform, false);
                lid.transform.localPosition = new Vector3(0, .49f, 0);
                lid.transform.localScale = new Vector3(1.04f, .13f, 1.04f);
                lid.GetComponent<Collider>().enabled = false;
                PaintLocker(lid, true);
                storage.Add((crate.transform, key));
            }
        }

        void PaintLocker(GameObject item, bool trim)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            if (!lockerMaterial)
            {
                lockerMaterial = new Material(shader) { color = new Color(.08f, .16f, .19f) };
                lockerMaterial.SetFloat("_Metallic", .66f);
                lockerTrim = new Material(shader) { color = new Color(.16f, .56f, .61f) };
                lockerTrim.SetFloat("_Metallic", .53f);
            }
            item.GetComponent<Renderer>().sharedMaterial = trim ? lockerTrim : lockerMaterial;
        }

        string NearbyLocker()
        {
            if (!Player) return null;
            foreach (var locker in storage)
                if (locker.Crate && locker.Crate.gameObject.activeInHierarchy &&
                    (locker.Crate.position - Player.transform.position).sqrMagnitude < 11f) return locker.Key;
            return null;
        }

        CompanionBedSleep NearbyAlly()
        {
            CompanionBedSleep ally = null;
            float closest = 18f;
            foreach (var candidate in FindObjectsByType<CompanionBedSleep>())
            {
                if (!candidate.HasCommandFocus || candidate.IsSeparated || candidate.VehicleSeated) continue;
                float distance = (candidate.transform.position - Player.transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                ally = candidate;
            }
            return ally;
        }

        void DrawInventory()
        {
            var economy = FreeRoamEconomy.Instance;
            var session = economy ? economy.GetComponent<FreeRoamSession>() : null;
            var weapons = Player.GetComponent<PlayerWeaponsManager>();
            if (!economy || !session || !weapons)
            {
                GUI.Label(new Rect(30, 105, 920, 55), "Inventory is unavailable in this mode.", body);
                return;
            }
            var items = economy.Data.inventory ??= new List<InventoryItem>();
            var locker = NearbyLocker();
            var ally = NearbyAlly();
            string allyKey = ally ? "ally:" + ally.name : null;
            if (inventoryPane == 1 && locker == null || inventoryPane == 2 && !ally) inventoryPane = 0;
            if (GUI.Button(new Rect(28, 88, 250, 40), "Backpack", inventoryPane == 0 ? selected : button)) SetInventoryPane(0);
            if (InventoryButton(locker == null, new Rect(287, 88, 250, 40), "Home locker", inventoryPane == 1 ? selected : button)) SetInventoryPane(1);
            if (InventoryButton(!ally, new Rect(546, 88, 404, 40), ally ? "Exchange · " + ally.CompanionName : "Exchange · no ally nearby",
                    inventoryPane == 2 ? selected : button)) SetInventoryPane(2);

            string holder = inventoryPane == 1 ? locker : inventoryPane == 2 ? allyKey : null;
            var visible = items.Where(item => item.Holder == holder || string.IsNullOrEmpty(item.Holder) && holder == null).ToArray();
            var carriedWeapons = new List<(int Slot, WeaponController Weapon)>();
            for (int i = 0; i < 9; i++)
            {
                var gun = weapons.GetWeaponAtSlotIndex(i);
                if (gun) carriedWeapons.Add((i, gun));
            }
            var packing = holder == null;
            float y = 0;
            scroll = GUI.BeginScrollView(new Rect(28, 147, 923, 390), scroll,
                new Rect(0, 0, 898, Mathf.Max(386, 49 * (visible.Length + (packing ? carriedWeapons.Count : 0)))));
            foreach (var item in visible)
            {
                GUI.Label(new Rect(8, y+4, 420, 39), ItemTitle(item.Item, session), body);
                if (!packing)
                {
                    if (GUI.Button(new Rect(450, y+3, 235, 38), "Take to backpack", button))
                    {
                        item.Holder = null;
                        Commit(economy, "Moved to backpack.");
                    }
                }
                else
                {
                    if (GUI.Button(new Rect(347, y+3, 148, 38), item.Item == Jacket ? "Wear" :
                            item.Item == Water || item.Item == Ration || FreeRoamEconomy.IsKitchenFood(item.Item) ? "Use" : "Equip", button))
                        UseItem(item, economy, session, weapons);
                    if (InventoryButton(locker == null, new Rect(506, y+3, 172, 38), "Store at home", button))
                            MoveItem(item, locker, economy);
                    if (InventoryButton(!ally, new Rect(687, y+3, 199, 38), "Give to ally", button))
                            MoveItem(item, allyKey, economy);
                }
                y += 49;
            }

            if (packing)
                foreach (var carried in carriedWeapons)
                {
                    var gun = carried.Weapon;
                    GUI.Label(new Rect(8, y+4, 420, 39), gun.name.Replace("(Clone)", "") + "  ·  " +
                        gun.SavedAmmo + " / " + gun.SavedReserve, body);
                    if (GUI.Button(new Rect(347, y+3, 148, 38), "Select", button))
                    {
                        weapons.SwitchToWeaponIndex(carried.Slot);
                        InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                    }
                    if (InventoryButton(locker == null, new Rect(506, y+3, 172, 38), "Store at home", button))
                            TransferWeapon(gun, locker, economy, session, weapons);
                    if (InventoryButton(!ally, new Rect(687, y+3, 199, 38), "Give to ally", button))
                            TransferWeapon(gun, allyKey, economy, session, weapons);
                    y += 49;
                }
            if (y == 0) GUI.Label(new Rect(8, 13, 400, 42), "No items here.", body);
            GUI.EndScrollView();

            if (locker != null)
            {
                GUI.Label(new Rect(29, 548, 145, 40), $"Credits {economy.Data.credits}", body);
                if (GUI.Button(new Rect(173, 548, 230, 40), "Buy ration · 12", button)) BuySupply(Ration, 12, economy);
                if (GUI.Button(new Rect(413, 548, 230, 40), "Buy water · 6", button)) BuySupply(Water, 6, economy);
                if (GUI.Button(new Rect(653, 548, 297, 40), "Buy field jacket · 38", button)) BuySupply(Jacket, 38, economy);
            }
            GUI.Label(new Rect(29, 598, 900, 40), inventoryMessage ??
                "Use I to open your backpack. Stand near a locker or an ally to transfer items.", body);
        }

        static bool InventoryButton(bool disabled, Rect rect, string label, GUIStyle style)
        {
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !disabled;
            bool clicked = GUI.Button(rect, label, style);
            GUI.enabled = wasEnabled;
            return clicked;
        }

        void SetInventoryPane(int tab)
        {
            inventoryPane = tab;
            inventoryMessage = null;
            scroll = Vector2.zero;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void BuySupply(string item, int price, FreeRoamEconomy economy)
        {
            var data = economy.Data;
            if (data.credits < price) { inventoryMessage = "Not enough credits."; return; }
            if (item == Jacket && data.inventory.Exists(x => x.Item == Jacket && string.IsNullOrEmpty(x.Holder)))
            { inventoryMessage = "You already have a jacket in your backpack."; return; }
            data.credits -= price;
            if (item == Ration) economy.MarkFoodPurchase();
            data.inventory.Add(new InventoryItem { Item = item });
            Commit(economy, "Added to backpack.");
        }

        void MoveItem(InventoryItem item, string holder, FreeRoamEconomy economy)
        {
            if (holder == null) return;
            if (item.Item == Jacket && !economy.Data.ownPlayerJacket) economy.Data.playerOutfit = 0;
            item.Holder = holder;
            Commit(economy, "Item transferred.");
        }

        void TransferWeapon(WeaponController gun, string holder, FreeRoamEconomy economy, FreeRoamSession session, PlayerWeaponsManager weapons)
        {
            if (holder == null) return;
            var entry = Array.Find(session.WeaponCatalog, x => x.Prefab && x.Prefab.gameObject == gun.SourcePrefab);
            if (string.IsNullOrEmpty(entry.Id)) { inventoryMessage = "This weapon is not in the equipment catalog."; return; }
            var item = new InventoryItem { Item = entry.Id, Holder = holder, Ammo = gun.SavedAmmo, Reserve = gun.SavedReserve };
            if (!weapons.RemoveWeapon(gun)) return;
            economy.Data.inventory.Add(item);
            Commit(economy, "Weapon and ammunition transferred.");
        }

        void UseItem(InventoryItem item, FreeRoamEconomy economy, FreeRoamSession session, PlayerWeaponsManager weapons)
        {
            var health = Player.GetComponent<Health>();
            if (item.Item == Jacket)
            {
                economy.Data.playerOutfit = 1;
                Commit(economy, "Field jacket equipped.");
                return;
            }
            if (item.Item == Ration || item.Item == Water || FreeRoamEconomy.IsKitchenFood(item.Item))
            {
                float nourishment = item.Item == Water ? 18f : item.Item == Ration ? 48f : FreeRoamEconomy.Nourishment(item.Item);
                if (item.Item == Water) economy.Data.hunger = Mathf.Min(100f, economy.Data.hunger + nourishment);
                else economy.EatFood(nourishment);
                if (health) health.Heal(health.MaxHealth * (nourishment >= 48f ? .32f : .10f));
            }
            else
            {
                var entry = Array.Find(session.WeaponCatalog, x => x.Id == item.Item);
                if (!entry.Prefab || !weapons.AddWeapon(entry.Prefab))
                { inventoryMessage = "Free a weapon slot or store the duplicate first."; return; }
                var instance = weapons.HasWeapon(entry.Prefab);
                instance.RestoreAmmo(item.Ammo, item.Reserve);
                for (int i = 0; i < 9; i++) if (weapons.GetWeaponAtSlotIndex(i) == instance) weapons.SwitchToWeaponIndex(i);
            }
            economy.Data.inventory.Remove(item);
            Commit(economy, "Inventory updated.");
        }

        void Commit(FreeRoamEconomy economy, string feedback)
        {
            inventoryMessage = feedback;
            economy.Commit();
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }
    }
}
