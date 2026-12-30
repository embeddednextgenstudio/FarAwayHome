using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    public sealed partial class TitleAssault
    {
        const float DeckHeight=.032f;
        const int Capacity=3800;
        readonly List<Transform> waterPipes=new();
        readonly List<Leak> leaks=new();
        readonly List<Drop> drops=new(Capacity);
        readonly List<Vector3> waterVertices=new(Capacity*4);
        readonly List<Color> waterColors=new(Capacity*4);
        readonly List<Vector2> waterUV=new(Capacity*4);
        readonly List<int> waterIndices=new(Capacity*6);
        readonly Vector4[] pools=new Vector4[4];
        readonly System.Random waterRandom=new(771);
        Mesh sprayMesh;
        Renderer wetDeck;
        Material wetMetal, waterMist;
        Camera mirror;
        RenderTexture reflected;
        float waterClock;
        int wetRunners, floorImpacts;
        public int HeadContacts { get; private set; }
        public int ShoulderContacts { get; private set; }

        public int RupturedPipes => leaks.Count;
        public int WetRunners => wetRunners;
        public int FloorImpacts => floorImpacts;
        public int WaterDrops => drops.Count;

        sealed class Leak
        {
            public Vector3 outlet;
            public Transform hole;
            public float began, pending;
            public Transform vapor, groundMist;
        }

        struct Drop
        {
            public Vector3 position, velocity;
            public float size, age;
            public bool splash;
        }

        float RainRange(float lo,float hi) => Mathf.Lerp(lo,hi,(float)waterRandom.NextDouble());

        void SetupWater()
        {
            var stream=Node(corridor,"Pipe spray");
            sprayMesh=new Mesh {name="Pressurized water and splash ribbons",indexFormat=IndexFormat.UInt32};
            sprayMesh.MarkDynamic();
            stream.gameObject.AddComponent<MeshFilter>().sharedMesh=sprayMesh;
            var droplets=new Material(Resources.Load<Shader>("IntroMenu/WaterSpray"));
            paint.Add(droplets);
            stream.gameObject.AddComponent<MeshRenderer>().sharedMaterial=droplets;
            waterMist=new Material(mist){color=new Color(.32f,.89f,1f,.14f)};
            paint.Add(waterMist);
            wetMetal=new Material(Resources.Load<Shader>("IntroMenu/WetDeck"));
            paint.Add(wetMetal);
            wetDeck=Shape(corridor,new Vector3(0,DeckHeight,7),new Vector3(3.76f,24f,1),wetMetal,PrimitiveType.Quad).GetComponent<Renderer>();
            wetDeck.transform.localRotation=Quaternion.Euler(90,0,0);
            wetDeck.enabled=false;
            mirror=Node(transform,"Wet deck reflection").gameObject.AddComponent<Camera>();
            mirror.enabled=false;
            mirror.cullingMask=1<<Layer;
            mirror.clearFlags=CameraClearFlags.SolidColor;
            mirror.backgroundColor=lens.backgroundColor;
            mirror.nearClipPlane=.04f;
            mirror.farClipPlane=65;
            reflected=new RenderTexture(640,360,16){name="Corridor reflection"};
            wetMetal.SetTexture("_Reflection",reflected);
        }

        void CheckPipeImpact(Round round,float fraction)
        {
            var point=Vector3.Lerp(round.start,round.end,fraction);
            foreach(var pipe in waterPipes)
            {
                var local=pipe.InverseTransformPoint(point);
                if(Mathf.Abs(local.y)>1 || local.x*local.x+local.z*local.z>.25f) continue;
                round.hitPipe=true;
                round.end=point;
                AddLeak(point,Elapsed);
                break;
            }
        }

        void AddLeak(Vector3 point,float time)
        {
                var leak=new Leak {outlet=point,began=time};
                var hole=Shape(corridor,point,new Vector3(.085f,.115f,.135f),black,PrimitiveType.Sphere);
                hole.name="Punctured pipe";
                leak.hole=hole;
                leak.vapor=Shape(corridor,point,Vector3.one,waterMist,PrimitiveType.Quad);
                leak.vapor.name="Water mist";
                leak.groundMist=Shape(corridor,point,Vector3.one,waterMist,PrimitiveType.Quad);
                leak.groundMist.name="Deck mist";
                leaks.Add(leak);
                if(leaks.Count==1) waterClock=time;
        }

        void Emit(Leak leak,float step)
        {
            float side=Mathf.Sign(leak.outlet.x);
            leak.pending+=step*430f;
            while(leak.pending>=1)
            {
                leak.pending--;
                if(drops.Count>=Capacity) break;
                float pressure=RainRange(2.4f,5.6f);
                float rise=RainRange(.4f,2.4f);
                if(waterRandom.NextDouble()<.35)
                {
                    pressure=RainRange(3.25f,3.8f);
                    rise=RainRange(1.25f,1.9f);
                }
                drops.Add(new Drop {
                    position=leak.outlet+new Vector3(0,RainRange(-.022f,.022f),RainRange(-.036f,.036f)),
                    velocity=new Vector3(-side*pressure,rise,RainRange(-1.85f,1.85f)),
                    size=RainRange(.002f,.008f)
                });
            }
        }

        static bool Touches(Vector3 point,Vector3 a,Vector3 b,float radius)
        {
            var arm=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(point-a,arm)/Mathf.Max(.0001f,arm.sqrMagnitude));
            return (point-a-arm*t).sqrMagnitude<radius*radius;
        }

        int Contact(Vector3 point)
        {
            for(int i=0;i<2;i++)
            {
                var actor=cast[i];
                if(!actor.head || Mathf.Abs(actor.root.position.z-point.z)>.72f) continue;
                var head=actor.head.position+Vector3.up*.085f;
                var shoulders=actor.chest.position;
                if((point-head).sqrMagnitude<.13f*.13f)
                {
                    HeadContacts|=1<<i;
                    return i;
                }
                if(Touches(point,actor.arm.position,actor.balance.Upper.Bone.position,.115f))
                {
                    ShoulderContacts|=1<<i;
                    return i;
                }
                if(Touches(point,shoulders,actor.root.position+Vector3.up*.91f,.19f) ||
                    Touches(point,actor.arm.position,actor.hand.position,.078f) ||
                    Touches(point,actor.balance.Upper.Bone.position,actor.balance.End.Bone.position,.08f))
                    return i;
            }
            return -1;
        }

        void Splash(Vector3 point,int body)
        {
            if(body>=0) wetRunners|=1<<body;
            else floorImpacts++;
            if(drops.Count>Capacity-5 || (body<0 && waterRandom.NextDouble()>.32)) return;
            for(int j=0;j<4;j++)
            {
                float angle=RainRange(0,Mathf.PI*2);
                float speed=RainRange(.5f,1.85f);
                drops.Add(new Drop {
                    position=point,
                    velocity=new Vector3(Mathf.Cos(angle)*speed,RainRange(.7f,2.5f),Mathf.Sin(angle)*speed),
                    size=RainRange(.003f,.009f),splash=true
                });
            }
        }

        void StepWater(float step)
        {
            foreach(var leak in leaks) Emit(leak,step);
            for(int i=drops.Count-1;i>=0;i--)
            {
                var drop=drops[i];
                drop.age+=step;
                drop.velocity+=Physics.gravity*step;
                drop.position+=drop.velocity*step;
                var point=drop.position;
                int body=drop.splash ? -1 : Contact(point);
                if(point.y<=DeckHeight || body>=0 || drop.age>1.8f || (drop.splash && drop.age>.32f))
                {
                    drops[i]=drops[drops.Count-1];
                    drops.RemoveAt(drops.Count-1);
                    if(!drop.splash && (body>=0 || point.y<=DeckHeight))
                    {
                        if(body<0) point.y=DeckHeight;
                        Splash(point,body);
                    }
                }
                else drops[i]=drop;
            }
        }

        void Ribbon(Vector3 a,Vector3 b,float width,Color color)
        {
            float distance=(lens.transform.position-a).magnitude;
            color.a*=Mathf.SmoothStep(0,1,(distance-.16f)/.92f);
            var side=Vector3.Cross(b-a,lens.transform.position-a).normalized*width*Mathf.Clamp(distance*.68f,.18f,1);
            int k=waterVertices.Count;
            waterVertices.Add(a-side);
            waterVertices.Add(a+side);
            waterVertices.Add(b-side);
            waterVertices.Add(b+side);
            waterUV.Add(Vector2.zero);
            waterUV.Add(Vector2.right);
            waterUV.Add(Vector2.up);
            waterUV.Add(Vector2.one);
            for(int i=0;i<4;i++) waterColors.Add(color);
            waterIndices.Add(k); waterIndices.Add(k+1); waterIndices.Add(k+2);
            waterIndices.Add(k+2); waterIndices.Add(k+1); waterIndices.Add(k+3);
        }

        void RenderWater(float time)
        {
            waterVertices.Clear();
            waterColors.Clear();
            waterUV.Clear();
            waterIndices.Clear();
            for(int i=0;i<leaks.Count;i++)
            {
                var leak=leaks[i];
                float age=time-leak.began;
                var outlet=leak.outlet;
                float sign=Mathf.Sign(outlet.x);
                leak.vapor.position=outlet+new Vector3(-sign*.46f,-.2f,0);
                leak.vapor.rotation=lens.transform.rotation;
                leak.vapor.localScale=Vector3.one*(1.3f+.13f*Mathf.Sin(time*4+i));
                leak.groundMist.position=new Vector3(-sign*.32f,.16f,outlet.z);
                leak.groundMist.rotation=lens.transform.rotation;
                leak.groundMist.localScale=new Vector3(2.8f,.55f,1)*Mathf.Clamp01(age-.66f);
                pools[i]=new Vector4(-sign*.28f,outlet.z,Mathf.Clamp01(age*.33f),age);
                for(int j=0;j<4;j++)
                {
                    var v=new Vector3(-sign*(3.25f+j*.14f),1.25f+j*.17f,(j-1.5f)*.24f);
                    var last=outlet;
                    for(int k=1;k<=12;k++)
                    {
                        float t=Mathf.Min(age,k*.044f);
                        var next=outlet+v*t+Physics.gravity*(.5f*t*t);
                        Ribbon(last,next,.034f*(1-k/14f),new Color(.44f,.98f,.95f,.54f));
                        last=next;
                        if(t>=age) break;
                    }
                }
            }
            foreach(var drop in drops)
            {
                var point=drop.position;
                float streak=drop.splash?.021f:.044f;
                var tail=point-drop.velocity*Mathf.Min(drop.age,streak);
                Ribbon(tail,point,drop.size,drop.splash ? new Color(.88f,1,1,.95f) : new Color(.56f,.95f,1f,.83f));
            }
            sprayMesh.Clear(false);
            sprayMesh.SetVertices(waterVertices);
            sprayMesh.SetColors(waterColors);
            sprayMesh.SetUVs(0,waterUV);
            sprayMesh.SetTriangles(waterIndices,0);
            wetMetal.SetVectorArray("_Pools",pools);
            wetMetal.SetFloat("_Spread",Mathf.Clamp01((time-leaks[0].began)/9));
        }

        void UpdateWater(float time)
        {
            if(leaks.Count==0) return;
            while(waterClock+1f/90f<=time)
            {
                StepWater(1f/90f);
                waterClock+=1f/90f;
            }
            RenderWater(time);
            ReflectDeck();
        }

        void ReflectDeck()
        {
            var position=lens.transform.position;
            position.y=2*DeckHeight-position.y;
            mirror.transform.SetPositionAndRotation(position,Quaternion.LookRotation(
                Vector3.Reflect(lens.transform.forward,Vector3.up),-Vector3.Reflect(lens.transform.up,Vector3.up)));
            mirror.fieldOfView=lens.fieldOfView;
            mirror.aspect=lens.aspect;
            mirror.ResetProjectionMatrix();
            var plane=mirror.worldToCameraMatrix.MultiplyPoint(Vector3.up*(DeckHeight+.006f));
            var normal=mirror.worldToCameraMatrix.MultiplyVector(Vector3.up);
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,plane)));
            wetDeck.enabled=false;
            try
            {
                RenderPipeline.SubmitRenderRequest(mirror,new UniversalRenderPipeline.SingleCameraRequest {destination=reflected});
            }
            finally { wetDeck.enabled=true; }
        }

        void PreparePosterWater()
        {
            // The title returns to the flooded corridor after the orbital shot.
            // Rebase the simulation to the title clock, including when the film is skipped.
            drops.Clear();
            waterClock=-1.4f;
            var posterOutlet=new Vector3(-2.08f,2.83f,-1.7f);
            if(leaks.Count==0) AddLeak(posterOutlet,waterClock);
            // Frame the broken pipe above the two silhouettes in the title shot.
            leaks[0].outlet=posterOutlet;
            leaks[0].hole.position=leaks[0].outlet;
            foreach(var leak in leaks)
            {
                leak.began=waterClock;
                leak.pending=0f;
            }
            UpdateWater(0f);
        }

        void ReleaseWater()
        {
            if(sprayMesh) Destroy(sprayMesh);
            if(reflected) Destroy(reflected);
        }
    }
}

