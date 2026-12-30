using UnityEngine;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        void FireRepeater()
        {
            var d=duel;
            if (d==null || d.overheated || Time.time<d.nextFire) return;
            d.nextFire=Time.time+.135f;
            d.heat=Mathf.Min(100,d.heat+9);
            d.overheated=d.heat>=100;
            if (d.overheated)
            {
                d.ventUntil=Time.time+1.4f;
                if (d.ventCue) d.warningAudio.PlayOneShot(d.ventCue,.45f);
            }
            var muzzle=(++d.shots%2==0 ? d.leftGun : d.rightGun).position;
            d.muzzleLight.transform.position=muzzle;
            d.muzzleLight.intensity=9f;
            var view=player.PlayerCamera.transform;
            Vector3 target=view.position+view.forward*65;
            var toCore=d.core.position-view.position;
            if (Vector3.Angle(view.forward,toCore)<4f &&
                MechRay(view.position,toCore.normalized,toCore.magnitude+.3f,d.walker,out var lockHit) &&
                lockHit.transform.IsChildOf(breacher.transform))
                target=d.core.position;
            else if (MechRay(view.position,view.forward,65,d.walker,out var sightHit))
                target=sightHit.point;
            var ray=target-muzzle;
            if (MechRay(muzzle,ray.normalized,ray.magnitude+.3f,d.walker,out var hit))
            {
                target=hit.point;
                var enemy=hit.collider.GetComponentInParent<MoonHostile>();
                if (enemy && enemy!=breacher)
                {
                    enemy.Hit(32,player.gameObject);
                    d.hitUntil=Time.time+.14f;
                    d.landedHit=true;
                }
                if (enemy==breacher)
                {
                    bool weak=Vector3.Distance(hit.point,d.core.position)<.72f;
                    DamageWalker(weak ? 14f : 5f,weak);
                }
                FAHProceduralCombatFX.EmitSparks(target,hit.normal,new Color(1,.63f,.19f),10,5f);
            }
            HellraizerPulse.DrawArc(muzzle,target);
            FAHProceduralCombatFX.EmitSparks(muzzle,ray.normalized,Color.yellow,7,5f,shortFlash:true);
            if (d.repeater)
            {
                d.audio.pitch=1f+(d.shots%2==0 ? -.035f : .035f);
                d.audio.PlayOneShot(d.repeater,.5f);
            }
            d.recoil=.14f;
        }

        bool MechRay(Vector3 origin,Vector3 direction,float range,Transform source,out RaycastHit result)
        {
            result=default;
            float closest=range;
            var d=duel;
            int count=Physics.RaycastNonAlloc(origin,direction,d.hits,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
            {
                var hit=d.hits[i];
                if (!hit.collider || hit.distance>=closest || hit.transform.IsChildOf(source) || hit.transform.IsChildOf(player.transform)) continue;
                result=hit;
                closest=hit.distance;
            }
            return result.collider;
        }

        void DamageWalker(float damage,bool weak)
        {
            var d=duel;
            if (d==null || !breacher || !breacher.Alive) return;
            bool open=Time.time<d.exposedUntil;
            d.landedHit=open && weak;
            d.hitUntil=Time.time+.15f;
            if (d.landedHit) damage*=1.6f;
            else if (!open)
            {
                damage*=.25f;
                d.shieldUntil=Time.time+.22f;
            }
            var health=breacher.GetComponent<Health>();
            // Let each phase telegraph and execute its first attack before another transition.
            if (d.lastAttackPhase < d.phase)
            {
                float floor = health.MaxHealth * (d.phase == 1 ? .67f : d.phase == 2 ? .34f : .03f);
                damage = Mathf.Min(damage, health.CurrentHealth - floor);
                if (damage <= 0f) return;
            }
            health.Invincible=false;
            breacher.Hit(damage,player.gameObject);
            if (duel!=null) health.Invincible=true;
        }

        void LaunchRockets()
        {
            var d=duel;
            if (d==null || Time.time<d.missileAt) return;
            d.missileAt=Time.time+5.5f;
            d.rocketAge=0;
            d.rocketTarget=d.core;
            for (int i=0;i<d.rockets.Length;i++)
            {
                var rocket=Block("Guided missile",Vector3.zero,new Vector3(.13f,.13f,.54f),amber);
                rocket.GetComponent<Collider>().enabled=false;
                rocket.position=d.walker.TransformPoint(new Vector3((i-1)*.34f,3.55f,-.2f));
                rocket.rotation=d.walker.rotation;
                var trail=rocket.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial=amber;
                trail.time=.18f;
                trail.startWidth=.09f;
                trail.endWidth=.008f;
                trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                d.rockets[i]=rocket;
            }
            d.audio.pitch=.94f;
            if (d.cannon) d.audio.PlayOneShot(d.cannon,.78f);
            d.recoil=.22f;
        }

        void TickRockets(float dt)
        {
            var d=duel;
            d.rocketAge+=dt;
            for (int i=0;i<d.rockets.Length;i++)
            {
                var rocket=d.rockets[i];
                if (!rocket || d.rocketAge<i*.075f) continue;
                var offset=d.rocketTarget.position-rocket.position;
                var direction=(offset.normalized+Vector3.up*Mathf.Max(0,.35f-d.rocketAge)).normalized;
                float step=dt*34f;
                rocket.rotation=Quaternion.LookRotation(direction);
                bool hit=MechRay(rocket.position,direction,step,d.walker,out var contact);
                if (!hit && offset.magnitude>step && d.rocketAge<2.8f)
                {
                    rocket.position+=direction*step;
                    continue;
                }
                Vector3 blast=hit ? contact.point : rocket.position;
                FAHProceduralCombatFX.EmitSparks(blast,Vector3.up,new Color(1,.4f,.1f),32,9f);
                Destroy(rocket.gameObject);
                d.rockets[i]=null;
                if (hit && contact.transform.IsChildOf(breacher.transform))
                {
                    if (d.impact) d.enemyAudio.PlayOneShot(d.impact,.62f);
                    DamageWalker(26,Vector3.Distance(blast,d.core.position)<.8f);
                }
                if (duel==null) return;
            }
        }

        void Strike()
        {
            var d=duel;
            if (d==null || Time.time<d.punchAt) return;
            d.punchAt=Time.time+.85f;
            d.recoil=.22f;
            var origin=d.walker.position+Vector3.up*1.6f;
            var to=breacher.AimPoint-origin;
            if (to.magnitude>5.1f || Vector3.Dot(d.walker.forward,to.normalized)<.48f) return;
            if (MechRay(origin,to.normalized,5.1f,d.walker,out var hit)
                && !hit.transform.IsChildOf(breacher.transform)) return;
            if (d.impact) d.audio.PlayOneShot(d.impact,.88f);
            FAHProceduralCombatFX.EmitSparks(breacher.AimPoint,-to.normalized,Color.yellow,22,6f);
            d.exposedUntil=Time.time+2.6f;
            d.strikeAt=0;
            d.nextAttack=Time.time+2.8f;
            d.sight.enabled=false;
            d.impactRing.enabled=false;
            d.ramRemaining=0;
            DamageWalker(52,true);
        }

        void TickSecurityMech(float dt)
        {
            var d=duel;
            d.heat=Mathf.Max(0,d.heat-dt*(d.overheated ? 37 : 18));
            d.muzzleLight.intensity=Mathf.MoveTowards(d.muzzleLight.intensity,0,dt*110f);
            d.coreLight.intensity=Mathf.MoveTowards(d.coreLight.intensity,Time.time<d.exposedUntil ? 3f : .25f,dt*12f);
            if (d.heat<31) d.overheated=false;
            int phase=breacher.HullRatio>.66f ? 1 : breacher.HullRatio>.33f ? 2 : 3;
            if (phase!=d.phase)
            {
                d.phase=phase;
                d.warning=phase==2 ? "SALVO ONLINE   ·   Watch the floor" : "OVERDRIVE   ·   Expect a charge";
                d.attackTime=Time.time+1.6f;
                if (d.lockCue) d.warningAudio.PlayOneShot(d.lockCue,.45f);
                FAHProceduralCombatFX.EmitSparks(d.core.position,breacher.transform.forward,Color.yellow,24,7f);
            }
            var enemy=breacher.transform;
            var delta=d.walker.position-enemy.position;
            delta.y=0;
            float range=delta.magnitude;
            var forward=delta.normalized;
            if (d.ramRemaining>0)
            {
                float distance=Mathf.Min(d.ramRemaining,dt*14f);
                Vector3 next=enemy.localPosition+enemy.forward*distance;
                d.ramRemaining-=distance;
                if (range<3.6f)
                {
                    DamageArmor(64);
                    d.ramRemaining=0;
                    d.velocity+=enemy.forward*8f;
                }
                else if (CanOccupy(next,1.3f,true)) enemy.localPosition=next;
                else d.ramRemaining=0;
                breacher.StepMech(5f);
                return;
            }
            if (d.strikeAt<=0)
            {
                if (range>.1f) enemy.rotation=Quaternion.RotateTowards(enemy.rotation,Quaternion.LookRotation(forward),dt*95f);
                var side=Vector3.Cross(Vector3.up,forward);
                Vector3 step=forward*(range>8f ? 1f : range<4f ? -.5f : 0f)+side*Mathf.Sin(Time.time*.7f)*.65f;
                Vector3 next=enemy.localPosition+step*dt*(1.5f+d.phase*.65f);
                next.x=Mathf.Clamp(next.x,-12,12);
                next.z=Mathf.Clamp(next.z,-20,20);
                if (CanOccupy(next,1.3f,true)) enemy.localPosition=next;
                breacher.StepMech(step.magnitude*2.7f);
                if (Time.time>=d.nextAttack)
                {
                    d.attack = d.lastAttackPhase < d.phase ? d.phase - 1 :
                        range<5f ? 2 : d.phase==1 ? 0 : d.sequence++%3==0 ? 1 : d.phase==3 ? 2 : 0;
                    d.attackOrigin=enemy.position;
                    d.target=d.walker.position+Vector3.up*1.65f+d.velocity*.18f;
                    d.strikeAt=Time.time+(d.attack==2 ? 1.15f : .92f);
                    d.warning=d.attack==0 ? "CANNON LOCK   ·   Strafe" : d.attack==1 ? "MISSILE SALVO   ·   Boost clear" : "RAM   ·   Dodge sideways";
                    d.sight.enabled=true;
                    if (d.lockCue) d.warningAudio.PlayOneShot(d.lockCue,.54f);
                    d.sight.SetPosition(0,breacher.AimPoint);
                    d.sight.SetPosition(1,d.target);
                    if (d.attack==1)
                    {
                        d.impactRing.enabled=true;
                        for (int i=0;i<36;i++)
                        {
                            float angle=i*Mathf.PI/18f;
                            d.impactRing.SetPosition(i,new Vector3(d.target.x+3.8f*Mathf.Cos(angle),LunarOrigin.y+.06f,d.target.z+3.8f*Mathf.Sin(angle)));
                        }
                    }
                }
            }
            else if (Time.time>=d.strikeAt)
            {
                d.strikeAt=0;
                d.lastAttackPhase=d.phase;
                d.sight.enabled=false;
                d.impactRing.enabled=false;
                d.nextAttack=Time.time+(d.phase==3 ? 1.7f : 2.45f);
                d.exposedUntil=Time.time+1.85f;
                d.warning="CORE EXPOSED";
                d.attackTime=Time.time+1.5f;
                var shot=d.target-breacher.AimPoint;
                bool blocked=MechRay(breacher.AimPoint,shot.normalized,shot.magnitude,enemy,out var wall);
                if (blocked && !wall.transform.IsChildOf(d.walker)) d.target=wall.point;
                if (d.attack==2)
                {
                    var path=Vector3.ProjectOnPlane(d.target-d.attackOrigin,Vector3.up);
                    if (path.sqrMagnitude>.1f) enemy.rotation=Quaternion.LookRotation(path);
                    d.ramRemaining=Mathf.Min(9f,path.magnitude);
                }
                else
                {
                    HellraizerPulse.DrawArc(breacher.AimPoint,d.target);
                    FAHProceduralCombatFX.EmitSparks(d.target,Vector3.up,Color.yellow,d.attack==1 ? 38 : 14,9f);
                    if ((!blocked || wall.transform.IsChildOf(d.walker)) &&
                        Vector3.Distance(d.walker.position+Vector3.up*1.65f,d.target)<(d.attack==1 ? 3.8f : 1.65f))
                        DamageArmor(d.attack==1 ? 48 : 34);
                }
                if (d.cannon) d.enemyAudio.PlayOneShot(d.cannon,.7f);
            }
            d.core.localScale=Vector3.one*(Time.time<d.exposedUntil ? .65f : .34f);
            d.core.GetComponent<Renderer>().sharedMaterial=Time.time<d.exposedUntil ? cyan : amber;
        }

        void DamageArmor(float damage)
        {
            duel.armor=Mathf.Max(0,duel.armor-damage);
            duel.shock=.18f;
            if (duel.impact) duel.audio.PlayOneShot(duel.impact,.8f);
        }
    }
}
