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

        const int WeaponPrice = 10;
        const string Ration = FreeRoamEconomy.Ration, Water = "water", Jacket = "field-jacket";
        readonly List<(Transform Crate, string Key)> storage = new();
        float nextStorageScan;
        int inventoryPane;
        string inventoryMessage;
        Material lockerMaterial, lockerTrim;
        static string ItemTitle(string item, FreeRoamSession session)
        {
            foreach(var stock in WardrobeStock) if(stock.Id==item)return stock.Label;
            switch (item)
            {
                case Ration: return "Field ration";
                case Water: return "Water canister";
                case FreeRoamEconomy.Milk: return "Baby milk · use from Family or kitchen";
                case Jacket: return "Field jacket";
                case string food when FreeRoamEconomy.IsKitchenFood(food): return FreeRoamEconomy.FoodName(item);
                default:
                    var entry = Array.Find(session.WeaponCatalog, x => x.Id == item);
                    return entry.Prefab ? ShopWeaponName(entry.Prefab) : "Stored weapon";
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

                TryPlaceHomeLocker(home.transform, point, anchor.rotation, key);
            }
        }

        internal bool TryPlaceHomeLocker(Transform parent, Vector3 point, Quaternion rotation, string key)
        {
            if (!parent || string.IsNullOrEmpty(key)) return false;
            storage.RemoveAll(x => !x.Crate);
            if (storage.Exists(x => x.Key == key)) return true;
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Home inventory locker";
            crate.transform.SetParent(parent, true);
            crate.transform.SetPositionAndRotation(point + Vector3.up * .255f, rotation);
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
            return true;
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

        static readonly (string Id, string Label, int Price)[] WardrobeStock =
        {
            ("swim-bikini","Bikini",28), ("wear-skirt","Skirt",26), ("wear-shoes","Shoes",24),
            ("wear-glasses","Glasses",18), ("wear-sleep","Sleepwear",22), ("wear-base","Underwear",18),
            (Jacket,"Field jacket",38), (Ration,"Field ration",12), (Water,"Water canister",6)
        };

        internal static string AllyInventoryId(CompanionBedSleep ally)
        {
            var identity=ally.GetComponent<Social.SocialIdentity>();
            return identity&&!string.IsNullOrEmpty(identity.Id)?identity.Id:Social.SocialWorld.FemaleId(ally.SocialPersistentId);
        }

        internal static bool OwnsWaterKit(CompanionBedSleep ally)
        {
            var economy=FreeRoamEconomy.Instance;
            if(!economy||!ally||economy.Data.inventory==null)return false;
            return economy.Data.inventory.Exists(item=>item.Item=="swim-bikini"&&item.Holder=="ally:"+ally.name);
        }

        void SelectPreview(string id, WeaponController prefab=null)
        {
            detailItem=id;
            detailWeapon=prefab;
        }

        void DrawInventory()
        {
            var economy=FreeRoamEconomy.Instance;
            var session=economy?economy.GetComponent<FreeRoamSession>():null;
            var weapons=Player.GetComponent<PlayerWeaponsManager>();
            if(!economy||!session||!weapons)
            {
                GUI.Label(new Rect(30,105,920,55),"Inventory is unavailable in this mode.",body);
                return;
            }
            var items=economy.Data.inventory??=new List<InventoryItem>();
            var locker=NearbyLocker();
            var nearby=NearbyAlly();
            var companion=nearby?nearby:CompanionBedSleep.CommandOwner;
            bool market=CityDistrictAmenities.NearMarket(Player.transform.position);
            string allyKey=nearby?"ally:"+nearby.name:null;
            if(inventoryPane==1&&locker==null||inventoryPane==2&&!nearby||inventoryPane==3&&!market&&locker==null)
                inventoryPane=0;
            if(GUI.Button(new Rect(27,88,145,38),"Backpack",inventoryPane==0?selected:button))SetInventoryPane(0);
            if(InventoryButton(locker==null,new Rect(179,88,145,38),"Home locker",inventoryPane==1?selected:button))SetInventoryPane(1);
            if(InventoryButton(!nearby,new Rect(331,88,151,38),"Ally inventory",inventoryPane==2?selected:button))SetInventoryPane(2);
            if(InventoryButton(!market&&locker==null,new Rect(489,88,140,38),"Shop",inventoryPane==3?selected:button))SetInventoryPane(3);

            if(inventoryPane==3)
            {
                float shopHeight = 49 * (WardrobeStock.Length + (market ? 1 : 0));
                scroll=GUI.BeginScrollView(new Rect(27,144,602,390),scroll,new Rect(0,0,572,Mathf.Max(386,shopHeight)));
                float row=0;
                foreach(var stock in WardrobeStock)
                {
                    if(GUI.Button(new Rect(7,row+4,375,38),stock.Label,detailItem==stock.Id?selected:button))
                        SelectPreview(stock.Id);
                    if(GUI.Button(new Rect(391,row+4,164,38),$"Buy · {stock.Price}",button))
                    {
                        BuySupply(stock.Id,stock.Price,economy);
                        SelectPreview(stock.Id);
                    }
                    row+=49;
                }
                if(market&&GUI.Button(new Rect(7,row+4,548,38),"Buy a hot meal · 12",button))
                    inventoryMessage=economy.BuyMeal(Player.GetComponent<Health>())?"Meal served.":"Not enough credits.";
                GUI.EndScrollView();
            }
            else
            {
                string holder=inventoryPane==1?locker:inventoryPane==2?allyKey:null;
                var visible=items.Where(item=>item.Holder==holder||string.IsNullOrEmpty(item.Holder)&&holder==null).ToArray();
                bool packing=holder==null;
                var carried=new List<(int Slot,WeaponController Gun)>();
                if(packing)
                    for(int slot=0;slot<9;slot++)
                    {
                        var weapon=weapons.GetWeaponAtSlotIndex(slot);
                        if(weapon)carried.Add((slot,weapon));
                    }
                int giftable = packing ? visible.Count(item => FreeRoamEconomy.CanGiftFood(item.Item)) : 0;
                bool fitting = inventoryPane == 2 && nearby && nearby.HasUnderwearFitting;
                scroll=GUI.BeginScrollView(new Rect(27,144,602,390),scroll,
                    new Rect(0,0,572,Mathf.Max(386,49*(visible.Length+carried.Count+(packing||fitting?1:0)))));
                float y=0;
                if (packing)
                {
                    GUI.Label(new Rect(7,4,235,38), $"Food  {economy.BackpackFoodCount} / {FreeRoamEconomy.BackpackFoodLimit}", body);
                    if (InventoryButton(!nearby || giftable < FreeRoamEconomy.AllyFoodBatch,
                        new Rect(343,4,212,38), $"Give {FreeRoamEconomy.AllyFoodBatch} food to ally", button))
                    {
                        GiveInventoryFood(economy, nearby, FreeRoamEconomy.AllyFoodBatch);
                        GUI.EndScrollView();
                        return;
                    }
                    y+=49;
                }
                if (fitting)
                {
                    if (InventoryButton(false, new Rect(7,4,548,38),
                        nearby.IsWearingUnderwear ? "Put street clothes back on" : "Try on fitted underwear", button))
                        inventoryMessage = nearby.ToggleUnderwearFitting()
                            ? nearby.IsWearingUnderwear ? "Fitted underwear on." : "Street clothes restored."
                            : "Meet inside the home to try on underwear.";
                    y+=49;
                }
                foreach(var item in visible)
                {
                    string title=ItemTitle(item.Item,session);
                    if(GUI.Button(new Rect(7,y+4,235,38),title,detailItem==item.Item?selected:button))
                    {
                        var entry=Array.Find(session.WeaponCatalog,x=>x.Id==item.Item);
                        SelectPreview(item.Item,entry.Prefab);
                    }
                    if(!packing)
                    {
                        if(GUI.Button(new Rect(257,y+4,283,38),"Take to backpack",button))
                        {
                            if (economy.CanAddToBackpack(item.Item))
                            {
                                item.Holder=null;
                                Commit(economy,"Moved to backpack.");
                            }
                            else inventoryMessage = FreeRoamEconomy.FoodLimitMessage;
                        }
                    }
                    else
                    {
                        bool garment=Array.Exists(WardrobeStock,x=>x.Id==item.Item&&x.Id!=Ration&&x.Id!=Water);
                        bool usable=!garment||item.Item==Jacket;
                        string action=item.Item==Jacket?"Wear":item.Item==Water||item.Item==Ration||
                            FreeRoamEconomy.IsKitchenFood(item.Item)?"Use":"Equip";
                        if(InventoryButton(!usable,new Rect(250,y+4,88,38),garment&&item.Item!=Jacket?"Gift":action,button))
                            UseItem(item,economy,session,weapons);
                        if(InventoryButton(locker==null,new Rect(343,y+4,94,38),"Store",button))MoveItem(item,locker,economy);
                        if (InventoryButton(!nearby,new Rect(442,y+4,113,38),"Give",button))
                        {
                            if (FreeRoamEconomy.CanGiftFood(item.Item)) GiveInventoryFood(economy, nearby, 1, item);
                            else MoveItem(item,allyKey,economy);
                        }
                    }
                    y+=49;
                }
                foreach(var entry in carried)
                {
                    var weapon=entry.Gun;
                    if(GUI.Button(new Rect(7,y+4,235,38),weapon.WeaponName+"  "+weapon.SavedAmmo+" / "+weapon.SavedReserve,button))
                        SelectPreview(weapon.name,weapon);
                    if(GUI.Button(new Rect(250,y+4,88,38),"Select",button))
                    {
                        weapons.SwitchToWeaponIndex(entry.Slot);
                        SelectPreview(weapon.name,weapon);
                    }
                    if(InventoryButton(locker==null,new Rect(343,y+4,94,38),"Store",button))TransferWeapon(weapon,locker,economy,session,weapons);
                    if(InventoryButton(!nearby,new Rect(442,y+4,113,38),"Give",button))TransferWeapon(weapon,allyKey,economy,session,weapons);
                    y+=49;
                }
                if(y==0)GUI.Label(new Rect(7,13,450,42),"No items here.",body);
                GUI.EndScrollView();
            }

            DrawInventoryDetails(companion,nearby,economy,session);
            GUI.Label(new Rect(27,554,605,69),inventoryMessage??
                (nearby?"Select an item to preview it, or give it to "+nearby.CompanionName+".":"Select an item to see it in 3D."),body);
        }

        void DrawInventoryDetails(CompanionBedSleep ally,CompanionBedSleep nearby,FreeRoamEconomy economy,FreeRoamSession session)
        {
            var health=Player.GetComponent<Health>();
            GUI.Box(new Rect(643,88,314,530),GUIContent.none);
            GUI.Label(new Rect(663,105,271,47),$"MAXIMUS   {economy.Data.credits} CR",selected);
            GUI.Label(new Rect(664,150,269,53),$"Health {(health?health.CurrentHealth:0):0}\nNutrition {economy.Data.hunger:0}%",body);
            bool wearingSuit = economy.Data.playerSpacesuit;
            if (GUI.Button(new Rect(666, 384, 128, 36), wearingSuit ? "Remove suit" : "Astronaut suit", button))
            {
                economy.Data.playerSpacesuit = !wearingSuit;
                Commit(economy, wearingSuit ? "Regular outfit equipped." : "Astronaut suit equipped.");
            }
            if (economy.Data.ownPlayerJacket && InventoryButton(economy.Data.playerSpacesuit,
                new Rect(799, 384, 128, 36), economy.Data.playerOutfit == 1 ? "Standard kit" : "Field jacket", button))
                economy.BuyPlayerJacket();
            if (nearby && economy.Data.ownAllyClothes && GUI.Button(new Rect(666, 424, 261, 36),
                economy.Data.allyOutfit == 1 ? "Ally: wear uniform" : "Ally: wear casual clothes", button))
                economy.BuyAllyClothes(nearby);
            if(ally)
            {
                var allyHealth=ally.GetComponent<Health>();
                string id=AllyInventoryId(ally);
                var world=Social.SocialWorld.Instance;
                var relation=world?.Ledger?.State.relationships.Find(x=>x.subject==id&&x.actor=="player");
                var wallet=economy.Data.allyCredits?.Find(x=>x.id==id);
                string opinion=relation==null?"Companion":$"Trust {relation.trust:0}  ·  Familiarity {relation.familiarity:0}";
                GUI.Label(new Rect(664,207,278,33),ally.CompanionName,selected);
                GUI.Label(new Rect(664,245,278,68),$"{opinion}\nHealth {(allyHealth?allyHealth.CurrentHealth:0):0}  ·  {(wallet?.credits??0)} CR",body);
                if(InventoryButton(!nearby||nearby!=ally,new Rect(666,305,261,36),"Give 25 credits",button))
                {
                    if(economy.Data.credits<25)inventoryMessage="Not enough credits.";
                    else
                    {
                        economy.Data.allyCredits??=new();
                        if(wallet==null){wallet=new FreeRoamEconomy.AllyWallet{id=id};economy.Data.allyCredits.Add(wallet);}
                        economy.Data.credits-=25;
                        wallet.credits+=25;
                        Commit(economy,"Gave 25 credits to "+ally.CompanionName+".");
                    }
                }
                var waterPrefs=economy.Data.keepWaterClothes??=new();
                bool keepClothes=waterPrefs.Contains(id);
                if(InventoryButton(!nearby||nearby!=ally,new Rect(666,345,261,36),
                    keepClothes?"Water activities · Keep clothes":"Water activities · Auto outfit",button))
                {
                    if(keepClothes)waterPrefs.Remove(id);else waterPrefs.Add(id);
                    Commit(economy,"Water outfit preference saved.");
                }
            }
            if (!string.IsNullOrEmpty(detailItem))
            {
                float captionY = nearby && economy.Data.ownAllyClothes ? 468f : 428f;
                string caption=detailWeapon?ShopWeaponName(detailWeapon):ItemTitle(detailItem,session);
                GUI.Label(new Rect(666,captionY,278,35),caption,selected);
                if(detailTarget)GUI.DrawTexture(new Rect(666,captionY+39f,260,599f-captionY-39f),detailTarget,ScaleMode.ScaleToFit);
            }
            else
                GUI.Label(new Rect(666,468,260,58),"Choose an item to inspect.",body);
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
            detailItem = null;
            detailWeapon = null;
            inventoryMessage = null;
            scroll = Vector2.zero;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        static string ShopWeaponName(WeaponController weapon) => weapon.gameObject.name == "Weapon_Blaster_2_Custom_"
            ? "Arcade Scatter Blaster" : FAHArmoryPresentation.DisplayName(weapon.WeaponName);

        FreeRoamSession.WeaponEntry[] weaponShopStock = Array.Empty<FreeRoamSession.WeaponEntry>();
        int weaponShopSelection;
        const float WeaponShopRowHeight = 49f, WeaponShopListHeight = 450f;

        void OpenWeaponShop()
        {
            var economy = FreeRoamEconomy.Instance;
            var session = economy ? economy.GetComponent<FreeRoamSession>() : null;
            var catalog = CityWeaponCatalog.Current;
            weaponShopStock = session && catalog ? catalog.Weapons.Where(entry => entry.Prefab &&
                !string.IsNullOrEmpty(entry.Id)).OrderBy(entry => ShopWeaponName(entry.Prefab)).ToArray() :
                Array.Empty<FreeRoamSession.WeaponEntry>();
            inventoryMessage = null;
            SetPage(Page.WeaponShop);
            if (weaponShopStock.Length > 0) SelectShopWeapon(0, false);
        }

        void SelectShopWeapon(int index, bool followSelection)
        {
            weaponShopSelection = index;
            var entry = weaponShopStock[index];
            SelectPreview(entry.Id, entry.Prefab);
            inventoryMessage = null;
            if (!followSelection) return;

            float top = index * WeaponShopRowHeight;
            scroll.y = Mathf.Clamp(scroll.y, Mathf.Max(0f, top + WeaponShopRowHeight - WeaponShopListHeight), top);
        }

        void DrawWeaponShop()
        {
            var economy = FreeRoamEconomy.Instance;
            var weapons = Player.GetComponent<PlayerWeaponsManager>();
            if (!economy || !weapons || weaponShopStock.Length == 0)
            {
                GUI.Label(new Rect(35, 100, 920, 55), "Weapon Shop is unavailable in this mode.", body);
                return;
            }

            scroll = GUI.BeginScrollView(new Rect(34, 96, 555, WeaponShopListHeight), scroll,
                new Rect(0, 0, 529, Mathf.Max(WeaponShopListHeight, weaponShopStock.Length * WeaponShopRowHeight)));
            for (int i = 0; i < weaponShopStock.Length; i++)
            {
                if (GUI.Button(new Rect(4, i * WeaponShopRowHeight + 3, 520, 43),
                    ShopWeaponName(weaponShopStock[i].Prefab), i == weaponShopSelection ? selected : button))
                    SelectShopWeapon(i, false);
            }
            GUI.EndScrollView();

            var item = weaponShopStock[weaponShopSelection];
            var items = economy.Data.inventory ??= new List<InventoryItem>();
            bool owned = OwnsWeapon(item, weapons, items);
            GUI.Box(new Rect(617, 96, 345, 450), GUIContent.none);
            GUI.Label(new Rect(633, 111, 314, 38), $"{economy.Data.credits:N0} credits", selected);
            GUI.Label(new Rect(633, 158, 314, 44), ShopWeaponName(item.Prefab), body);
            if (detailTarget && builtWeapon == item.Prefab)
                GUI.DrawTexture(new Rect(633, 207, 314, 217), detailTarget, ScaleMode.ScaleToFit);
            if (InventoryButton(owned || economy.Data.credits < WeaponPrice, new Rect(633, 446, 314, 42),
                owned ? "Owned" : $"Buy · {WeaponPrice} credits", button))
                PurchaseSelectedWeapon();
            if (GUI.Button(new Rect(633, 494, 314, 38), "Open Backpack", button))
            {
                SetInventoryPane(0);
                SetPage(Page.Inventory);
            }
            GUI.Label(new Rect(34, 562, 920, 52), inventoryMessage ??
                "Select a weapon to preview it. Enter / A buys the selected weapon.", body);
        }

        void PurchaseSelectedWeapon()
        {
            var economy = FreeRoamEconomy.Instance;
            var weapons = Player.GetComponent<PlayerWeaponsManager>();
            if (!economy || !weapons || weaponShopStock.Length == 0) return;

            BuyWeapon(weaponShopStock[weaponShopSelection], economy, weapons,
                economy.Data.inventory ??= new List<InventoryItem>());
        }

        static bool OwnsWeapon(FreeRoamSession.WeaponEntry entry, PlayerWeaponsManager weapons, List<InventoryItem> items) =>
            weapons.HasWeapon(entry.Prefab) || items.Exists(item => item.Item == entry.Id);

        void BuyWeapon(FreeRoamSession.WeaponEntry entry, FreeRoamEconomy economy,
            PlayerWeaponsManager weapons, List<InventoryItem> items)
        {
            if (OwnsWeapon(entry, weapons, items))
            {
                inventoryMessage = "You already own this weapon.";
                return;
            }
            if (economy.Data.credits < WeaponPrice)
            {
                inventoryMessage = "Not enough credits.";
                return;
            }

            economy.Data.credits -= WeaponPrice;
            items.Add(new InventoryItem
            {
                Item = entry.Id,
                Ammo = entry.Prefab.MaxAmmo,
                Reserve = entry.Prefab.HasPhysicalBullets ? entry.Prefab.ClipSize : 0
            });
            Commit(economy, $"{ShopWeaponName(entry.Prefab)} added to backpack.");
        }

        void GiveInventoryFood(FreeRoamEconomy economy, CompanionBedSleep ally, int quantity, InventoryItem item = null)
        {
            inventoryMessage = economy.GiveAllyFood(ally, quantity, item)
                ? $"Gave {quantity} food to {ally.CompanionName}."
                : "Food could not be given to the ally.";
        }

        void BuySupply(string item, int price, FreeRoamEconomy economy)
        {
            var data = economy.Data;
            if (!economy.CanAddToBackpack(item)) { inventoryMessage = FreeRoamEconomy.FoodLimitMessage; return; }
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
                SelectPreview(instance.name, instance);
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
