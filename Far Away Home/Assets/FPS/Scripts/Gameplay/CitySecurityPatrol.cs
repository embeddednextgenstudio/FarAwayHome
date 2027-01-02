using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CitySecurityPatrol : MonoBehaviour
    {
        const int OfficersPerCity = 6, BotsPerCity = 6;
        static CitySecurityPatrol active;
        readonly List<Unit> units = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        Health playerHealth, allyHealth;
        PenalColonyCast cast;
        MarsUmaStreaming roster;
        int streetOfficers;
        float nextRecruit;
        readonly Dictionary<Material, Material> suspectArmor = new();
        GameObject botPrefab;
        AudioClip shot;
        float nextTick, nextAllyCheck, alertUntil;
        int district = -1, alertDistrict = -1;
        Vector3 incident;
        Vector3 previousIncident;
        MeridianTrafficCar carToSteal, cruiser;
        MeridianTrafficCar[] traffic;
        Unit suspect, rival;
        float nextStreetIncident, incidentEnds, nextCivilianAlert;
        bool suspectDriving;
        bool nextIsTheft = true;
        const string WestCrew = "Ridge Runners", EastCrew = "Glass Knives";

        sealed class Unit
        {
            internal Transform Body, Visual;
            internal Health Health;
            internal PenalColonyActor Motion;
            internal AudioSource Speaker;
            internal Animator Animator;
            internal ImportedFPSWorldGun Weapon;
            internal Light MuzzleFlash;
            internal bool IsBot;
            internal Collider Collider;
            internal Vector3 Home, Destination;
            internal float AttackAt, NextStep, RestoreAt;
        }

        internal static void Install(FreeRoamSession owner)
        {
            if (!owner || !owner.Player || active) return;
            active = owner.gameObject.AddComponent<CitySecurityPatrol>();
            active.session = owner;
            active.player = owner.Player;
            active.playerHealth = owner.Player.GetComponent<Health>();
            active.cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            active.botPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-recon-drone");
            active.shot = owner.WeaponCatalog.Select(w=>w.Prefab?w.Prefab.ShootSfx:null).FirstOrDefault(c=>c);
        }

        internal static bool IsHumanOfficer(Health health)
        {
            if (!active || !health) return false;
            foreach (var unit in active.units)
                if (!unit.IsBot && unit.Health == health) return true;
            return false;
        }

        internal static Health ClosestAssaultOfficer(Vector3 point, float range)
        {
            if (!active) return null;
            Health closest = null;
            float best = range * range;
            foreach (var unit in active.units)
            {
                if (unit.IsBot || !unit.Body || !unit.Body.gameObject.activeInHierarchy ||
                    !unit.Health || unit.Health.CurrentHealth <= 0f) continue;
                float distance = (unit.Body.position - point).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = unit.Health;
            }
            return closest;
        }

        internal static void ReportPoliceHit(Vector3 point, GameObject source)
        {
            if (!active || !source || !active.player || MarsInvasion.StreetBattleAt(point) ||
                source.GetComponentInParent<PlayerCharacterController>() != active.player) return;
            bool newAlert = Time.time >= active.alertUntil || active.alertDistrict != CityStreet.District(point);
            active.alertDistrict = CityStreet.District(point);
            active.alertUntil = Time.time + 36f;
            active.incident = point;
            if (newAlert) active.session.Notify("Police units investigating the attack");
        }

        internal static bool PursuingDriver(Vector3 point) => active && active.alertUntil>Time.time &&
            active.alertDistrict==CityStreet.District(point);

        internal static bool ReportRoadCrime(Vector3 point)
        {
            if (!active || !active.player || MarsInvasion.StreetBattleAt(point)) return false;
            bool first = Time.time>=active.alertUntil || active.alertDistrict!=CityStreet.District(point);
            active.alertDistrict=CityStreet.District(point);
            active.alertUntil=Time.time+36f;
            active.incident=point;
            if (first) active.session.Notify("Road incident reported · Police responding");
            return true;
        }

        void Update()
        {
            if (!player || player.IsDead || MarsInvasion.CapturesInput || MarsInvasion.SuppressSurfaceWeather ||
                AnimeStoryPlayback.IsActive || Time.timeScale <= 0f) return;
            Transform vehicle = MeridianTrafficCar.ActiveStolenVehicle;
            var view = Camera.main;
            var orbit = view ? view.GetComponent<MarsRoverOrbitCamera>() : null;
            if (!vehicle && !player.isActiveAndEnabled && orbit) vehicle = orbit.Target;
            Vector3 viewer = vehicle ? vehicle.position : player.transform.position;
            float now = Time.time;
            if (now < nextTick) return;
            nextTick = now + .14f;
            int city = CityStreet.District(viewer);
            if (city != district && (viewer-CityStreet.Centers[city]).sqrMagnitude < 330f*330f)
                LoadDistrict(city);
            if (city != district) return;
            if(streetOfficers<OfficersPerCity && now>=nextRecruit)
            {
                nextRecruit=now+1f;
                RecruitPair();
            }

            bool searching = now < alertUntil && alertDistrict == district;
            if (searching && vehicle && vehicle.TryGetComponent<MeridianTrafficCar>(out var suspectCar) &&
                !carToSteal && now>=nextAllyCheck)
            {
                MeridianTrafficCar nearest=null;
                float best=150f*150f;
                foreach (var car in traffic)
                {
                    if (!car || !car.PoliceCar || !car.isActiveAndEnabled) continue;
                    float range=(car.transform.position-viewer).sqrMagnitude;
                    if (range>=best) continue;
                    best=range;
                    nearest=car;
                }
                if (nearest) nearest.Pursue(suspectCar);
            }
            if (searching && now >= nextAllyCheck)
            {
                nextAllyCheck = now+1f;
                var ally = CompanionBedSleep.CommandOwner;
                if (!ally)
                    ally = CompanionBedSleep.ActiveResidents.FirstOrDefault(a=>a && !a.IsSeparated &&
                        a.name=="MainHub_FemaleSoldier_Companion");
                allyHealth = ally && ally.isActiveAndEnabled ? ally.GetComponent<Health>() : null;
            }
            if (session.OpeningInProgress || MarsInvasion.StreetBattleAt(viewer))
            {
                if (suspect != null) EndStreetIncident();
                nextStreetIncident = now + 22f;
            }
            else TickStreetIncident(now, viewer);
            foreach (var unit in units)
                TickUnit(unit, now, searching);
        }

        void LoadDistrict(int city)
        {
            EndStreetIncident();
            nextStreetIncident = Time.time + 12f;
            traffic = FindObjectsByType<MeridianTrafficCar>();
            foreach (var unit in units)
                if (unit.Body) { unit.Body.gameObject.SetActive(false); Destroy(unit.Body.gameObject); }
            units.Clear();
            district = city;
            streetOfficers=0;
            for (int i = OfficersPerCity; i < OfficersPerCity+BotsPerCity; i++)
            {
                var anchor=CityStreet.Centers[city];
                float angle = i*2.399963f, distance = i<4?18f:i<8?49f:83f;
                var proposed=anchor+new Vector3(Mathf.Sin(angle)*distance,0,Mathf.Cos(angle)*distance);
                if (!FindStreet(proposed,i,out var foot) &&
                    !FindStreet(anchor,i,out foot)) continue;
                Spawn(foot,true);
            }
        }

        // Wait for the district roster and generate at most two UMA meshes per tick.
        void RecruitPair()
        {
            if(!roster) roster=FindAnyObjectByType<MarsUmaStreaming>();
            if(!roster) return;
            for(int j=0;j<2 && streetOfficers<OfficersPerCity;j++)
            {
                int pair=streetOfficers/2;
                bool male=streetOfficers%2!=0;
                float angle=pair*2.399963f;
                var radial=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                var anchor=CityStreet.Centers[district]+radial*(16f+pair*19f);
                var proposed=anchor+Vector3.Cross(Vector3.up,radial)*(male ? 2f : -2f);
                if(!FindStreet(proposed,streetOfficers,out var foot) &&
                    !FindStreet(CityStreet.Centers[district],streetOfficers,out foot)) return;
                if(Spawn(foot,false,false,male)==null) return;
                streetOfficers++;
            }
        }

        static bool FindStreet(Vector3 start,int seed,out Vector3 foot)
        {
            if (CityStreet.OpenPoint(start,out foot)) return true;
            for(int i=0;i<18;i++)
            {
                float angle=(i+seed)*2.399963f, range=3f+i*1.15f;
                if(CityStreet.OpenPoint(start+new Vector3(Mathf.Sin(angle)*range,0,Mathf.Cos(angle)*range),out foot))return true;
            }
            return false;
        }

        Unit Spawn(Vector3 foot, bool bot, bool criminal = false, bool male = false)
        {
            GameObject prefab = bot ? botPrefab : criminal && cast ? cast.Guard : null;
            if ((bot || criminal) && !prefab) return null;
            var parent = new GameObject(criminal ? "Street suspect" : bot ? "City police patrol bot" :
                male ? "City police · male officer" : "City police · female officer");
            parent.SetActive(false);
            parent.transform.SetParent(transform,false);
            parent.transform.position=foot;
            GameObject model;
            if(!bot && !criminal)
            {
                var officer=roster.BoardDriver(parent.transform,district,officer:true,maleOfficer:male);
                if(!officer) { Destroy(parent); return null; }
                officer.StandWatch();
                model=officer.gameObject;
            }
            else
            {
                model=Instantiate(prefab,parent.transform,false);
                foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled=false;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                if(criminal) PenalColonyCampaign.UseUrpArmor(model,suspectArmor,new Color(.72f,.52f,.42f));
            }
            if (bot)
            {
                model.transform.localPosition = Vector3.up*1.24f;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor",new Color(.18f,.52f,.83f));
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    renderer.SetPropertyBlock(block);
            }
            if (criminal)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(.48f, .29f, .22f));
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    renderer.SetPropertyBlock(block);
                }
            }
            var animator=criminal || bot ? model.GetComponentInChildren<Animator>() : null;
            PenalColonyActor motion=null;
            if (!bot && animator)
            {
                animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
                motion=parent.AddComponent<PenalColonyActor>();
                motion.Bind(animator,cast.GuardIdle,cast.GuardWalk,cast.Footstep);
                HeroCelLighting.Attach(model);
            }
            Collider body;
            if (bot)
            {
                var shape = model.AddComponent<BoxCollider>();
                var meshBounds = new Bounds(Vector3.zero, new Vector3(.85f, .6f, .85f));
                foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var bounds = part.bounds;
                    var center = model.transform.InverseTransformPoint(bounds.center);
                    var size = model.transform.InverseTransformVector(bounds.extents);
                    size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    meshBounds.Encapsulate(center - size);
                    meshBounds.Encapsulate(center + size);
                }
                shape.center = meshBounds.center;
                shape.size = meshBounds.size;
                body = shape;
            }
            else
            {
                var capsule = parent.AddComponent<CapsuleCollider>();
                capsule.center = Vector3.up * .89f;
                capsule.radius = .30f;
                capsule.height = 1.78f;
                body = capsule;
            }
            var health=parent.AddComponent<Health>();
            health.MaxHealth=bot?75f:65f;
            health.Restore(health.MaxHealth);
            parent.AddComponent<Damageable>();
            AddHumanoidHitZones(animator, parent.layer);
            var unit=new Unit
            {
                Body=parent.transform, Visual=model.transform, Home=foot, Destination=foot,
                Health=health, Animator=animator, Collider=body, IsBot=bot, Motion=motion, Speaker=PenalColonyCampaign.SpatialSound(parent)
            };
            unit.Speaker.maxDistance=30f;
            if (!criminal) health.OnDamaged+=(amount,source)=>ReportPoliceHit(unit.Body.position,source);
            health.OnDie+=()=>
            {
                unit.RestoreAt=Time.time+50f;
                parent.SetActive(false);
            };
            if (bot) WorldHackPanel.RegisterDevice(parent, $"patrol-bot:{district}:{units.Count}",
                WorldHackTerminal.Device.PatrolBot, model.transform);
            parent.SetActive(true);
            if (!criminal) units.Add(unit);
            return unit;
        }

        void TickStreetIncident(float now, Vector3 viewer)
        {
            if (suspect == null)
            {
                if (now < nextStreetIncident || !cast || !cast.Guard) return;
                if ((viewer - CityStreet.Centers[district]).sqrMagnitude > 280f * 280f)
                {
                    nextStreetIncident = now + 8f;
                    return;
                }
                if (nextIsTheft && district == 1 && TryStartTheft(now, viewer))
                {
                    nextIsTheft = false;
                    return;
                }
                if (TryStartDispute(now, viewer)) nextIsTheft = true;
                nextStreetIncident = now + 20f;
                return;
            }

            if (now >= incidentEnds || !Alive(suspect) ||
                (suspect.Body.position - viewer).sqrMagnitude > 135f * 135f)
            {
                EndStreetIncident();
                nextStreetIncident = now + 48f;
                return;
            }
            if (carToSteal)
            {
                if (suspectDriving)
                {
                    if (!cruiser) AssignCruiser();
                    bool stopped = cruiser &&
                        (cruiser.transform.position - carToSteal.transform.position).sqrMagnitude < 8f * 8f;
                    if (!carToSteal.isActiveAndEnabled || stopped || now >= incidentEnds - 16f) LeaveStolenCar();
                    return;
                }
                if (!carToSteal.ReadyForAmbientTheft)
                {
                    EndStreetIncident();
                    nextStreetIncident = now + 15f;
                    return;
                }
                Vector3 door = carToSteal.DriverDoorPoint;
                Vector3 towardDoor = Vector3.ProjectOnPlane(door - suspect.Body.position, Vector3.up);
                if (towardDoor.sqrMagnitude > 2.2f)
                {
                    if (CityStreet.Step(suspect.Body, door, .29f) && suspect.Motion) suspect.Motion.SetLocomotion(2f);
                    return;
                }
                if (!carToSteal.BoardAmbientThief(suspect.Body)) return;
                suspect.Collider.enabled = false;
                suspect.Body.gameObject.name = "Stolen vehicle driver";
                if (suspect.Motion) suspect.Motion.enabled = false;
                suspectDriving = true;
                incidentEnds = now + 43f;
                AssignCruiser();
                if ((door - viewer).sqrMagnitude < 64f * 64f) session.Notify("Police responding to a stolen vehicle");
                return;
            }

            TickSuspect(suspect, rival, now);
            if (Alive(rival)) TickSuspect(rival, suspect, now);
        }

        bool TryStartTheft(float now, Vector3 viewer)
        {
            foreach (var car in traffic)
            {
                if (!car || !car.ReadyForAmbientTheft) continue;
                Vector3 door = car.DriverDoorPoint;
                float distance = (door - viewer).sqrMagnitude;
                if (distance < 16f * 16f || distance > 90f * 90f) continue;
                if (!CityStreet.OpenPoint(door - car.transform.right * 1.1f - car.transform.forward * 1.5f, out var ground)) continue;
                suspect = Spawn(ground, false, true);
                if (suspect == null) return false;
                suspect.Body.name = EastCrew + " · driver";
                carToSteal = car;
                car.WaitForAmbientThief();
                incidentEnds = now + 8f;
                return true;
            }
            return false;
        }

        void AssignCruiser()
        {
            if (!carToSteal) return;
            float best = 185f * 185f;
            foreach (var car in traffic)
            {
                if (!car || !car.PoliceCar || !car.isActiveAndEnabled) continue;
                float distance = (car.transform.position - carToSteal.transform.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                cruiser = car;
            }
            if (cruiser) cruiser.Pursue(carToSteal);
        }

        void LeaveStolenCar()
        {
            Vector3 ground = default;
            bool hasGround = CityStreet.OpenPoint(carToSteal.DriverDoorPoint - carToSteal.transform.right * .7f, out ground) ||
                FindStreet(carToSteal.transform.position, district, out ground);
            carToSteal.ReleaseAmbientThief();
            if (cruiser) cruiser.Pursue(null);
            carToSteal = cruiser = null;
            suspectDriving = false;
            if (!hasGround)
            {
                EndStreetIncident();
                nextStreetIncident = Time.time + 75f;
                return;
            }
            suspect.Body.SetParent(transform, true);
            suspect.Body.gameObject.name = "Street suspect";
            suspect.Body.SetPositionAndRotation(ground, Quaternion.identity);
            suspect.Collider.enabled = true;
            if (suspect.Motion) suspect.Motion.enabled = true;
        }

        bool TryStartDispute(float now, Vector3 viewer)
        {
            foreach (var unit in units)
            {
                if (unit.IsBot || !Alive(unit)) continue;
                Vector3 point = unit.Body.position;
                float distance = (point - viewer).sqrMagnitude;
                if (distance < 18f * 18f || distance > 66f * 66f ||
                    (point - previousIncident).sqrMagnitude < 12f * 12f) continue;
                Vector3 offset = Vector3.ProjectOnPlane(viewer - point, Vector3.up).normalized;
                if (!FindStreet(point + offset * 8f, district, out var a) ||
                    !FindStreet(point + Quaternion.Euler(0f, 65f, 0f) * offset * 13f, district+3, out var b) ||
                    (a-b).sqrMagnitude < 16f || Physics.Linecast(a+Vector3.up, b+Vector3.up,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                suspect = Spawn(a, false, true);
                if (suspect == null) return false;
                rival = Spawn(b, false, true);
                suspect.Body.name = WestCrew + " · lookout";
                if (rival != null) rival.Body.name = EastCrew + " · lookout";
                suspect.Body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(b - a, Vector3.up));
                if (rival != null) rival.Body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(a - b, Vector3.up));
                if (rival != null)
                {
                    session.Notify("Police responding to a dispute between the Ridge Runners and Glass Knives");
                    foreach (var officer in units)
                    {
                        if (!Alive(officer) || (officer.Body.position-a).sqrMagnitude>55f*55f) continue;
                        officer.Destination = (officer.Body.position-a).sqrMagnitude <
                            (officer.Body.position-b).sqrMagnitude ? a : b;
                    }
                }
                previousIncident = point;
                incidentEnds = now + 32f;
                return true;
            }
            return false;
        }

        static bool Alive(Unit unit) => unit != null && unit.Body && unit.Health.CurrentHealth > 0f;

        void TickSuspect(Unit unit, Unit opponent, float now)
        {
            Health target = Alive(opponent) ? opponent.Health : null;
            if (!CanSee(unit, target))
            {
                target = null;
                foreach (var officer in units)
                    if (Alive(officer) && CanSee(unit, officer.Health)) { target = officer.Health; break; }
            }
            if (!target && playerHealth && (playerHealth.transform.position - unit.Body.position).sqrMagnitude < 12f * 12f &&
                CanSee(unit, playerHealth)) target = playerHealth;
            if (target) FireAt(unit, target, now, 5f);
            else if (Alive(opponent))
            {
                if (CityStreet.Step(unit.Body, opponent.Body.position, .23f) && unit.Motion) unit.Motion.SetLocomotion(1.6f);
            }
            else if (unit.Motion) unit.Motion.Hold();
        }

        void EndStreetIncident()
        {
            if (cruiser) cruiser.Pursue(null);
            if (carToSteal)
            {
                if (suspectDriving) carToSteal.ReleaseAmbientThief();
                carToSteal.CancelAmbientTheft();
            }
            if (suspect?.Body) RetireSuspect(suspect);
            if (rival?.Body) RetireSuspect(rival);
            suspect = rival = null;
            carToSteal = cruiser = null;
            suspectDriving = false;
        }

        void RetireSuspect(Unit unit)
        {
            unit.Body.gameObject.SetActive(false);
            Destroy(unit.Body.gameObject);
        }

        System.Collections.IEnumerator FlashMuzzle(Light flash)
        {
            flash.enabled = true;
            yield return new WaitForSeconds(.055f);
            if (flash) flash.enabled = false;
        }

        internal static bool RespondFromCruiser(TrafficDriver officer)
        {
            if (!active || !active.playerHealth || !officer) return false;
            active.StartCoroutine(active.CruiserResponse(officer));
            return true;
        }

        System.Collections.IEnumerator CruiserResponse(TrafficDriver officer)
        {
            var body=officer.transform;
            var unit=new Unit { Body=body, Visual=body, Health=officer.GetComponent<Health>(),
                Speaker=PenalColonyCampaign.SpatialSound(officer.gameObject), AttackAt=Time.time+.75f };
            float until=Time.time+36f;
            yield return null; // Newly added Health initializes in Start.
            while (body && unit.Health && unit.Health.CurrentHealth>0 && Time.time<until &&
                   playerHealth && playerHealth.CurrentHealth>0)
            {
                if (!unit.Animator) unit.Animator=officer.GetComponentInChildren<Animator>();
                if (!unit.Motion) unit.Motion=officer.GetComponent<PenalColonyActor>();
                var heading=Vector3.ProjectOnPlane(playerHealth.transform.position-body.position,Vector3.up);
                if (heading.sqrMagnitude>.01f) body.rotation=Quaternion.LookRotation(heading);
                if (unit.Motion && CanSee(unit,playerHealth)) FireAt(unit,playerHealth,Time.time,5f);
                yield return new WaitForSeconds(.12f);
            }
            if (officer && unit.Health && unit.Health.CurrentHealth>0) officer.Depart(body.position-body.forward);
        }

        void FireAt(Unit unit, Health target, float now, float damage)
        {
            Vector3 heading = Vector3.ProjectOnPlane(target.transform.position - unit.Body.position, Vector3.up);
            if (heading.sqrMagnitude > .01f) unit.Body.rotation = Quaternion.LookRotation(heading);
            if (unit.Motion) unit.Motion.Hold();
            if (now < unit.AttackAt) return;
            bool firstShot = !unit.MuzzleFlash;
            unit.AttackAt = now + Random.Range(.95f, 1.35f);
            if (!unit.MuzzleFlash)
            {
                var flash = new GameObject("Street weapon muzzle flash");
                flash.transform.SetParent(unit.Body, false);
                flash.transform.localPosition = new Vector3(.12f, 1.31f, .74f);
                unit.MuzzleFlash = flash.AddComponent<Light>();
                unit.MuzzleFlash.color = new Color(1f, .65f, .3f);
                unit.MuzzleFlash.range = 3f;
                unit.MuzzleFlash.intensity = 1.2f;
                unit.MuzzleFlash.shadows = LightShadows.None;
                var library = FindAnyObjectByType<ImportedFPSLibrary>();
                if (!unit.IsBot && unit.Animator && unit.Animator.isHuman && library && library.Model && library.Idle)
                {
                    unit.Weapon = unit.Body.gameObject.AddComponent<ImportedFPSWorldGun>();
                    unit.Weapon.Initialize(library, unit.Body.gameObject, unit.Animator, null, null);
                }
            }
            if (unit.Weapon) unit.Weapon.Fire();
            StartCoroutine(FlashMuzzle(unit.MuzzleFlash));
            if (shot) unit.Speaker.PlayOneShot(shot, .65f);
            if (firstShot && (unit == suspect || unit == rival))
                CivilianEvacuation.RaiseAlarm(new[] { unit.Body.position + Vector3.up }, 28f, 18f);
            if (now >= nextCivilianAlert)
            {
                nextCivilianAlert = now + .45f;
                MarsUmaCivilian.AlertNearby(unit.Body.position);
                FarAwayHome.LivingWorld.FAHLivingWorldAgent.PublishEvent(
                    FarAwayHome.LivingWorld.FAHLivingWorldAgent.WorldEvent.Gunfire, unit.Body.position, 24f);
            }
            target.TakeDamage(damage, unit.Body.gameObject);
        }

        void TickUnit(Unit unit,float now,bool searching)
        {
            if (!unit.Body) return;
            if(!unit.IsBot && !unit.Motion)
            {
                unit.Motion=unit.Visual.GetComponent<PenalColonyActor>();
                if(!unit.Motion) return;
                unit.Animator=unit.Visual.GetComponentInChildren<Animator>();
                AddHumanoidHitZones(unit.Animator,unit.Body.gameObject.layer);
            }
            if (unit.RestoreAt>0)
            {
                if(now<unit.RestoreAt || (unit.Home-player.transform.position).sqrMagnitude<18f*18f)return;
                unit.Body.position=unit.Home;
                unit.Health.Restore(unit.Health.MaxHealth);
                unit.Body.gameObject.SetActive(true);
                unit.RestoreAt=0f;
            }

            bool assault = MarsInvasion.StreetBattleAt(unit.Body.position);
            Health target = assault ? MarsInvasion.AssaultThreat(unit.Body, 32f) : null;
            searching &= !assault;
            if (searching && unit.IsBot)
            {
                if (CanSee(unit,playerHealth)) target=playerHealth;
                else if (CanSee(unit,allyHealth)) target=allyHealth;
            }
            else if (searching && CanSee(unit,playerHealth)) target=playerHealth;
            if (!target && !assault && !unit.IsBot && !carToSteal)
            {
                if (Alive(suspect) && CanSee(unit, suspect.Health)) target = suspect.Health;
                else if (Alive(rival) && CanSee(unit, rival.Health)) target = rival.Health;
            }
            if (target)
            {
                FireAt(unit, target, now, unit.IsBot ? 6f : 5f);
                return;
            }

            var destination=searching && (incident-unit.Home).sqrMagnitude<55f*55f ? incident : unit.Destination;
            if (!searching && !unit.IsBot && !carToSteal && Alive(suspect) &&
                (suspect.Body.position - unit.Home).sqrMagnitude < 45f * 45f)
            {
                var closest = Alive(rival) && (rival.Body.position-unit.Body.position).sqrMagnitude <
                    (suspect.Body.position-unit.Body.position).sqrMagnitude ? rival : suspect;
                destination = closest.Body.position;
            }
            if ((destination-unit.Body.position).sqrMagnitude < 1.4f ||
                !CityStreet.Step(unit.Body,destination,unit.IsBot?.30f:.20f))
            {
                if (unit.Motion) unit.Motion.Hold();
                if (now>=unit.NextStep)
                {
                    unit.NextStep=now+.8f;
                    var offset=Random.insideUnitCircle*13f;
                    if (FindStreet(unit.Home+new Vector3(offset.x,0,offset.y),units.IndexOf(unit),out var targetPoint))
                        unit.Destination=targetPoint;
                }
            }
            else if (unit.Motion) unit.Motion.SetLocomotion(Alive(suspect) || searching ? 2f : 1.45f);
            if (unit.IsBot) unit.Visual.localPosition=Vector3.up*(1.24f+Mathf.Sin(now*2.4f+unit.Home.x)*.10f);
        }

        static bool CanSee(Unit unit,Health target)
        {
            if (!target || !target.isActiveAndEnabled || target.CurrentHealth<=0f) return false;
            var eye=unit.Body.position+Vector3.up*1.48f;
            var aim=target.transform.position+Vector3.up*1.24f;
            var delta=aim-eye;
            if (delta.sqrMagnitude>32f*32f || Vector3.Dot(delta.normalized,unit.Body.forward)<-.12f) return false;
            return !Physics.Linecast(eye,aim,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                hit.transform.IsChildOf(target.transform);
        }

        // Animated hit zones follow the silhouette. The root capsule remains the physical body.
        internal static void AddHumanoidHitZones(Animator animator, int layer)
        {
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return;
            AddHitZone(animator.GetBoneTransform(HumanBodyBones.Head), layer, .15f);
            AddHitZone(animator.GetBoneTransform(HumanBodyBones.Chest), layer, .25f);
            AddHitZone(animator.GetBoneTransform(HumanBodyBones.Hips), layer, .21f);
            AddHitZone(animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), layer, .13f);
            AddHitZone(animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), layer, .13f);
        }

        static void AddHitZone(Transform joint, int layer, float radius)
        {
            if (!joint) return;
            var zone = new GameObject("Animated projectile hit zone").transform;
            zone.gameObject.layer = layer;
            zone.SetParent(joint, false);
            var shape = zone.gameObject.AddComponent<SphereCollider>();
            var scale = joint.lossyScale;
            shape.radius = radius / Mathf.Max(.001f, Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            shape.isTrigger = true;
        }

        void OnDestroy()
        {
            EndStreetIncident();
            foreach (var material in suspectArmor.Values) if (material) Destroy(material);
            if (active == this) active = null;
        }
    }
}
