using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        static readonly string[] HubItems={"Weapon Shop", "Wardrobe", "Map & missions", "Messages", "Trails",
            "Gadgets", "Companion", "Planets", "Controls", "Options", "Photo Mode", "Companion designer", "Save & Load", "Call Fighter Jet", "Project Genesis", "Time of day", "Equipment", "Progress", "Music", "Browser", "Posters", "Expedition"};
        internal bool PrisonPreviewMenu { get; set; }
        static readonly int[] PrisonHubItems = { 2, 8, 9, 10, 16, 17, 18, 20 };
        bool UsesPrisonMusic => PrisonPreviewMenu ||
            (OrbitalPrisonWalkthrough.CampaignTransportActive && !OrbitalPrisonWalkthrough.CampaignPrison.OnRescueCarrier);
        static readonly int[] MoonHubItems = { 8, 9, 10, 12, 16, 17, 18, 21 };
        int HubItemCount => PrisonPreviewMenu ? PrisonHubItems.Length : MoonMission.AwayFromMars ? MoonHubItems.Length : HubItems.Length;
        int HubItemIndex(int index) => PrisonPreviewMenu ? PrisonHubItems[index] : MoonMission.AwayFromMars ? MoonHubItems[index] : index;
        string HubLabel(int index) => HubItems[HubItemIndex(index)] == "Music"
            ? ((UsesPrisonMusic ? OrbitalPrisonWalkthrough.PrisonMusicEnabled : GameMusic.Enabled) ? "Music · On" : "Music · Off") : HubItems[HubItemIndex(index)];
        static readonly string[] TimeNames = { "Dawn", "Day", "Dusk", "Night" };
        static readonly float[] TimeHours = { 6f, 12f, 18f, 0f };
        public static event System.Action OpenOptionsRequested;
        static readonly string[] ControlNames={"Use / interact","Destination confirmation","Equipped gadget",
            "Companion command","Player menu"};
        PlayerInputHandler unifiedInput;
        readonly List<PlayerInputHandler.ContextInteraction> hubChoices=new();
        int hubSelection;
        bool returnToHubAfterDesigner;
        bool bindController;
        string bindingNotice;
        GUIStyle hubButton, hubSelected;

        internal GameplayControlContext? ControlContext => page switch
        {
            Page.Closed => null,
            Page.Inventory or Page.WeaponShop => GameplayControlContext.Inventory,
            Page.Phone or Page.Trails => GameplayControlContext.Social,
            Page.ContextChoices => GameplayControlContext.RadialMenu,
            _ => GameplayControlContext.PauseMenu
        };

        internal void ShowContextChoices(PlayerInputHandler owner,List<PlayerInputHandler.ContextInteraction> possibilities)
        {
            if(page!=Page.Closed || possibilities.Count<2) return;
            unifiedInput=owner;
            hubChoices.Clear();
            hubChoices.AddRange(possibilities);
            hubSelection=0;
            SetPage(Page.ContextChoices);
        }

        bool HandlePlayerHub()
        {
            if(!unifiedInput) unifiedInput=Player.GetComponent<PlayerInputHandler>();
            var pad=Gamepad.current;
            var key=Keyboard.current;
            if(unifiedInput && unifiedInput.Pressed(UnifiedControl.Hub))
            {
                hubSelection=0;
                SetPage(page==Page.Hub?Page.Closed:Page.Hub);
                return true;
            }
            if (page == Page.Expedition) return HandleExpedition(key,pad);
            if(page is not (Page.Hub or Page.ContextChoices or Page.ControlSettings or Page.SaveLoad or Page.WeaponShop or Page.TimeOfDay or Page.Wardrobe or Page.Progress or Page.Posters)) return false;
            if(key?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            {
                hubSelection=0;
                SetPage(page is Page.ControlSettings or Page.SaveLoad or Page.WeaponShop or Page.TimeOfDay or Page.Wardrobe or Page.Progress or Page.Posters ? Page.Hub : Page.Closed);
                return true;
            }
            if(page==Page.ControlSettings && (pad?.leftShoulder.wasPressedThisFrame==true ||
                pad?.rightShoulder.wasPressedThisFrame==true)) bindController=!bindController;
            if(page==Page.ControlSettings && unifiedInput)
            {
                if(pad?.dpad.left.wasPressedThisFrame==true) unifiedInput.HoldDuration-=.05f;
                if(pad?.dpad.right.wasPressedThisFrame==true) unifiedInput.HoldDuration+=.05f;
            }
            if (page == Page.Wardrobe)
            {
                UpdateWardrobeSelection(key, pad);
                return true;
            }
            if (page == Page.Posters)
            {
                UpdatePosterSelection(key, pad);
                return true;
            }
            if (page == Page.WeaponShop)
            {
                int step = (key?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0) -
                    (key?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0);
                if (step != 0 && weaponShopStock.Length != 0)
                    SelectShopWeapon(Mathf.Clamp(weaponShopSelection + step, 0, weaponShopStock.Length - 1), true);
                if (key?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                    PurchaseSelectedWeapon();
                return true;
            }
            if (page == Page.SaveLoad)
            {
                int delta = (key?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0) -
                    (key?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0);
                saveSelection = (saveSelection + delta + 7) % 7;
                if (key?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) saveLoading = false;
                if (key?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true) saveLoading = true;
                if (key?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                    SaveAction(saveSelection, saveLoading || saveSelection == 6);
                return true;
            }
            int count=page==Page.Hub ? HubItemCount : page==Page.ContextChoices ? hubChoices.Count :
                page==Page.TimeOfDay ? TimeNames.Length : page==Page.Progress ? ProgressCount : ControlNames.Length;
            if(count==0) return true;
            int vertical = (key?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0) -
                (key?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0);
            hubSelection = Mathf.Clamp(hubSelection, 0, count - 1);
            if (page == Page.Hub)
            {
                int horizontal = (key?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true ? 1 : 0) -
                    (key?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true ? 1 : 0);
                int row = Mathf.Clamp(hubSelection / 2 + vertical, 0, (count - 1) / 2);
                int column = Mathf.Clamp(hubSelection % 2 + horizontal, 0, 1);
                hubSelection = Mathf.Min(count - 1, row * 2 + column);
            }
            else hubSelection = (hubSelection + vertical + count) % count;
            if(key?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
                ActivateHubItem(hubSelection);
            return true;
        }

        void ActivateHubItem(int index)
        {
            if(page==Page.ContextChoices)
            {
                var choice=hubChoices[index];
                SetPage(Page.Closed);
                hubChoices.Clear();
                if(unifiedInput) unifiedInput.SelectContextInteraction(choice);
                return;
            }
            if (page == Page.Progress) { ActivateProgress(index); return; }
            if (page == Page.TimeOfDay)
            {
                var earth = EarthDistrict.ForPlayer(Player);
                var weather = LocalMarsClock();
                if (earth || weather)
                {
                    hubSelection = index;
                    if (earth) earth.Hour = TimeHours[index];
                    else weather.SetTimeOfDay(TimeHours[index]);
                    InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                }
                return;
            }
            if(page==Page.ControlSettings)
            {
                if(unifiedInput && unifiedInput.BeginBindingOverride((UnifiedControl)index,bindController,
                    changed=>bindingNotice=changed?"Binding saved.":"Binding kept. Choose a free button to change it."))
                    bindingNotice="Press the new button · Escape / B to cancel";
                return;
            }
            if (page == Page.Hub) index = HubItemIndex(index);
            if (index == 0)
            {
                OpenWeaponShop();
                return;
            }
            switch(index - 1)
            {
                case 20: OpenExpedition(); break;
                case 19: OpenPosters(); break;
                case 18: OpenCommerceBrowser(); break;
                case 0: wardrobeSelection = 0; wardrobeNotice = null; SetPage(Page.Wardrobe); break;
                case 16: hubSelection = 0; SetPage(Page.Progress); break;
                case 17:
                    if (UsesPrisonMusic) OrbitalPrisonWalkthrough.PrisonMusicEnabled = !OrbitalPrisonWalkthrough.PrisonMusicEnabled;
                    else GameMusic.Enabled = !GameMusic.Enabled;
                    InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                    break;
                case 15: inventoryPane = 0; inventoryMessage = null; SetPage(Page.Inventory); break;
                case 1: SetPage(Page.Map); break;
                case 2: SetPage(Page.Phone); break;
                case 3: SetPage(Page.Trails); break;
                case 4:
                    SetPage(Page.Closed);
                    FindAnyObjectByType<SquadEquipment>()?.OpenUnifiedWheel(false);
                    break;
                case 5:
                    OpenCompanionMenu();
                    break;
                case 6: OpenDirectPlanetNavigation(); break;
                case 7: hubSelection=0; bindController=unifiedInput && unifiedInput.UsesGamepad; SetPage(Page.ControlSettings); break;
                case 8: SetPage(Page.Closed); OpenOptionsRequested?.Invoke(); break;
                case 9: SetPage(Page.Closed); PhotoMode.OpenFromMenu(Player); break;
                case 14: hubSelection = 0; SetPage(Page.TimeOfDay); break;
                case 13: SetPage(Page.Closed); GenesisLabMission.Launch(Player); break;
                case 12:
                    SetPage(Page.Closed);
                    if (OrbitalPrisonWalkthrough.CampaignTransportActive)
                        FindAnyObjectByType<FreeRoamSession>()?.Notify("Launch from open ground. Use the carrier helm to return to Mars.");
                    else MarsInvasion.CallFreeRoamFighter();
                    break;
                case 11: saveSelection = 0; saveLoading = false; saveNotice = null; pendingLoad = -1; SetPage(Page.SaveLoad); break;
                case 10:
                    var designer = CompanionComputer ? CompanionComputer : FindAnyObjectByType<HomeCompanionComputer>();
                    if (!designer || MarsInvasion.PreventsRest(Player.transform.position))
                    {
                        FindAnyObjectByType<FreeRoamSession>()?.Notify("Companion design is unavailable right now.");
                        break;
                    }
                    SetPage(Page.Closed);
                    returnToHubAfterDesigner = designer.OpenFromPlayerMenu(Player);
                    if (!returnToHubAfterDesigner) SetPage(Page.Hub);
                    break;
            }
        }

        int wardrobeSelection;
        string wardrobeNotice;
        static readonly string[] WardrobeChoices = { "Standard kit", "Field jacket", "EVA spacesuit", "Uniform", "Casual outfit" };
        const int AllyStoreWardrobeStart = 100;
        readonly List<int> playerWardrobe = new();
        readonly List<int> allyWardrobe = new();

        CompanionBedSleep WardrobeAlly()
        {
            var ally = CompanionBedSleep.CommandOwner;
            if (ally && !ally.IsSeparated) return ally;
            ally = NearbyAlly();
            if (ally && !ally.IsSeparated) return ally;
            ally = CompanionComputer ? CompanionComputer.DefaultCompanion : null;
            if (ally && ally.isActiveAndEnabled && !ally.IsSeparated) return ally;
            foreach (var companion in CompanionBedSleep.ActiveResidents)
                if (companion && companion.isActiveAndEnabled && !companion.IsSeparated && MaximeVoice.IsMaxime(companion))
                    return companion;
            return null;
        }

        void FillWardrobes(FreeRoamEconomy economy, CompanionBedSleep ally)
        {
            playerWardrobe.Clear();
            allyWardrobe.Clear();
            playerWardrobe.Add(0);
            playerWardrobe.Add(1);
            playerWardrobe.Add(2);
            allyWardrobe.Add(3);
            allyWardrobe.Add(4);
            if (!economy) return;
            for (int i = 0; i < FreeRoamEconomy.ClothingCatalog.Length; i++)
            {
                var product = FreeRoamEconomy.ClothingCatalog[i];
                if (!product.Womenswear && economy.OwnsClothing(product, null))
                    playerWardrobe.Add(WardrobeChoices.Length + i);
                if (ally && economy.OwnsClothing(product, ally))
                {
                    if (product.Id == "cw-casual") allyWardrobe.Remove(4);
                    allyWardrobe.Add(AllyStoreWardrobeStart + i);
                }
            }
        }

        void UpdateWardrobeSelection(Keyboard key, Gamepad pad)
        {
            FillWardrobes(FreeRoamEconomy.Instance, WardrobeAlly());
            var column = allyWardrobe.Contains(wardrobeSelection) ? allyWardrobe : playerWardrobe;
            int row = Mathf.Max(0, column.IndexOf(wardrobeSelection));
            if (key?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
                column = playerWardrobe;
            if (key?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                column = allyWardrobe;
            if (key?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
                row--;
            if (key?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                row++;
            wardrobeSelection = column[Mathf.Clamp(row, 0, column.Count - 1)];
            if (key?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                EquipWardrobeChoice(wardrobeSelection);
        }

        void EquipWardrobeChoice(int choice)
        {
            wardrobeSelection = choice;
            var economy = FreeRoamEconomy.Instance;
            if (!economy || !Player || MarsInvasion.PreventsRest(Player.transform.position))
            {
                wardrobeNotice = "Outfit changes are unavailable here.";
                return;
            }

            var ally = WardrobeAlly();
            if (choice >= WardrobeChoices.Length)
            {
                bool forAlly = choice >= AllyStoreWardrobeStart;
                var product = FreeRoamEconomy.ClothingCatalog[choice - (forAlly ? AllyStoreWardrobeStart : WardrobeChoices.Length)];
                var recipient = forAlly ? ally : null;
                if ((!forAlly || recipient) && economy.OwnsClothing(product, recipient))
                    wardrobeNotice = economy.OrderClothing(product, recipient, equip: true);
                return;
            }
            if (choice == 1 && !economy.Data.ownPlayerJacket || choice == 4 && !economy.Data.ownAllyClothes)
            {
                wardrobeNotice = "Available at wardrobe shops.";
                return;
            }

            if (choice < 3)
            {
                economy.Data.playerOutfit = choice;
                economy.Data.wornPlayerClothing = null;
            }
            else
            {
                if (!ally || !ally.ApplyPurchasedOutfit(choice - 3))
                {
                    wardrobeNotice = "The ally cannot equip this outfit right now.";
                    return;
                }
                economy.Data.allyOutfit = choice - 3;
                economy.ClearStoreAllyOutfit(ally);
            }

            FindAnyObjectByType<FreeRoamSession>()?.SaveNow();
            wardrobeNotice = WardrobeChoices[choice] + " equipped.";
        }

        void DrawWardrobe()
        {
            var economy = FreeRoamEconomy.Instance;
            var ally = WardrobeAlly();
            GUI.Label(new Rect(34, 111, 440, 46), FAHQuality.Current.player, title);
            GUI.Label(new Rect(502, 111, 440, 46), ally ? FAHQuality.Display(ally.WardrobeName) : "Ally unavailable", title);
            FillWardrobes(economy, ally);
            DrawWardrobeColumn(playerWardrobe, economy, ally, 34f);
            DrawWardrobeColumn(allyWardrobe, economy, ally, 502f);
            string notice = Player && Player.RequiresSpacesuit ? "EVA suit required for this scene. Outfit selection applies afterward." : wardrobeNotice;
            GUI.Label(new Rect(34, 517, 920, 48), notice ??
                "Arrows / D-pad · Select     Enter / A · Equip     Esc / B · Back", body);
            if (GUI.Button(new Rect(34, 571, 280, 44), "Cut & Weave purchases", button))
                OpenCommerceBrowser(openStore: true);
        }

        void DrawWardrobeColumn(List<int> choices, FreeRoamEconomy economy, CompanionBedSleep ally, float x)
        {
            for (int row = 0; row < choices.Count; row++)
            {
                int choice = choices[row];
                string label;
                if (choice < WardrobeChoices.Length)
                {
                    bool locked = choice == 1 && (!economy || !economy.Data.ownPlayerJacket) ||
                                  choice == 4 && (!economy || !economy.Data.ownAllyClothes);
                    bool equipped = economy && (choice >= 3
                        ? ally && ally.WornStoreFit == choice - 3
                        : economy.Data.playerOutfit == choice && string.IsNullOrEmpty(economy.Data.wornPlayerClothing));
                    label = WardrobeChoices[choice] + (locked ? " · Shop" : equipped ? " · Equipped" : "");
                }
                else
                {
                    bool forAlly = choice >= AllyStoreWardrobeStart;
                    var product = FreeRoamEconomy.ClothingCatalog[choice - (forAlly ? AllyStoreWardrobeStart : WardrobeChoices.Length)];
                    label = product.Name + (economy.IsWearingClothing(product, forAlly ? ally : null) ? " · Equipped" : "");
                }
                var tile = new Rect(x, 168 + row * 38, 447, 34);
                if (GUI.Button(tile, label, choice == wardrobeSelection ? selected : button))
                    EquipWardrobeChoice(choice);
            }
        }

        int saveSelection, pendingLoad = -1;
        bool saveLoading;
        string saveNotice;
        void SaveAction(int slot, bool load)
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!session || !session.CanManageSaves) { saveNotice = "Save management unavailable in this mode."; return; }
            if (load && pendingLoad != slot)
            {
                pendingLoad = slot;
                saveNotice = "Select Load again to confirm. Unsaved progress will be lost.";
                return;
            }
            pendingLoad = -1;
            saveNotice = load ? session.ManualLoad(slot) : session.ManualSave(slot);
        }

        void DrawSaveLoad()
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            GUI.Label(new Rect(32,83,930,35), session && session.PrisonMission
                ? "Mission checkpoints · Prison arrival or carrier bridge"
                : "Autosave at checkpoints and every 90 seconds · Manual slots are separate", body);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && session && session.CanManageSaves;
            for (int i = 0; i < 7; i++)
            {
                float y = 130 + i * 58;
                string name = i == 0 ? "Autosave" : i == 6 ? "Backup" : "Slot " + i;
                string detail=session ? session.SaveDescription(i) : "Unavailable";
                if(session && session.SlotImage(i)) GUI.DrawTexture(new Rect(32,y,80,45),session.SlotImage(i),ScaleMode.ScaleToFit);
                GUI.Label(new Rect(121,y,561,54), name + " · " + detail, i == saveSelection ? selected : body);
                if (i != 6 && GUI.Button(new Rect(690,y,120,40), "Save", i == saveSelection && !saveLoading ? selected : button))
                { saveSelection = i; saveLoading = false; SaveAction(i,false); }
                if (GUI.Button(new Rect(820,y,145,40), i == 6 ? "Recover" : "Load", i == saveSelection && saveLoading ? selected : button))
                { saveSelection = i; saveLoading = true; SaveAction(i,true); }
            }
            GUI.enabled = enabled;
            GUI.Label(new Rect(32,545,930,55), saveNotice ?? "Up/down: slot · Left/right: Save/Load · Enter/A: confirm", body);
            if (GUI.Button(new Rect(32,605,190,32), "Back", button)) SetPage(Page.Hub);
        }

        MarsDayNightWeather LocalMarsClock()
        {
            if (!Player || FreeRoamSession.InNewEden) return null;
            var position = Player.transform.position;
            if (OrbitalStationHub.Contains(position) || SidonSurface.Contains(position)) return null;
            var weather = FindAnyObjectByType<MarsDayNightWeather>();
            return weather && weather.isActiveAndEnabled && weather.gameObject.scene == Player.gameObject.scene ? weather : null;
        }

        void DrawTimeOfDay()
        {
            var weather = LocalMarsClock();
            var earth = EarthDistrict.ForPlayer(Player);
            float hour = earth ? earth.Hour : weather ? weather.TimeOfDay : 0f;
            int minutes = Mathf.FloorToInt(Mathf.Repeat(hour, 24f) * 60f);
            GUI.Label(new Rect(32, 96, 680, 42), earth || weather
                ? $"Local {(earth ? "Earth" : "Mars")} time {minutes / 60:00}:{minutes % 60:00}"
                : "Time of day is available on Earth and Mars.", body);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && (earth || weather);
            for (int i = 0; i < TimeNames.Length; i++)
            {
                if (GUI.Button(new Rect(34, 156 + i * 58, 430, 48),
                    $"{TimeNames[i]}  ·  {TimeHours[i]:00}:00", i == hubSelection ? hubSelected : hubButton))
                    ActivateHubItem(i);
            }
            GUI.enabled = enabled;
            if (GUI.Button(new Rect(34, 415, 240, 38), "Back to Player Menu", button))
                SetPage(Page.Hub);
        }

        void DrawPlayerHub()
        {
            hubButton ??= new GUIStyle(button) { fontSize = 28, fontStyle = FontStyle.Bold };
            hubSelected ??= new GUIStyle(selected) { fontSize = 28 };
            if (page == Page.Progress) { DrawProgress(); return; }
            if (page == Page.TimeOfDay)
            {
                DrawTimeOfDay();
                return;
            }
            if(page==Page.ControlSettings)
            {
                if(GUI.Button(new Rect(32,91,245,40),"Keyboard",bindController?button:selected)) bindController=false;
                if(GUI.Button(new Rect(286,91,245,40),"Xbox controller",bindController?selected:button)) bindController=true;
                for(int i=0;i<ControlNames.Length;i++)
                {
                    string binding=unifiedInput?unifiedInput.BindingName((UnifiedControl)i,bindController):"Unbound";
                    if(GUI.Button(new Rect(32,146+i*53,645,45),ControlNames[i]+"    "+binding,i==hubSelection?hubSelected:hubButton))
                        ActivateHubItem(i);
                }
                GUI.Label(new Rect(32,423,900,55),bindingNotice??"Select an action to remap.\nLB / RB switches device · D-pad left / right sets hold duration.",body);
                if(unifiedInput)
                {
                    GUI.Label(new Rect(32,482,648,26),"Hold duration "+unifiedInput.HoldDuration.ToString("0.00")+" s",body);
                    float duration=GUI.HorizontalSlider(new Rect(32,520,360,20),unifiedInput.HoldDuration,.18f,.90f);
                    if(Mathf.Abs(duration-unifiedInput.HoldDuration)>.005f) unifiedInput.HoldDuration=duration;
                    if(GUI.Button(new Rect(405,507,45,32),"−",button)) unifiedInput.HoldDuration-=.05f;
                    if(GUI.Button(new Rect(458,507,45,32),"+",button)) unifiedInput.HoldDuration+=.05f;
                }
                if(GUI.Button(new Rect(32,574,239,38),"Back to Player Menu",button)) SetPage(Page.Hub);
                return;
            }
            if (page == Page.Hub)
            {
                float spacing = HubItemCount > 20 ? 44f : 48f;
                for (int i = 0; i < HubItemCount; i++)
                {
                    var tile = new Rect(34f + i % 2 * 468f, 94f + i / 2 * spacing, 447f, spacing - 6f);
                    if (GUI.Button(tile, HubLabel(i), i == hubSelection ? hubSelected : hubButton))
                    {
                        ActivateHubItem(i);
                        break;
                    }
                }
                GUI.Label(new Rect(36f, 592f, 901f, 39f), "Arrows / D-pad · Select     Enter / A · Open     Esc / B · Resume", body);
                return;
            }
            bool contextual=page==Page.ContextChoices;
            int count=contextual?hubChoices.Count:HubItemCount;
            for(int i=0;i<count;i++)
            {
                string label=contextual?hubChoices[i].Label:HubLabel(i);
                if(GUI.Button(new Rect(32,102+i*61,640,50),label,i==hubSelection?hubSelected:hubButton))
                { ActivateHubItem(i); break; }
            }
        }
    }
}
