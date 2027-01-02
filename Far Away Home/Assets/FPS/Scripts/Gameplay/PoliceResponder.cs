using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    // One controller for beat officers, checkpoint sentries and dismounted crews.
    public sealed class PoliceResponder : MonoBehaviour
    {
        internal enum Phase { Patrol, Assess, Warn, Intercept, Secure, MoveToCover, Duck, Peek, Engage, Reload, Search, Return, Hit, Down, Recover }
        internal Phase State { get; private set; }
        public string CurrentState => State.ToString();
        public Vector3 CoverPoint => cover ? point : Vector3.zero;
        static readonly List<PoliceResponder> squad = new();
        static float nextWarning;
        static bool debug;
        Transform actor;
        Vector3 home, incident, point, peek, lastSeen;
        Health health;
        PenalColonyActor motion;
        Animator rig;
        ImportedFPSWorldGun gun;
        AudioSource speaker;
        Light flash;
        LineRenderer tracer;
        Material traceMaterial;
        Collider cover;
        NavMeshPath path;
        int waypoint, rounds=18, burst;
        float nextThink, nextShot, nextCover, warnedUntil, threatUntil, investigateUntil,
            hurtUntil, reloadUntil, phaseUntil, lastSight, flashUntil, nextWarningAt, retreatUntil;
        bool street, mobile, hitByPlayer;
        MeridianTrafficCar stolen;
        float interceptUntil, lastContact;
        bool challenged;
        internal static void DispatchFoot(MeridianTrafficCar car,PoliceResponder arriving=null)
        {
            if(!car)return;
            PoliceResponder nearest=null;
            float best=65f;
            foreach(var ai in squad)
            {
                if(ai.stolen==car && Time.time<ai.interceptUntil && !arriving)return;
                if(arriving && ai!=arriving && ai.stolen==car)
                {
                    ai.stolen=null;
                    ai.State=Phase.Return;
                }
                if(arriving && ai!=arriving)continue;
                if(!ai.health || ai.health.CurrentHealth<=0 || ai.hitByPlayer || !ai.enabled)continue;
                var gap=car.transform.position-ai.transform.position;
                if(Mathf.Abs(gap.y)>12 || gap.magnitude>=best)continue;
                nearest=ai;
                best=gap.magnitude;
            }
            if(!nearest)return;
            nearest.stolen=car;
            nearest.interceptUntil=Time.time+25f;
            nearest.lastContact=Time.time;
            nearest.challenged=false;
            nearest.cover=null;
            nearest.State=Phase.Intercept;
        }
        PlayerWeaponsManager weapons;
        internal bool Busy => State!=Phase.Patrol || Time.time<investigateUntil;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSquad(){ squad.Clear(); nextWarning=0; debug=false; }

        internal static void Enlist(TrafficDriver driver, Transform root, bool crew, bool attacked)
        {
            if (!driver || !root) return;
            var ai=root.GetComponent<PoliceResponder>() ?? root.gameObject.AddComponent<PoliceResponder>();
            ai.actor=driver.transform;
            ai.street=root!=ai.actor;
            ai.mobile=crew;
            ai.home=root.position;
            ai.health=root.GetComponent<Health>();
            if (!ai.health)
            {
                var capsule=root.gameObject.AddComponent<CapsuleCollider>();
                capsule.center=Vector3.up*.89f; capsule.height=1.78f; capsule.radius=.27f;
                CivilianMedicalResponse.Attach(root.gameObject);
                ai.health=root.GetComponent<Health>();
            }
            ai.health.OnDamaged-=ai.Hit;
            ai.health.OnDamaged+=ai.Hit;
            ai.speaker=PenalColonyCampaign.SpatialSound(root.gameObject);
            if(crew)
            {
                ai.Alert(root.position,attacked,attacked);
                if(!attacked && !MeridianTrafficCar.ActiveStolenVehicle) ai.Warn("Police · Clear the roadway");
            }
        }

        void OnEnable(){ if(!squad.Contains(this)) squad.Add(this); }
        void OnDisable(){ squad.Remove(this); cover=null; if(flash) flash.enabled=false; }
        void OnDestroy(){ if(health) health.OnDamaged-=Hit; if(traceMaterial)Destroy(traceMaterial); }

        internal static void Report(Vector3 at,bool shooting,bool hostile=false)
        {
            foreach(var ai in squad)
            {
                float distance=(at-ai.transform.position).sqrMagnitude;
                if(distance>(shooting?42*42:24*24)) continue;
                ai.Alert(at,shooting&&!hostile&&distance<8*8,shooting&&distance<6*6);
            }
        }

        void Hit(float amount,GameObject source)
        {
            if(!health || amount<=0) return;
            bool player=source && source.GetComponentInParent<PlayerCharacterController>();
            Alert(source?source.transform.position:transform.position,player,true);
            hurtUntil=Time.time+(amount>22?.68f:.31f);
            if(health.GetRatio()<.3f && player)
            {
                retreatUntil=Time.time+5;
                CitySecurityPatrol.ReportPoliceHit(transform.position,source);
                foreach(var ally in squad)
                    if(ally!=this && (ally.transform.position-transform.position).sqrMagnitude<35*35)
                        ally.Alert(transform.position,true,false);
            }
        }

        void Alert(Vector3 at,bool attack,bool flinch)
        {
            incident=at;
            investigateUntil=Time.time+(attack?36:9);
            if(attack){threatUntil=Time.time+36;hitByPlayer=true;}
            if(flinch){motion?.ReactToNearMiss();hurtUntil=Time.time+.28f;}
            if(State==Phase.Patrol){State=Phase.Assess;phaseUntil=Time.time+.25f;}
        }

        void Warn(string message)
        {
            if(Time.time<nextWarning || Time.time<nextWarningAt) return;
            CitySecurityPatrol.Warning(message);
            nextWarning=Time.time+3;nextWarningAt=Time.time+10;
        }

        void Update()
        {
            if(flash && Time.time>flashUntil){flash.enabled=false;if(tracer)tracer.enabled=false;}
            if(!actor || !health || !CitySecurityPatrol.Player || Time.timeScale<=0) return;
            if(squad.Count>0 && squad[0]==this && UnityEngine.InputSystem.Keyboard.current?.f8Key.wasPressedThisFrame==true) debug=!debug;
            if(CivilianMedicalResponse.IsDowned(transform)||health.CurrentHealth<=0)
            {
                State=Phase.Down; cover=null; if(gun) gun.SetDuty(false);return;
            }
            if(State==Phase.Down){State=Phase.Recover; phaseUntil=Time.time+1; }
            if(State==Phase.Recover && Time.time<phaseUntil) return;
            if(!motion) motion=actor.GetComponent<PenalColonyActor>();
            if(!rig) rig=actor.GetComponentInChildren<Animator>();
            if(!motion || !rig || !rig.avatar || !rig.isHuman || !motion.enabled) return;
            var player=CitySecurityPatrol.Player;
            var target=player.transform.position+Vector3.up*1.25f;
            float now=Time.time;
            if(now<nextThink) return;
            float dt=Mathf.Clamp(now-nextThink+.08f,.04f,.18f);
            nextThink=now+.08f;
            var eye=transform.position+Vector3.up*1.48f;
            float range=(target-eye).magnitude;
            bool visible=range<45 && player.isActiveAndEnabled && !player.IsDead && Clear(eye,target);
            if(!weapons) weapons=player.GetComponent<PlayerWeaponsManager>();
            var cam=player.PlayerCamera;
            bool aimed=visible && weapons && weapons.IsAiming && cam &&
                Vector3.Angle(cam.transform.forward,transform.position+Vector3.up*1.25f-cam.transform.position)<Mathf.Clamp(36f/Mathf.Max(range,1),3,24);
            if(aimed)
            {
                if(now>=threatUntil) Warn("Police · Lower your weapon and step back");
                warnedUntil=now+3;investigateUntil=Mathf.Max(investigateUntil,now+7);incident=target;
            }
            bool hostile=hitByPlayer && now<threatUntil;
            if(!hostile) hitByPlayer=false;
            if(stolen)
            {
                var car=stolen.transform;
                var gap=car.position-transform.position;
                if(gap.sqrMagnitude<45*45 && Clear(eye,car.position+Vector3.up*1.52f))lastContact=now;
                if(hostile || now>interceptUntil || now-lastContact>8f || car!=MeridianTrafficCar.ActiveStolenVehicle)
                {
                    stolen=null;
                    if(!hostile)Alert(car.position,false,false);
                }
                else
                {
                    State=Phase.Intercept;
                    Face(car.position);
                    motion.SetShelterPose(false);
                    if(gap.sqrMagnitude<18*18 && !challenged)
                    {
                        Warn("Police · Stop, step out and keep your hands visible");
                        challenged=true;
                    }
                    if(gap.sqrMagnitude<6*6 || !stolen.StoppedForPolice)motion.Hold();
                    else
                    {
                        var verge=Vector3.Dot(transform.position-car.position,car.right)<0?-1:1;
                        if(!Move(car.TransformPoint(verge*2.15f,0,-1),dt))
                        {
                            var along=Vector3.ProjectOnPlane(gap,Vector3.up).normalized;
                            if(!Move(transform.position+Quaternion.AngleAxis(60*verge,Vector3.up)*along,dt) &&
                               !Move(transform.position+Quaternion.AngleAxis(-75*verge,Vector3.up)*along,dt))
                                motion.Hold();
                        }
                    }
                    return;
                }
            }
            if(!hostile && now>investigateUntil)
            {
                cover=null;
                if(State==Phase.Patrol)return;
                motion.SetShelterPose(false);
                if(gun)gun.SetDuty(false);
                if(mobile){State=Phase.Patrol;actor.GetComponent<TrafficDriver>().Depart(home);enabled=false;return;}
                if(!street && (home-transform.position).sqrMagnitude>1 && Move(home,dt)){State=Phase.Return;return;}
                State=Phase.Patrol;motion.Hold();return;
            }
            if(visible){lastSeen=target;lastSight=now;}
            var focus=hostile||aimed ? (visible?target:lastSeen) : incident;
            if(focus==Vector3.zero) focus=incident;
            Face(focus);
            if(now<hurtUntil){State=Phase.Hit;motion.Hold();motion.SetShelterPose(true);return;}
            if(State==Phase.Assess && now<phaseUntil)return;
            if(hostile || aimed || now<warnedUntil) Equip(focus);
            if(now>=nextCover)
            {
                nextCover=now+.55f;
                if(!Safe(cover) || Vector3.Dot(point-cover.bounds.center,focus-cover.bounds.center)>0)
                    FindCover(focus);
            }
            if(now<reloadUntil){State=Phase.Reload;motion.SetShelterPose(true);motion.Hold();return;}
            if(cover && (point-transform.position).sqrMagnitude>.36f && State!=Phase.Peek && State!=Phase.Engage)
            {
                State=Phase.MoveToCover;motion.SetShelterPose(false);
                if(Move(point,dt))return;
                cover=null;
            }
            if(!hostile || !visible && now-lastSight>3)
            {
                State=aimed?Phase.Warn:hostile?Phase.Search:Phase.Secure;
                motion.SetShelterPose(true);
                if(!cover && (focus-transform.position).sqrMagnitude<25)
                    Move(transform.position+Vector3.ProjectOnPlane(transform.position-focus,Vector3.up).normalized*2,dt);
                else motion.Hold();
                return;
            }
            if(now<retreatUntil || State==Phase.Duck&&now<phaseUntil)
            {motion.SetShelterPose(true);motion.Hold();return;}
            if(cover && (transform.position-peek).sqrMagnitude>.16f)
            {
                State=Phase.Peek; motion.SetShelterPose(false);
                if(Move(peek,dt))return;
                cover=null;
            }
            motion.Hold();motion.SetShelterPose(false);State=Phase.Engage;
            if(visible && gun && now>=nextShot) Shoot(target,range);
        }

        void Face(Vector3 target)
        {
            var dir=Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
            if(dir.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),50);
        }
        bool Clear(Vector3 origin,Vector3 target)
        {
            foreach(var h in Physics.RaycastAll(origin,(target-origin).normalized,Vector3.Distance(origin,target),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!h.transform.IsChildOf(transform)&&!h.transform.IsChildOf(CitySecurityPatrol.Player.transform))return false;
            return true;
        }
        bool Safe(Collider c)
        {
            if(!c || !c.enabled || !c.gameObject.activeInHierarchy)return false;
            var hull=c.GetComponentInParent<VehicleIntegrity>();
            if(hull && hull.Wrecked)return false;
            var car=c.GetComponentInParent<MeridianTrafficCar>();
            if(car)return car.SafeCover;
            return c.name=="Police cruiser" || (c.TryGetComponent<PatrolTrafficSpeed>(out var speed)&&speed.Stopped);
        }

        bool Ground(Vector3 pos,out Vector3 floor)
        {
            floor=pos;
            if(!Physics.Raycast(pos+Vector3.up*.63f,Vector3.down,out var h,1.3f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||h.normal.y<.77f||h.rigidbody)return false;
            floor=h.point;
            return true;
        }

        bool Free(Vector3 at)
        {
            foreach(var c in Physics.OverlapCapsule(at+Vector3.up*.31f,at+Vector3.up*1.48f,.27f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(transform))return false;
            return true;
        }

        void FindCover(Vector3 focus)
        {
            cover=null;path=null;float best=100;
            foreach(var c in Physics.OverlapSphere(transform.position,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(!(c is BoxCollider box) || !Safe(c)) continue;
                var t=c.transform;
                var local=t.InverseTransformPoint(focus)-box.center;
                int side=local.x>0?-1:1;
                foreach(int end in new[]{1,-1})
                {
                    var near=t.TransformPoint(box.center+new Vector3(side*(box.size.x*.5f+.56f),-box.center.y,end*(box.size.z*.5f-.7f)));
                    if(!Ground(near,out var foot)||!Free(foot))continue;
                    if(!c.Raycast(new Ray(foot+Vector3.up*.78f,focus-foot-Vector3.up*.78f),out _,Vector3.Distance(focus,foot)))continue;
                    if(squad.Exists(a=>a!=this&&a.cover&&(a.point-foot).sqrMagnitude<1.6f))continue;
                    var edge=foot+t.forward*(end*1.24f);
                    if(!Ground(edge,out var lean)||!Free(lean))continue;
                    float score=Vector3.Distance(transform.position,foot)+(end<0?1:0);
                    if(score>=best)continue;
                    NavMeshPath candidate=null;
                    if(NavMesh.SamplePosition(transform.position,out var start,.5f,NavMesh.AllAreas))
                    {
                        candidate=new NavMeshPath();
                        if(!NavMesh.CalculatePath(start.position,foot,NavMesh.AllAreas,candidate) ||
                            candidate.status!=NavMeshPathStatus.PathComplete)continue;
                    }
                    else if(Physics.Linecast(transform.position+Vector3.up*.65f,foot+Vector3.up*.65f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    cover=c;point=foot;peek=lean;best=score;path=candidate;waypoint=1;
                }
            }
        }

        bool Move(Vector3 goal,float dt)
        {
            if(path!=null&&goal==point)
            {
                var corners=path.corners;
                if(waypoint<corners.Length && Vector3.Distance(transform.position,corners[waypoint])<.4f)waypoint++;
                if(waypoint<corners.Length)goal=corners[waypoint];
            }
            var delta=Vector3.ProjectOnPlane(goal-transform.position,Vector3.up);
            if(delta.sqrMagnitude<.015f)return false;
            var step=Vector3.ClampMagnitude(delta,dt*2.9f);
            if(!Ground(transform.position+step,out var floor)||!Free(floor))return false;
            transform.position=floor;
            motion.SetLocomotion(step.magnitude/dt);return true;
        }

        void Equip(Vector3 focus)
        {
            if(!gun)
            {
                var lib=FindAnyObjectByType<ImportedFPSLibrary>();
                if(!lib||!lib.Model||!lib.Idle)return;
                gun=gameObject.AddComponent<ImportedFPSWorldGun>();
                gun.Initialize(lib,gameObject,rig,null,null);
                nextShot=Time.time+.38f;
                flash=new GameObject("Police muzzle").AddComponent<Light>();
                flash.transform.SetParent(transform,false);flash.range=2.3f;flash.color=new Color(1,.63f,.22f);flash.enabled=false;
            }
            gun.SetDuty(true,focus);
        }

        void Shoot(Vector3 target,float distance)
        {
            var muzzle=gun.DutyMuzzle;
            if(Vector3.Dot(transform.forward,(target-muzzle).normalized)<.75f ||
               !Clear(transform.position+Vector3.up*1.32f,muzzle)||!Clear(muzzle,target))return;
            var spread=Random.insideUnitSphere*(.035f+distance*.013f);
            var dir=(target+spread-muzzle).normalized;
            if(!Physics.Raycast(muzzle,dir,out var hit,48f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
            bool onTarget=hit.transform.IsChildOf(CitySecurityPatrol.Player.transform);
            if(!onTarget && (hit.rigidbody||hit.collider.GetComponentInParent<Health>()||hit.collider.GetComponentInParent<Animator>()))return;
            if(onTarget)CitySecurityPatrol.Player.GetComponent<Health>().TakeDamage(5,gameObject);
            flash.transform.position=muzzle;flash.enabled=true;flashUntil=Time.time+.055f;
            if(!tracer)
            {
                tracer=flash.gameObject.AddComponent<LineRenderer>();
                tracer.useWorldSpace=true;tracer.positionCount=2;
                tracer.startWidth=.014f;tracer.endWidth=.004f;
                tracer.startColor=new Color(1f,.77f,.31f,.8f);tracer.endColor=new Color(1f,.53f,.17f,.08f);
                var shader=Shader.Find("Sprites/Default");
                if(shader)tracer.sharedMaterial=traceMaterial=new Material(shader);
            }
            tracer.SetPosition(0,muzzle);tracer.SetPosition(1,hit.point);tracer.enabled=true;
            gun.Fire();
            if(CitySecurityPatrol.Shot)speaker.PlayOneShot(CitySecurityPatrol.Shot,.55f);
            nextShot=Time.time+.17f;
            if(++burst>=3)
            {
                burst=0;State=Phase.Duck;phaseUntil=Time.time+1.15f;nextShot=phaseUntil;
            }
            if(--rounds==0){rounds=18;reloadUntil=Time.time+gun.ReloadDuty();nextShot=reloadUntil;}
        }
        void OnGUI()
        {
            if(!debug || !Camera.main)return;
            var p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*2);
            if(p.z>0&&p.z<60)GUI.Box(new Rect(p.x-140,Screen.height-p.y-40,280,40),
                State+" · "+(stolen?"vehicle":hitByPlayer?"player":"incident")+" · "+rounds+"\n"+(cover?point.ToString():"no cover"));
        }
    }

    internal sealed class PatrolTrafficSpeed : MonoBehaviour
    {
        internal bool Stopped;
    }
}
