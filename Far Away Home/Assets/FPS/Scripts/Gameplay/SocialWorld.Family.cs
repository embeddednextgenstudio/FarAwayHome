using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        readonly Dictionary<string, FamilyChildVisual> nursery = new();
        readonly Dictionary<string, SocialResidentActor> grown = new();
        readonly Dictionary<string, Transform> familyUnits = new();
        HomeUmaCompanionSettings familyModels;
        FamilyChild activityChild;
        string familyActivity;
        float activityEnds;
        Vector3 activityStart;
        string familySelection;
        double nextFamilyMatch;
        float nextHomeCheck;
        bool insideFamilyHome;
        const int HomeFamilyVisualLimit = 5;
        const int ResidentVisualLimit = 8;

        internal bool IsCoParent(CompanionBedSleep ally)
        {
            if (Ledger == null) return false;
            var identity = ally.GetComponent<SocialIdentity>();
            string id = identity && !string.IsNullOrEmpty(identity.Id) ? identity.Id : FemaleId(ally.SocialPersistentId);
            return Ledger.State.children.Exists(child => child.mother == id);
        }

        internal bool PlanFamilyChild(CompanionBedSleep mother, out string reason)
        {
            if (Ledger == null || SaveReadOnly)
            { reason = "The household save is unavailable."; return false; }
            if (!mother || !mother.HomeInterior)
            { reason = "Plan a family together at home."; return false; }
            var identity = mother.GetComponent<SocialIdentity>();
            string id = identity && !string.IsNullOrEmpty(identity.Id) ? identity.Id : FemaleId(mother.SocialPersistentId);
            bool meridian = mother.HomeInterior.transform.position.x > 500f;
            if (!Ledger.TryPlanChild(id, mother.CompanionName, meridian, Random.Range(0, int.MaxValue), out var child, out reason)) return false;
            if (Save()) return true;
            Ledger.State.children.Remove(child);
            reason = "The plan could not be saved. Please try again.";
            return false;
        }

        bool NearFamilyHome(bool meridian)
        {
            if (Player && (AtlantisFamilyTower.NurseryParent(Player.transform.position) ||
                AtlantisFamilyTower.ChildrenParent(Player.transform.position) ||
                AtlantisFamilyTower.LivingChildrenParent(Player.transform.position))) return true;
            var nurseryRoom = FamilyUnitInterior.NurseryFor(Player);
            if (nurseryRoom) return nurseryRoom.NurseryDistrict == meridian;
            if (!Player || (Player.transform.position.x > 500f) != meridian) return false;
            if (Time.unscaledTime < nextHomeCheck) return insideFamilyHome;
            nextHomeCheck = Time.unscaledTime + .35f;
            Vector3 point = Player.transform.position;
            insideFamilyHome = FindObjectsByType<CompanionResidenceRooms>()
                .Any(home => home.SecondCity == meridian && home.Interior && FamilyHomeContains(home.Interior, point));
            if (!insideFamilyHome)
                insideFamilyHome = CompanionBedSleep.ActiveResidents.Any(home => home && !home.IsSeparated &&
                    home.HomeInterior && FamilyHomeContains(home.HomeInterior, point));
            return insideFamilyHome;
        }

        static bool FamilyHomeContains(BoxCollider volume, Vector3 point) =>
            new Bounds(volume.center, volume.size + Vector3.one * .35f)
                .Contains(volume.transform.InverseTransformPoint(point));

        bool CanUseNurseryShortcut() =>
            Player && Player.isActiveAndEnabled && Player.TryGetComponent<PlayerInputHandler>(out var input) && input.CanProcessInput() &&
            !FieldTerminal.CapturesInput && !HomeCompanionComputer.CapturesInput &&
            !HomeFoodStation.CapturesInput && !DialogueCloseUp.IsActive &&
            (FamilyUnitInterior.NurseryFor(Player) || NearFamilyHome(Player.transform.position.x > 500f));

        void ToggleNursery()
        {
            if (FamilyUnitInterior.NurseryFor(Player) is { } room)
                room.LeaveNursery();
            else
                FamilyUnitInterior.OpenNursery(Player, Player.transform.position.x > 500f);
            UpdateNursery();
        }

        bool TrySeedStarterBaby()
        {
            var state = Ledger.State;
            if (!state.starterBabyPending || SaveReadOnly) return false;
            if (state.children.Count > 0)
            {
                state.starterBabyPending = false;
                return true;
            }

            var mother = CompanionBedSleep.ActiveResidents.FirstOrDefault(ally =>
                ally && ally.name == "MainHub_FemaleSoldier_Companion" && ally.HomeInterior);
            if (!mother) return false;
            var identity = mother.GetComponent<SocialIdentity>();
            string motherId = identity && !string.IsNullOrEmpty(identity.Id) ? identity.Id : FemaleId(mother.SocialPersistentId);
            bool meridian = mother.HomeInterior.transform.position.x > 500f;
            if (!Ledger.TryPlanChild(motherId, "Maxime", meridian, Random.Range(0, int.MaxValue), out var baby, out _))
                return false;

            baby.bornAt = state.hours;
            baby.lastCareAt = state.hours;
            baby.birthAnnounced = true;
            baby.memory = "My family welcomed me home.";
            state.starterBabyPending = false;
            return true;
        }

        void TickFamily()
        {
            if (!Player || Time.timeScale <= 0f || Player.IsDead || PhotoMode.IsActive || MarsInvasion.CapturesInput) return;
            bool changed = TrySeedStarterBaby();
            bool haveInfants = false;
            foreach (var child in Ledger.State.children)
            {
                int age = Ledger.Age(child);
                if (age < 0) continue;
                if (!child.birthAnnounced)
                {
                    child.birthAnnounced = true;
                    child.memory = "My family welcomed me home.";
                    Subtitle(child.name + " was born · " + (child.female ? "girl" : "boy") + " · See Family in F6.");
                    changed = true;
                }
                if (age < 2) haveInfants = true;
                if (age < 18) changed |= Ledger.UpdateChildCare(child);
                else if (!child.movedOut)
                {
                    child.movedOut = true;
                    Subtitle(child.name + " turned 18 and moved to " + FamilyAddress(child) + ".");
                    changed = true;
                }
            }

            var economy = FreeRoamEconomy.Instance;
            if (haveInfants && economy && !economy.Food.milkReminded &&
                economy.Food.hours - economy.Food.lastMilkPurchase >= FreeRoamEconomy.WeekHours &&
                Ledger.State.children.Any(c => Ledger.Age(c) is >= 0 and < 2 && Ledger.State.hours - c.lastCareAt >= FreeRoamEconomy.WeekHours))
            {
                economy.Food.milkReminded = true;
                economy.GetComponent<FreeRoamSession>()?.Notify("Baby feeding is due · Buy milk or ask the baby's mother.");
                economy.Commit();
            }

            if (Ledger.State.children.Count == 0) return;
            UpdateNursery();
            UpdateAdultFamily();
            if (Ledger.State.hours >= nextFamilyMatch)
            {
                nextFamilyMatch = Ledger.State.hours + .4d;
                changed |= MatchAdultFamily();
            }
            if (changed) Save();
        }

        void UpdateNursery()
        {
            var room = FamilyUnitInterior.NurseryFor(Player);
            var highRise = Player ? AtlantisFamilyTower.NurseryParent(Player.transform.position) : null;
            var childrenFloor = Player ? AtlantisFamilyTower.ChildrenParent(Player.transform.position) : null;
            var livingFloor = Player ? AtlantisFamilyTower.LivingChildrenParent(Player.transform.position) : null;
            var visible = highRise
                ? Ledger.State.children.Where(c => Ledger.Age(c) is >= 0 and < 2)
                    .OrderBy(c => c.unit).Take(SocialLedger.FamilyLimit).ToArray()
                : childrenFloor
                ? Ledger.State.children.Where(c => Ledger.Age(c) is >= 2 and < 18)
                    .OrderByDescending(c => c.id == familySelection).ThenBy(c => c.unit).Take(AtlantisFamilyTower.ChildBedroomCapacity).ToArray()
                : room
                ? Ledger.State.children.Where(c => c.meridian == room.NurseryDistrict && Ledger.Age(c) is >= 0 and < 2)
                    .OrderBy(c => c.unit).Take(SocialLedger.FamilyLimit).ToArray()
                : livingFloor
                ? Ledger.State.children.Where(c => Ledger.Age(c) is >= 0 and < 18)
                    .OrderByDescending(c => c.id == familySelection).ThenBy(c => c.unit).Take(HomeFamilyVisualLimit).ToArray()
                : Ledger.State.children.Where(c => Ledger.Age(c) is >= 0 and < 18 && NearFamilyHome(c.meridian))
                    .OrderByDescending(c => c.id == familySelection).ThenBy(c => c.unit).Take(HomeFamilyVisualLimit).ToArray();
            var kept = new HashSet<string>(visible.Select(c => c.id));
            foreach (var stale in nursery.Keys.Where(id => !kept.Contains(id)).ToArray())
            {
                if (nursery[stale]) Destroy(nursery[stale].gameObject);
                nursery.Remove(stale);
            }
            for (int i = 0; i < visible.Length; i++)
            {
                var child = visible[i];
                int age = Ledger.Age(child);
                int stage = age < 2 ? 0 : age < 7 ? 1 : age < 13 ? 2 : 3;
                var parent = highRise ? highRise : childrenFloor ? childrenFloor : room ? room.transform : livingFloor ? livingFloor : transform;
                if (nursery.TryGetValue(child.id, out var current) && current && current.Stage == stage &&
                    current.transform.parent == parent)
                {
                    if (highRise) AtlantisFamilyTower.PlaceInfant(current.transform,i);
                    else if (childrenFloor) AtlantisFamilyTower.PlaceChild(current.transform,i);
                    else if (room) room.PlaceInfant(current.transform, i);
                    else if (livingFloor) AtlantisFamilyTower.PlaceLivingChild(current.transform,i);
                    continue;
                }
                if (current) Destroy(current.gameObject);
                Vector3 point = default;
                if (!highRise && !childrenFloor && !livingFloor && !room && !TryNurseryPoint(child, i, out point))
                { nursery.Remove(child.id); continue; }
                var obj = new GameObject(child.name + " · family");
                obj.transform.SetParent(parent, false);
                if (highRise) AtlantisFamilyTower.PlaceInfant(obj.transform,i);
                else if (childrenFloor) AtlantisFamilyTower.PlaceChild(obj.transform,i);
                else if (room) room.PlaceInfant(obj.transform, i);
                else if (livingFloor) AtlantisFamilyTower.PlaceLivingChild(obj.transform,i);
                else obj.transform.position = point;
                var model = obj.AddComponent<FamilyChildVisual>();
                model.Build(child.name, child.female, stage, child.unit, fixedBassinet: highRise != null || room != null);
                nursery[child.id] = model;
            }
        }

        bool TryNurseryPoint(FamilyChild child, int index, out Vector3 result)
        {
            result = default;
            var room = FindObjectsByType<CompanionResidenceRooms>().FirstOrDefault(r => r.SecondCity == child.meridian && r.Interior);
            if (room && room.CommonSpots != null && room.CommonSpots.Length > index && room.CommonSpots[index] &&
                ChildFloor(room.CommonSpots[index].position, out result)) return true;
            var mother = PersonTransform(child.mother);
            if (!mother || !mother.TryGetComponent<CompanionBedSleep>(out var ally) || !ally.HomeWaitAnchor) return false;
            var anchor = ally.HomeWaitAnchor;
            Vector3 offset = anchor.right * ((index % 3 - 1) * .73f) + anchor.forward * (-1.1f - index / 3 * .78f);
            return ChildFloor(anchor.position + offset, out result);
        }

        static bool ChildFloor(Vector3 requested, out Vector3 result)
        {
            result = default;
            if (!Physics.Raycast(requested + Vector3.up * .7f, Vector3.down, out var hit, 1.45f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .75f) return false;
            result = hit.point + Vector3.up * .025f;
            return !Physics.CheckSphere(result + Vector3.up * .35f, .20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        static string FamilyAddress(FamilyChild child)
        {
            var building = SocialResidents.All[(Mathf.Max(1, child.unit) - 1) % SocialResidents.All.Length].Building;
            return building + " · Unit " + (201 + (Mathf.Max(1, child.unit) - 1) / SocialResidents.All.Length);
        }

        void UpdateAdultFamily()
        {
            if (!Locomotion || !MaleModel || !Player || Venues.Count == 0) return;
            if (!familyModels) familyModels = Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options");
            float distance = (Player.transform.position - new Vector3(1040f,-6f,-80f)).sqrMagnitude;
            var wanted = distance < 475f * 475f ? Ledger.State.children.Where(Ledger.IsAdult)
                .OrderByDescending(c => c.id == familySelection)
                .ThenBy(c => ApartmentDistance(c, Player.transform.position))
                .ThenBy(c => c.unit).Take(ResidentVisualLimit).ToArray() : System.Array.Empty<FamilyChild>();
            foreach (string key in grown.Keys.Where(id => wanted.All(c => c.id != id)).ToArray())
            {
                if (grown[key]) { Residents.Remove(grown[key]); Destroy(grown[key].gameObject); }
                grown.Remove(key);
                People.Remove(key);
            }
            // Instantiate at most one UMA character at a time.
            foreach (var adult in wanted)
            {
                if (grown.ContainsKey(adult.id)) continue;
                var avatar = adult.female ? (familyModels ? familyModels.FemaleModel : null) : MaleModel;
                if (!avatar || !TryFamilyUnit(adult, out var flat, out var street)) continue;
                var actor = new GameObject(adult.name + " · independent resident");
                actor.transform.SetParent(transform, false);
                actor.transform.position = flat.position;
                var local = actor.AddComponent<SocialResidentActor>();
                var profile = new ResidentProfile(adult.id, adult.name, street.Profile.Building, FamilyAddress(adult),
                    "A member of your family with a life of their own.", "Make a home in Glass Meridian.", "Independent",
                    adult.unit % 2 == 0 ? "garden" : "market", 12, 13);
                local.Initialize(this, adult.id, flat, street.Entrance, street.Work, street.Leisure, profile, avatar, adult.female);
                grown.Add(adult.id, local);
                Residents.Add(local);
                Register(local.GetComponent<SocialIdentity>());
                break;
            }
        }

        float ApartmentDistance(FamilyChild child, Vector3 position)
        {
            var host = Residents.FirstOrDefault(x => x && x.ResidentId == SocialResidents.All[(Mathf.Max(1, child.unit)-1) %
                SocialResidents.All.Length].Id);
            return host ? (host.Entrance.position - position).sqrMagnitude : float.PositiveInfinity;
        }

        bool TryFamilyUnit(FamilyChild child, out Transform flat, out SocialResidentActor host)
        {
            int slot = Mathf.Max(1, child.unit) - 1;
            var profile = SocialResidents.All[slot % SocialResidents.All.Length];
            host = Residents.FirstOrDefault(x => x && x.ResidentId == profile.Id);
            if (familyUnits.TryGetValue(child.id, out flat) && flat) return host;
            if (!host || !host.Home || !host.Home.parent || !host.Entrance) return false;
            var floor = host.Home.parent.parent;
            if (!floor) return false;
            int unit = slot / SocialResidents.All.Length;
            Vector3 offset = host.Home.right * (2.2f + (unit % 5) * 1.25f) + host.Home.forward * (.95f + (unit / 5) * 2.2f);
            Vector3 intended = host.Home.position + offset;
            NavMeshHit hit = default;
            bool placed = false;
            for (int i = 0; i < 9; i++)
            {
                Vector3 candidate = i == 0 ? intended : host.Entrance.position + Quaternion.AngleAxis((i-1)*45f,Vector3.up) *
                    host.Entrance.right * (2.4f + unit * .5f);
                if (!NavMesh.SamplePosition(candidate, out hit, 1.3f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - candidate.y) > .75f) continue;
                bool taken = false;
                foreach (var other in familyUnits.Values)
                    if (other && (other.position - hit.position).sqrMagnitude < .58f) { taken = true; break; }
                if (taken) continue;
                placed = true;
                break;
            }
            if (!placed) return false;
            flat = new GameObject(FamilyAddress(child)).transform;
            flat.SetParent(floor, true);
            flat.SetPositionAndRotation(hit.position, host.Home.rotation);
            Sign(flat, child.name + "\n" + FamilyAddress(child), new Vector3(0, .92f, 0), .052f);
            familyUnits[child.id] = flat;
            return true;
        }

        bool MatchAdultFamily()
        {
            foreach (var pair in grown)
            {
                var child = Ledger.Child(pair.Key);
                if (child == null || !string.IsNullOrEmpty(child.partner)) continue;
                var local = pair.Value;
                if (!local) continue;
                var candidate = People.Values.FirstOrDefault(x => x && x.Available && x.Id != child.id &&
                    x.Female != child.female && !x.GetComponent<CompanionBedSleep>() &&
                    !Ledger.FamilyBlocksRomance(child.id, x.Id) && (local.transform.position - x.transform.position).sqrMagnitude < 36f);
                if (!candidate || !CanContact(child.id, candidate.Id, .4)) continue;
                Ledger.Record(child.id, candidate.Id, SocialAct.TimeTogether, "We spent time getting to know each other.");
                Ledger.Record(candidate.Id, child.id, SocialAct.TimeTogether, "We spent time getting to know each other.");
                Ledger.Record(child.id, candidate.Id, SocialAct.SharedInterest, "We found that we enjoy the same things.");
                Ledger.Record(candidate.Id, child.id, SocialAct.SharedInterest, "We found that we enjoy the same things.");
                Ledger.Contact(child.id, candidate.Id, "Spent time together", false, true);
                if (Ledger.TrySetPartner(child, candidate.Id, candidate.Female))
                {
                    Ledger.Contact(child.id, candidate.Id, "Became partners by mutual choice", false, true);
                    return true;
                }
            }
            return false;
        }

        void OpenFamily()
        {
            if (!panelOpen) { oldLock = Cursor.lockState; oldCursor = Cursor.visible; }
            panelOpen = true;
            selected = "family";
            detailScroll = Vector2.zero;
            phoneCall = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void DrawFamily()
        {
            GUILayout.Label($"Family · {Ledger.State.children.Count} / {SocialLedger.FamilyLimit}", heading);
            var room = FamilyUnitInterior.NurseryFor(Player);
            if (room)
            {
                if (GUILayout.Button("Return home from nursery", button))
                {
                    ClosePanel();
                    ToggleNursery();
                    return;
                }
            }
            else if (Player && NearFamilyHome(Player.transform.position.x > 500f) &&
                GUILayout.Button("Visit nursery · 100 bassinets", button))
            {
                ClosePanel();
                ToggleNursery();
                return;
            }
            if (Ledger.State.children.Count == 0)
            {
                GUILayout.Label("Use Plan a child together with an eligible partner at home.", body);
                return;
            }
            foreach (var child in Ledger.State.children)
            {
                int age = Ledger.Age(child);
                string life = age < 0 ? $"Expected in {Mathf.CeilToInt((float)(child.bornAt - Ledger.State.hours))}h" :
                    age < 2 ? "Infant" : age < 18 ? $"Age {age} · At home" : $"Age {age} · {FamilyAddress(child)}";
                if (GUILayout.Button(child.name + " · " + life + (child.sick ? " · Needs care" : ""), button))
                    familySelection = child.id;
                if (familySelection != child.id || age < 0) continue;
                GUILayout.Label($"{(child.female ? "Girl" : "Boy")} · Mother: {child.motherName} · Bond {child.bond}/100", small);
                GUILayout.Label(child.memory + (child.missedCare > 0 ? " · Missed care remembered: " + child.missedCare : ""), small);
                if (!string.IsNullOrEmpty(child.partner)) GUILayout.Label("Partner: " + NameFor(child.partner), body);
                if (age < 2)
                {
                    if (GUILayout.Button("Feed baby milk", button)) FeedBaby(child, false);
                    if (GUILayout.Button("Ask mother to nurse", button)) FeedBaby(child, true);
                }
                else
                {
                    if (GUILayout.Button("Play a game at home", button)) StartFamilyTime(child, "Played a game together", NearFamilyHome(child.meridian));
                    if (GUILayout.Button("Play sports together", button))
                        StartFamilyTime(child, "Played a sport together", NearFamilyActivity<VenueSports>());
                    if (GUILayout.Button("Spend time fishing together", button))
                        StartFamilyTime(child, "Went fishing together", NearFamilyActivity<LakeRaceCourse>());
                    if (age >= 18 && grown.ContainsKey(child.id) && GUILayout.Button("Find in city", button)) TrackResident(child.id);
                    if (age >= 18 && familyUnits.TryGetValue(child.id, out var doorway) && doorway &&
                        (Player.transform.position - doorway.position).sqrMagnitude < 20f && GUILayout.Button("Visit their apartment", button))
                    {
                        ClosePanel();
                        FamilyUnitInterior.Open(Player, doorway, child);
                    }
                }
            }
            if (!string.IsNullOrEmpty(notice)) GUILayout.Label(notice, body);
        }

        bool NearFamilyActivity<T>() where T : Component =>
            Player && FindObjectsByType<T>().Any(at => (at.transform.position - Player.transform.position).sqrMagnitude < 35f * 35f);

        void FeedBaby(FamilyChild child, bool nurse)
        {
            if (SaveReadOnly || !NearFamilyHome(child.meridian) || Ledger.Age(child) is < 0 or >= 2)
            { notice = "Feed the baby at the family home."; return; }
            if (!child.sick && Ledger.State.hours - child.lastCareAt < FreeRoamEconomy.DayHours)
            { notice = "The baby was fed recently."; return; }
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return;
            if (nurse)
            {
                if (!People.TryGetValue(child.mother, out var mother) || !mother || !mother.Available ||
                    (mother.transform.position - Player.transform.position).sqrMagnitude > 64f)
                { notice = "Their mother needs to be available nearby."; return; }
            }
            else
            {
                var milk = economy.Data.inventory?.Find(x => x.Item == FreeRoamEconomy.Milk && (string.IsNullOrEmpty(x.Holder) ||
                    x.Holder == (child.meridian ? "kitchen:meridian" : "kitchen:helix")));
                if (milk == null) { notice = "Buy milk at a food store. Bring it home in your backpack or fridge."; return; }
                economy.Data.inventory.Remove(milk);
            }
            Ledger.GiveCare(child, nurse ? "My mother fed and cared for me." : "My father took time to feed me.", 7);
            notice = nurse ? "Mother fed the baby." : "The baby has been fed.";
            economy.Food.milkReminded = false;
            Save();
            economy.Commit();
        }

        internal void RecordFamilyMeal()
        {
            if (Ledger == null || SaveReadOnly) return;
            bool meridian = Player && Player.transform.position.x > 500f;
            foreach (var child in Ledger.State.children)
                if (child.meridian == meridian && Ledger.Age(child) is >= 2 and < 18)
                    Ledger.GiveCare(child, "We shared a meal together at home.", 5);
            Save();
        }

        void GiftFood(SocialIdentity person)
        {
            if (!person || !person.Available || (person.transform.position - Player.transform.position).sqrMagnitude > 25f)
            { notice = "Meet them in person to give food."; return; }
            var economy = FreeRoamEconomy.Instance;
            var food = economy ? economy.Data.inventory?.Find(x => string.IsNullOrEmpty(x.Holder) &&
                FreeRoamEconomy.CanGiftFood(x.Item)) : null;
            if (food == null) { notice = "Carry a meal, ration, fruit or greens."; return; }
            if (person.TryGetComponent<CompanionBedSleep>(out var ally))
            {
                notice = economy.GiveAllyFood(ally, 1, food) ? "Food given to " + person.DisplayName + "." :
                    "Food could not be given to the ally.";
                return;
            }
            economy.Data.inventory.Remove(food);
            if (person.TryGetComponent<Health>(out var health)) health.Heal(health.MaxHealth * .20f);
            MarkResidentFed(person.Id);
            Ledger.Record(person.Id, "player", SocialAct.Help, "You brought me food.");
            var child = Ledger.Child(person.Id);
            if (child != null) Ledger.GiveCare(child, "My family brought me food.", 6);
            notice = "Food given to " + person.DisplayName + ".";
            economy.Commit();
            Save();
        }

        void StartFamilyTime(FamilyChild child, string activity, bool rightPlace)
        {
            if (!rightPlace || Ledger.IsAdult(child) && (!grown.TryGetValue(child.id, out var adult) || !adult ||
                (adult.transform.position - Player.transform.position).sqrMagnitude > 100f))
            { notice = "Go to the activity location. Adult children also need to be nearby."; return; }
            if (Ledger.State.hours - child.lastActivityAt < FreeRoamEconomy.DayHours || activityChild != null)
            { notice = "You already spent family time together today."; return; }
            activityChild = child;
            familyActivity = activity;
            activityStart = Player.transform.position;
            activityEnds = Time.time + 8f;
            ClosePanel();
            Subtitle(activity + " · Stay in the area for 8 seconds.", 8f);
        }

        void TickFamilyActivity()
        {
            if (activityChild == null) return;
            if (!Player || Player.IsDead || (Player.transform.position - activityStart).sqrMagnitude > 64f)
            { activityChild = null; Subtitle("Family time interrupted."); return; }
            if (Time.time < activityEnds) return;
            activityChild.lastActivityAt = Ledger.State.hours;
            Ledger.AddFamilyBond(activityChild, familyActivity + ".", 10);
            Subtitle(activityChild.name + " enjoyed spending time with you.");
            activityChild = null;
            Save();
        }
    }
}
