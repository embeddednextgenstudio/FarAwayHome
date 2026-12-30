using UnityEngine;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    public sealed partial class TitleAssault
    {
        readonly List<Transform> steam=new();
        readonly List<Transform> exhaust=new();
        readonly List<Renderer> lamps=new();
        readonly Dictionary<Round, Transform[]> splashes=new();
        Material mist, blood, amber;
        float idleClock;
        readonly List<Renderer> ceilingLights=new();
        readonly LineRenderer[] arcs=new LineRenderer[3];
        Light arcLight;
        Transform arcGlow;
        static readonly Vector3 CableEnd=new(.26f,.068f,-.35f);
        public int Discharges { get; private set; }

        void BuildLiveCable()
        {
            var cable=Node(corridor,"Damaged power cable").gameObject.AddComponent<LineRenderer>();
            cable.sharedMaterial=black;
            cable.useWorldSpace=false;
            cable.widthMultiplier=.053f;
            cable.numCornerVertices=5;
            cable.numCapVertices=3;
            var path=new[]{new Vector3(1.86f,.1f,-2.36f),new Vector3(1.63f,.07f,-1.62f),
                new Vector3(1.11f,.065f,-1.43f),new Vector3(.69f,.065f,-1.09f),
                new Vector3(.81f,.066f,-.79f),new Vector3(.56f,.063f,-.56f),CableEnd};
            cable.positionCount=path.Length;
            cable.SetPositions(path);
            var copper=Paint(new Color(.58f,.26f,.09f));
            copper.SetFloat("_Metallic",.82f);
            var conductor=Shape(corridor,CableEnd,new Vector3(.06f,.065f,.093f),copper);
            conductor.localRotation=Quaternion.Euler(0,-38,0);
            var arcPaint=Paint(new Color(.65f,.91f,1f),true);
            for(int i=0;i<arcs.Length;i++)
            {
                var line=arcs[i]=Node(corridor,"Electrical discharge").gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial=arcPaint;
                line.widthMultiplier=i==0?.016f:.009f;
                line.positionCount=11;
                line.enabled=false;
            }
            arcLight=Lamp(new Color(.24f,.68f,1f),0,LightType.Point);
            arcLight.transform.position=CableEnd+Vector3.up*.12f;
            arcLight.range=1.75f;
            var halo=new Material(Resources.Load<Shader>("IntroMenu/ShotWake")) {color=new Color(.18f,.61f,1f,.42f)};
            paint.Add(halo);
            arcGlow=Shape(corridor,CableEnd,Vector3.one*.36f,halo,PrimitiveType.Quad);
            arcGlow.rotation=lens.transform.rotation;
            pools[0]=new Vector4(.12f,-.35f,.68f,0);
            for(int i=1;i<pools.Length;i++) pools[i]=Vector4.zero;
            wetMetal.SetFloat("_Spread",.22f);
            wetMetal.SetVectorArray("_Pools",pools);
        }

        void AnimateCable(float time)
        {
            float phase=Mathf.Repeat(time+.34f,2.38f);
            bool spark=phase<.13f || phase>.19f && phase<.29f || phase>.46f && phase<.52f;
            if(spark && !arcs[0].enabled) Discharges++;
            arcLight.intensity=spark?2.45f:0;
            arcGlow.gameObject.SetActive(spark);
            for(int i=0;i<arcs.Length;i++)
            {
                var line=arcs[i];
                line.enabled=spark;
                if(!spark) continue;
                var end=CableEnd+new Vector3(-.72f+i*.29f,-.026f,.27f-i*.39f);
                for(int j=0;j<line.positionCount;j++)
                {
                    float u=j/(line.positionCount-1f);
                    var point=Vector3.Lerp(CableEnd,end,u);
                    point.y+=Mathf.Sin(u*Mathf.PI)*(.06f+.055f*Mathf.Sin(65*time+j*4+i));
                    point.z+=Mathf.Sin(u*Mathf.PI)*.07f*Mathf.Cos(j*5+i+time*54);
                    line.SetPosition(j,point);
                }
            }
            for(int i=0;i<ceilingLights.Count;i++)
            {
                var lamp=ceilingLights[i];
                if(lamp.transform.position.z>-.5f) continue;
                lamp.enabled=!(spark && i%3==0);
            }
            pools[0].w=time;
            wetMetal.SetVectorArray("_Pools",pools);
            ReflectDeck();
        }

        void DressCorridor()
        {
            var surface=Resources.Load<PenalColonyCast>("PenalColonyCast");
            steel.SetTexture("_BaseMap",surface.SteelAlbedo);
            steel.SetTexture("_BumpMap",surface.SteelNormal);
            steel.EnableKeyword("_NORMALMAP");
            steel.SetFloat("_BumpScale",.48f);
            steel.SetTextureScale("_BaseMap",Vector2.one*2);
            steel.SetFloat("_Smoothness",.29f);
            var pipe=Paint(new Color(.29f,.25f,.2f));
            pipe.SetFloat("_Metallic",.72f);
            var shader=Resources.Load<Shader>("IntroMenu/Atmosphere");
            mist=new Material(shader){color=new Color(.65f,.82f,.86f,.29f)};
            blood=new Material(shader){color=new Color(.44f,.008f,.016f,.92f)};
            paint.Add(mist);
            paint.Add(blood);
            amber=Paint(new Color(1f,.42f,.09f),true);
            for(int side=-1;side<=1;side+=2)
            {
                for(int row=0;row<2;row++)
                {
                    float y=2.83f+row*.26f;
                    var main=Shape(corridor,new Vector3(side*2.08f,y,10),new Vector3(.19f,15,.19f),pipe,PrimitiveType.Cylinder);
                    main.localRotation=Quaternion.Euler(90,0,0);
                    waterPipes.Add(main);
                    for(int i=0;i<8;i++)
                    {
                        float z=i*4-4;
                        var clamp=Shape(corridor,new Vector3(side*2.08f,y,z),new Vector3(.24f,.055f,.24f),steel,PrimitiveType.Cylinder);
                        clamp.localRotation=main.localRotation;
                        if(row==0)
                        {
                            var lamp=Shape(corridor,new Vector3(side*2.13f,2.52f,z),new Vector3(.08f,.1f,.54f),amber);
                            lamps.Add(lamp.GetComponent<Renderer>());
                        }
                    }
                }
                for(int i=0;i<3;i++)
                {
                    float z=side<0 ? 1+i*6 : 4+i*6;
                    var nozzle=Shape(corridor,new Vector3(side*2.08f,2.61f,z),new Vector3(.12f,.18f,.12f),steel,PrimitiveType.Cylinder);
                    for(int p=0;p<6;p++)
                    {
                        var puff=Shape(nozzle,Vector3.zero,Vector3.one,mist,PrimitiveType.Quad);
                        puff.name="Vent steam";
                        steam.Add(puff);
                    }
                }
            }
        }

        void AnimateDeck(float t)
        {
            for(int i=0;i<lamps.Count;i++)
            {
                float phase=Mathf.Repeat(t+i*.63f,5.1f);
                lamps[i].enabled=phase>.085f && (phase<.22f || phase>.29f);
            }
            for(int i=0;i<steam.Count;i++)
            {
                var puff=steam[i];
                float age=Mathf.Repeat(t*.46f+i*.17f,1);
                var nozzle=puff.parent;
                float side=Mathf.Sign(nozzle.position.x);
                puff.position=nozzle.position+new Vector3(-side*age*.62f,-.2f-age*1.05f,.16f*Mathf.Sin(age*5+i));
                puff.rotation=lens.transform.rotation*Quaternion.Euler(0,0,age*80+i*15);
                float size=.13f+Mathf.Sin(age*Mathf.PI)*.74f;
                puff.localScale=new Vector3(size/.12f,size/.18f,1);
            }
        }

        void FitThrusters(Transform jet,int index)
        {
            var plume=new Material(Resources.Load<Shader>("IntroMenu/ShotWake"));
            plume.color=index%2==0?new Color(.14f,.75f,1f,1):new Color(1f,.22f,.04f,1);
            paint.Add(plume);
            foreach(int side in new[]{-1,1})
            {
                var port=new Vector3(side*.53f,.04f,-2.14f);
                var core=Shape(jet,port,new Vector3(.27f,.27f,.22f),index%2==0?neon:red,PrimitiveType.Sphere);
                core.name="Exhaust core";
                for(int i=0;i<2;i++)
                {
                    var trail=Shape(jet,port-Vector3.forward*1.12f,new Vector3(.56f,2.6f,1),plume,PrimitiveType.Quad);
                    trail.localRotation=Quaternion.Euler(90,0,i*90);
                    exhaust.Add(trail);
                }
            }
        }

        void Impact(Round round,float age)
        {
            if(age<0) return;
            if(!splashes.TryGetValue(round,out var drops))
            {
                drops=new Transform[18];
                for(int i=0;i<drops.Length;i++)
                {
                    drops[i]=Shape(corridor,Vector3.zero,Vector3.one,blood,PrimitiveType.Quad);
                    drops[i].name=i==0?"Deck stain":"Impact droplets";
                }
                splashes.Add(round,drops);
            }
            for(int i=1;i<drops.Length;i++)
            {
                var drop=drops[i];
                drop.position=round.end+new Vector3(Mathf.Sin(i*23)*.78f,.7f*Mathf.Cos(i*9),.48f)*age-Vector3.up*age*age*1.8f;
                drop.rotation=lens.transform.rotation;
                drop.localScale=Vector3.one*(.04f+.03f*Mathf.Sin(i*7));
                drop.gameObject.SetActive(drop.position.y>.03f && age<.87f);
            }
            drops[0].gameObject.SetActive(false);
        }

        void SpreadStain(Actor body,float age)
        {
            var round=rounds[body==cast[2]?3:5];
            if(!splashes.TryGetValue(round,out var drops)) return;
            var stain=drops[0];
            stain.gameObject.SetActive(true);
            var center=body.chest ? body.chest.position : body.root.position;
            stain.position=new Vector3(center.x,.064f,center.z);
            stain.rotation=Quaternion.Euler(90,0,0);
            float spread=Mathf.SmoothStep(0,1,(age-.45f)/2.3f);
            stain.localScale=new Vector3(1.25f,1.75f,1)*spread;
        }

        internal static void FreeArm(Actor actor,float swing,bool standing)
        {
            var shoulder=actor.balance.Upper.Bone.position;
            var right=actor.root.right;
            var forward=actor.root.forward;
            var offset=standing ? -right*.19f-Vector3.up*.51f+forward*(.08f+.026f*swing) :
                -right*.13f-Vector3.up*(.39f-.055f*swing)+forward*(.16f+.15f*swing);
            var wrist=Quaternion.LookRotation((-Vector3.up+forward*(standing?.13f:.65f+.25f*swing)).normalized,forward);
            actor.balance.Reach(shoulder+offset,-right*.46f-forward-Vector3.up*.4f,true,wrist*actor.freeWrist);
        }

        void AnimatePoster()
        {
            idleClock+=Time.unscaledDeltaTime;
            AnimateDeck(idleClock);
            AnimateCable(idleClock);
            for(int i=0;i<2;i++)
            {
                var actor=cast[i];
                if(!actor.head) continue;
                float time=idleClock+i*2.6f;
                float breath=Mathf.Sin(time*1.78f);
                float shift=Mathf.Sin(time*.92f);
                float ready=Mathf.SmoothStep(0,1,Mathf.Clamp01(1.7f-Mathf.Abs(Mathf.Repeat(time+1f,8f)-5f)));
                if(actor.chest)
                    actor.chest.localRotation=actor.chestRest*Quaternion.Euler(breath*1.4f,shift*2.4f,shift*1.7f);
                actor.head.localRotation=actor.headRest*Quaternion.Euler(-breath*1.2f,shift*3.1f,0);
                if(i==0) actor.root.position=actor.anchor;
                var forward=actor.root.forward;
                var right=actor.root.right;
                var low=(right*.36f+forward*.22f-Vector3.up).normalized;
                var high=(right*.24f+forward*.56f-Vector3.up*.56f).normalized;
                var direction=Vector3.Slerp(low,high,ready);
                var target=actor.arm.position+direction*(.55f-.12f*ready);
                actor.firing.Reach(target,right-forward,true,Quaternion.LookRotation(direction,Vector3.Slerp(forward,Vector3.up,ready))*actor.wrist);
                FreeArm(actor,shift,true);
                foreach(var finger in actor.fingers) finger.bone.localRotation=finger.closed;
            }
        }
    }
}

