using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        sealed class FreightDuel
        {
            internal Transform walker, hatch, core, cockpit, leftGun, rightGun;
            internal readonly List<Transform> rollers = new();
            internal readonly List<Transform> legs = new();
            internal readonly List<Quaternion> legRest = new();
            internal readonly List<Transform> jets = new();
            internal readonly List<Transform> shutters = new();
            internal readonly List<Transform> gunsights = new();
            internal readonly RaycastHit[] hits = new RaycastHit[24];
            internal CharacterController motor;
            internal PlayerWeaponsManager guns;
            internal GameObject hud;
            internal MainHubPlayerShield shield;
            internal bool shieldHud;
            internal AudioSource audio, enemyAudio;
            internal AudioSource drive, warningAudio;
            internal AudioClip lockCue, ventCue;
            internal Light muzzleLight, coreLight;
            internal float hitUntil, shieldUntil, ventUntil;
            internal bool landedHit;
            internal int lastAttackPhase;
            internal Material armorFinish;
            internal AudioClip cannon, repeater, stride, impact;
            internal Vector3 cameraOffset, velocity, target, attackOrigin, cameraVelocity;
            internal Quaternion cameraRotation;
            internal float lens, yaw, pitch, armor, heat, fuel, nextFire, missileAt, punchAt, height, lift;
            internal float nextAttack, strikeAt, exposedUntil, recoil, shock, nextStep, gait, attackTime, ramRemaining;
            internal int attack, phase, sequence, shots;
            internal bool mounted, chase, overheated, weaponView, boosted;
            internal string warning;
            internal LineRenderer sight, impactRing;
            internal Transform[] rockets = new Transform[3];
            internal float rocketAge;
            internal Transform rocketTarget;
            internal float retryHeld;
            internal readonly RaycastHit[] cameraHits = new RaycastHit[24];
        }

        FreightDuel duel;
        internal bool HandlesMechCombat(MoonHostile target) => duel != null && target == breacher;
        public static bool PilotingMech => current && current.duel != null && current.duel.mounted;

        internal bool TargetWalker(out Transform hull)
        {
            hull=duel != null && duel.mounted ? duel.walker : null;
            return hull;
        }

        internal void HitWalkerFromEscort(Vector3 point)
        {
            if (duel == null || !duel.mounted) return;
            FAHProceduralCombatFX.EmitSparks(point,Vector3.up,Color.yellow,9,4f);
            DamageArmor(7f);
        }

        void PrepareDuel()
        {
            duel = new FreightDuel();
            var d = duel;
            var kit = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            d.walker = DisplayModel(kit ? kit.MarsMech : null, "M-12 · freight walker",new Vector3(0,0,-15),3.85f).transform;
            d.hatch = new GameObject("Board freight walker").transform;
            d.hatch.SetParent(d.walker,false);
            d.hatch.localPosition = new Vector3(0,1.2f,-1.7f);
            d.cannon = Resources.Load<AudioClip>("LunarMech/Cannon");
            d.repeater = Resources.Load<AudioClip>("LunarMech/Repeater");
            d.stride = Resources.Load<AudioClip>("LunarMech/Stride");
            d.impact = Resources.Load<AudioClip>("FAHSoundFX/impact");
            d.audio = MechAudio(d.walker);
            d.enemyAudio = MechAudio(breacher.transform);
            d.drive=MechAudio(d.walker);
            d.drive.clip=Resources.Load<AudioClip>("FAHSoundFX/engine");
            d.drive.loop=true;
            d.drive.spatialBlend=.25f;
            d.drive.volume=0;
            d.warningAudio=MechAudio(d.walker);
            d.warningAudio.spatialBlend=0;
            d.lockCue=Resources.Load<AudioClip>("FAHSoundFX/menu");
            d.ventCue=Resources.Load<AudioClip>("FAHSoundFX/close");
            d.armor = 360f;
            d.fuel = 100f;
            d.phase = 1;
            BuildWalkerVisuals();
            input.RegisterContextInteraction(d.walker,d.hatch,"Board freight walker",5.5f,150,
                () => duel==d && !d.mounted && !breachPending && !modal && sceneShot==SceneShot.None && !player.IsDead,
                BoardWalker,requiresFocus:false,useOnPress:true);
            breacher.GetComponent<Health>().Invincible=true;
        }

        static AudioSource MechAudio(Transform root)
        {
            var source=root.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=.8f;
            source.minDistance=5;
            source.maxDistance=42;
            source.dopplerLevel=0;
            return source;
        }

        void BoardWalker()
        {
            var d=duel;
            if (d==null || d.mounted || player.IsDead || !player.enabled || breachPending || sceneShot!=SceneShot.None) return;
            var view=player.PlayerCamera;
            d.motor=player.GetComponent<CharacterController>();
            d.guns=player.GetComponent<PlayerWeaponsManager>();
            if (!d.motor || !d.motor.enabled || !d.guns || !view || !d.guns.enabled) return;
            player.GetComponent<InvasionTacticalCamera>()?.Suspend();
            d.cameraOffset=view.transform.localPosition;
            d.cameraRotation=view.transform.localRotation;
            d.lens=view.fieldOfView;
            d.weaponView=d.guns.WeaponCamera && d.guns.WeaponCamera.enabled;
            if (d.guns.WeaponCamera) d.guns.WeaponCamera.enabled=false;
            d.hud=GameObject.Find("GameHUD");
            if (d.hud) d.hud.SetActive(false);
            d.shield=player.GetComponent<MainHubPlayerShield>();
            if (d.shield)
            {
                d.shieldHud=d.shield.ShowStatusHUD;
                d.shield.ShowStatusHUD=false;
            }
            d.mounted=true;
            subtitleUntil=0;
            StopNarration();
            if (d.drive.clip) d.drive.Play();
            player.enabled=d.guns.enabled=d.motor.enabled=false;
            input.SetMountedControl(this,GameplayControlContext.GroundVehicle);
            player.CharacterVelocity=Vector3.zero;
            player.transform.position=d.walker.position;
            d.nextAttack=Time.time+1.6f;
            d.phase=1;
            d.exposedUntil=Time.time+1.25f;
            d.yaw=d.walker.eulerAngles.y;
            d.pitch=Quaternion.LookRotation(d.core.position-d.walker.position-Vector3.up*2.65f).eulerAngles.x;
            d.walker.gameObject.SetActive(true);
            SetWalkerView(false);
            d.warning="Target the illuminated core";
            d.attackTime=Time.time+1.8f;
            UpdateMechCamera(true);
        }

        void EndDuel()
        {
            var d=duel;
            if (d==null) return;
            duel=null;
            if (d.sight) d.sight.enabled=false;
            if (d.impactRing) d.impactRing.enabled=false;
            if (d.cockpit) Destroy(d.cockpit.gameObject);
            foreach (var rocket in d.rockets) if (rocket) Destroy(rocket.gameObject);
            if (d.walker) d.walker.gameObject.SetActive(false);
            if (!d.mounted || !player) return;
            input.ClearMountedControl(this);
            var view=player.PlayerCamera;
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(d.cameraOffset,d.cameraRotation);
                view.fieldOfView=d.lens;
            }
            if (d.hud) d.hud.SetActive(true);
            if (d.shield) d.shield.ShowStatusHUD=d.shieldHud;
            if (d.guns)
            {
                d.guns.enabled=true;
                if (d.guns.WeaponCamera) d.guns.WeaponCamera.enabled=d.weaponView;
            }
            player.transform.SetPositionAndRotation(LunarOrigin+new Vector3(0,.14f,-15),Quaternion.identity);
            player.enabled=true;
            if (d.motor) d.motor.enabled=true;
            player.ResetEarthGrounding();
            if (d.audio) d.audio.Stop();
            if (d.enemyAudio) d.enemyAudio.Stop();
            if (d.drive) d.drive.Stop();
            if (d.warningAudio) d.warningAudio.Stop();
        }

        void TickDuel()
        {
            var d=duel;
            if (player.IsDead || !breacher || !breacher.Alive) { EndDuel(); return; }
            var keys=Keyboard.current;
            var pad=Gamepad.current;
            if (!d.mounted)
            {
                if (breacher && breacher.Alive) breacher.GetComponent<Health>().Invincible=true;
                if (Vector3.Distance(player.transform.position,d.hatch.position)<5.5f &&
                    (keys?.eKey.wasPressedThisFrame==true || pad?.buttonWest.wasPressedThisFrame==true))
                    BoardWalker();
                return;
            }
            d.retryHeld = keys?.escapeKey.isPressed==true || pad?.buttonEast.isPressed==true ?
                d.retryHeld+Time.unscaledDeltaTime : 0f;
            if (d.retryHeld >= 1.1f)
            {
                RetryDuel();
                return;
            }
            if (keys?.vKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true)
                SetWalkerView(!d.chase);
            float dt=Mathf.Min(.06f,Time.deltaTime);
            var look=input.GetLookInput();
            d.yaw+=look.x;
            d.pitch=Mathf.Clamp(d.pitch-look.y,-24f,33f);
            var move=input.GetMoveInput();
            bool boost=input.GetSprintInputHeld() || pad?.leftStickButton.isPressed==true;
            bool hop=input.GetJumpInputDown() || pad?.buttonSouth.wasPressedThisFrame==true;
            MoveWalker(move,boost,hop,dt);
            float gain=narration!=null ? .55f : 1f;
            d.drive.volume=Mathf.MoveTowards(d.drive.volume,gain*(d.boosted ? .32f : .07f+.012f*d.velocity.magnitude),dt*.9f);
            d.drive.pitch=Mathf.MoveTowards(d.drive.pitch,d.boosted ? 1.45f : .68f+.045f*d.velocity.magnitude,dt*1.8f);
            d.audio.volume=d.enemyAudio.volume=gain;
            UpdateMechCamera(false);
            if (input.GetFireInputHeld() || pad?.rightTrigger.isPressed==true) FireRepeater();
            if (duel==null) return;
            if (keys?.qKey.wasPressedThisFrame==true || pad?.leftShoulder.wasPressedThisFrame==true) LaunchRockets();
            if (keys?.fKey.wasPressedThisFrame==true || pad?.rightShoulder.wasPressedThisFrame==true) Strike();
            if (duel==null) return;
            TickRockets(dt);
            if (duel==null) return;
            TickSecurityMech(dt);
            if (duel!=null && d.armor<=0) RetryDuel();
        }

        void RetryDuel()
        {
            EndDuel();
            Enter(Phase.Mech);
        }

        void MoveWalker(Vector3 inputMove,bool boost,bool hop,float dt)
        {
            var d=duel;
            var facing=Quaternion.Euler(0,d.yaw,0);
            d.boosted=boost && d.fuel>2f && inputMove.sqrMagnitude>.04f;
            float pace=d.boosted ? 11.5f : 5.2f;
            var desired=facing*inputMove*pace;
            d.velocity=Vector3.MoveTowards(d.velocity,desired,dt*(d.boosted ? 27f : 17f));
            d.fuel=Mathf.Clamp(d.fuel+dt*(d.boosted ? -32f : 16f),0,100);
            if (hop && d.height<=.01f && d.fuel>=25f)
            {
                d.lift=4.4f;
                d.fuel-=25;
            }
            float previousHeight=d.height;
            d.lift-=dt*10.5f;
            d.height=Mathf.Clamp(d.height+d.lift*dt,0,1.15f);
            if (d.height<=0)
            {
                if (previousHeight>0)
                {
                    d.shock=.12f;
                    if (d.stride) d.audio.PlayOneShot(d.stride,.82f);
                    FAHProceduralCombatFX.EmitSparks(d.walker.position+Vector3.up*.12f,Vector3.back,Color.yellow,9,3f);
                }
                d.lift=0;
            }
            var from=d.walker.localPosition;
            var delta=d.velocity*dt;
            var next=from+delta;
            next.x=Mathf.Clamp(next.x,-13.7f,13.7f);
            next.z=Mathf.Clamp(next.z,-23f,23f);
            next.y=d.height;
            if (CanOccupy(next,1.15f))
                d.walker.localPosition=next;
            else
            {
                var slide=new Vector3(next.x,next.y,from.z);
                if (CanOccupy(slide,1.15f)) d.walker.localPosition=slide;
                else if (CanOccupy(new Vector3(from.x,next.y,next.z),1.15f))
                    d.walker.localPosition=new Vector3(from.x,next.y,next.z);
                else d.velocity=Vector3.zero;
            }
            d.walker.rotation=Quaternion.RotateTowards(d.walker.rotation,facing,dt*230f);
            player.transform.position=d.walker.position;
            d.gait+=dt*d.velocity.magnitude*2.7f;
            PoseWalker(dt);
        }

        bool CanOccupy(Vector3 local,float radius,bool enemy=false)
        {
            var point=LunarOrigin+local;
            var opposite=enemy ? duel.walker : breacher.transform;
            if (Vector3.ProjectOnPlane(point-opposite.position,Vector3.up).sqrMagnitude<3.6f*3.6f)
                return false;
            int count=Physics.OverlapCapsuleNonAlloc(point+Vector3.up*1.25f,point+Vector3.up*2.65f,
                radius,mechObstacles,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
            {
                var hit=mechObstacles[i];
                if (!hit || hit.transform.IsChildOf(player.transform)) continue;
                if (enemy && hit.transform.IsChildOf(breacher.transform)) continue;
                if (!enemy && hit.transform.IsChildOf(duel.walker)) continue;
                if (hit.GetComponentInParent<MoonHostile>() && !hit.transform.IsChildOf(breacher.transform)) continue;
                if (hit.transform.IsChildOf(district)) return false;
            }
            return true;
        }

        readonly Collider[] mechObstacles=new Collider[32];
    }
}
