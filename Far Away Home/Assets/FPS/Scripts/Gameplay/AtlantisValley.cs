using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class AtlantisValley : MonoBehaviour
    {
        internal List<Vector3> RidgePath { get; private set; }
        readonly List<Object> owned = new List<Object>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> indices = new List<int>();
        readonly System.Random random = new System.Random(9147);
        Material land;
        MeshCollider modifiedPlateau;
        UnityEngine.Mesh originalPlateau;
        BoxCollider northWall;
        MeshRenderer mesa;
        static readonly Color Soil = new Color(.43f,.22f,.095f);
        static readonly Color Gold = new Color(.51f,.35f,.095f);
        static readonly Color Grass = new Color(.15f,.245f,.07f);
        static readonly Color Stone = new Color(.24f,.125f,.075f);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

        internal static void Build(Transform city)
        {
            var root = new GameObject("Atlantis river valley");
            root.transform.SetParent(city,false);
            root.transform.localScale = Vector3.one/AtlantisCityRuntime.LayoutScale;
            root.AddComponent<AtlantisValley>().Create(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BuildRoute()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Main_Scene" ||
                FreeRoamSession.ShadowsLaunchRequested || GameObject.Find("Atlantis ridge road")) return;
            var root = new GameObject("Atlantis ridge road");
            root.AddComponent<AtlantisValley>().Create(true);
        }

        void Create(bool route)
        {
            var shader = Resources.Load<Shader>("AtlantisValley");
            if (!shader || !shader.isSupported) return;
            land = new Material(shader);
            owned.Add(land);
            mesa = GameObject.Find("Mesa")?.GetComponent<MeshRenderer>();
            if (mesa && mesa.sharedMaterial.HasProperty("_DetailAlbedoMap"))
                land.SetTexture("_Grain",mesa.sharedMaterial.GetTexture("_DetailAlbedoMap"));
            if (route) Road();
            else Valley();
        }

        static float River(float z) => -213f + 32f*Mathf.Sin(z*.016f) + 13f*Mathf.Sin(z*.035f);
        static float Track(float x) => 12f*Mathf.Sin((x+180)*.024f)*Mathf.SmoothStep(0,1,Mathf.Abs(x+180)/50f)
            *Mathf.SmoothStep(0,1,Mathf.Abs(x+138)/55f)*Mathf.SmoothStep(0,1,(x+420)/75f);

        static float Surface(float x,float z)
        {
            float city = Mathf.Max(Mathf.Abs(x)-143,Mathf.Abs(z)-61);
            float slope = Mathf.SmoothStep(0,1,city/85);
            float rough = Mathf.PerlinNoise(x*.009f+11,z*.009f+22);
            float hill = Mathf.PerlinNoise(x*.019f+7,z*.019f+5);
            float rim = Mathf.SmoothStep(0,1,(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))-275)/140);
            float height = -1.05f+slope*(rough*13+hill*5-7)+rim*(25+rough*38);
            float channel = Mathf.Abs(x-River(z)) + Mathf.PerlinNoise(x*.21f,z*.19f)*1.8f;
            height = Mathf.Lerp(-5f,height,Mathf.SmoothStep(0,1,(channel-7)/21));
            if (x < -131)
            {
                float distance = Mathf.Abs(z-Track(x));
                height = Mathf.Lerp(-.04f,height,Mathf.SmoothStep(0,1,(distance-5)/16));
            }
            return height;
        }

        static Color GroundColor(float x,float z,float elevation,float distance)
        {
            float field = Mathf.PerlinNoise(x*.021f+5,z*.021f+8);
            var grass = Color.Lerp(Grass,Gold,Mathf.SmoothStep(0,1,(field-.28f)*2.1f));
            var color = Color.Lerp(Soil,grass,Mathf.SmoothStep(0,1,(distance-4.5f)/4));
            return Color.Lerp(color,Stone,Mathf.SmoothStep(0,1,(elevation-10)/22));
        }

        internal bool PlantGarden(int side)
        {
            if(!land)
            {
                var shader=Resources.Load<Shader>("AtlantisValley");
                if(!shader || !shader.isSupported) return false;
                land=new Material(shader);
                owned.Add(land);
            }
            for(int i=0;i<4;i++)
                Tree(new Vector3(side*Range(4.6f,7),.15f,-6+i*2.7f),Range(3.1f,5.6f));
            for(int i=0;i<480;i++)
            {
                var p=new Vector3(side*Range(2.7f,8),.16f,Range(-7.1f,3.15f));
                Tuft(p,Range(.13f,.46f),i%21==0);
            }
            Batch("Garden grove",land,false);
            return true;
        }

        void Road()
        {
            var plateau=GameObject.Find("East Meridional Plateau")?.GetComponent<MeshCollider>();
            var wall=GameObject.Find("North invisible wall")?.GetComponent<BoxCollider>();
            if(!plateau || !wall) return;
            var waypoints=new[]
            {
                new Vector3(1130,-5.95f,252), new Vector3(1130,0,320),
                new Vector3(1130,0,485), new Vector3(1130,0,665),
                new Vector3(1145,23,770), new Vector3(1245,32,925),
                new Vector3(1420,22,1010), new Vector3(1590,35,1110),
                new Vector3(1730,50,1230), new Vector3(1770,41,1410),
                new Vector3(1890,37,1560), new Vector3(1960,46,1660),
                new Vector3(2000,45.96f,1700), new Vector3(2030,45.96f,1700)
            };
            var path=new List<Vector3>();
            for(int i=0;i<waypoints.Length-1;i++)
            {
                Vector3 a=waypoints[Mathf.Max(0,i-1)], b=waypoints[i];
                Vector3 c=waypoints[i+1], d=waypoints[Mathf.Min(waypoints.Length-1,i+2)];
                int count=Mathf.CeilToInt(Vector3.Distance(b,c)/4);
                for(int k=0;k<count;k++)
                {
                    float t=k/(float)count;
                    var p=.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                    if(p.z<692)
                    {
                        var ray=new Ray(new Vector3(p.x,220,p.z),Vector3.down);
                        if(plateau.Raycast(ray,out var hit,300)) p.y=hit.point.y+.32f;
                        if(p.z<265) p.y=-5.95f+.16f*Mathf.SmoothStep(0,1,(p.z-253)/4);
                    }
                    path.Add(p);
                }
            }
            path.Add(waypoints[waypoints.Length-1]);
            // Filter short undulations and keep the first junction level.
            for(int pass=0;pass<6;pass++)
                for(int i=1;i<path.Count-1;i++)
                {
                    var p=path[i];
                    if(p.z>265) p.y=(path[i-1].y+p.y*2+path[i+1].y)*.25f;
                    path[i]=p;
                }
            // Limit the grade to 13 percent between adjacent stations.
            for(int i=1;i<path.Count;i++)
            {
                var point=path[i];
                float rise=Vector3.ProjectOnPlane(point-path[i-1],Vector3.up).magnitude*.13f;
                point.y=Mathf.Clamp(point.y,path[i-1].y-rise,path[i-1].y+rise);
                path[i]=point;
            }
            RidgePath = path;
            CutPass(plateau,path);
            OpenGate(wall);
            float[] widths={-260,-175,-110,-65,-35,-16,-8,-5,-3,0,3,5,8,16,35,65,110,175,260};
            for(int i=0;i<path.Count;i++)
            {
                var point=path[i];
                var forward=path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(0,i-1)];
                var right=Vector3.Cross(Vector3.up,forward).normalized;
                for(int j=0;j<widths.Length;j++)
                {
                    float w=widths[j]*Mathf.Lerp(.16f,1f,Mathf.SmoothStep(0,1,(point.z-690)/200));
                    // Wide banks use a fixed cross section so tight bends cannot fold the terrain.
                    var bankDirection = new Vector3(.7071068f,0,-.7071068f);
                    float bend = Mathf.SmoothStep(0,1,(Mathf.Abs(w)-12)/65);
                    Vector3 across = Vector3.Lerp(right,bankDirection,bend);
                    float approach = Mathf.SmoothStep(0,1,(point.x-1760)/270);
                    across = Vector3.Lerp(across,Vector3.back,approach);
                    var p=point+across*w;
                    p.x=Mathf.Min(p.x,2030f);
                    float distance=Mathf.Abs(w);
                    float noise=Mathf.PerlinNoise(p.x*.014f,p.z*.014f);
                    float rise=Mathf.SmoothStep(0,1,(distance-5)/65);
                    p.y+=rise*((noise-.45f)*28+Mathf.Max(0,distance-90)*.22f);
                    if(point.z<692 && distance>5)
                    {
                        var ray=new Ray(new Vector3(p.x,220,p.z),Vector3.down);
                        if(plateau.Raycast(ray,out var hit,300)) p.y=Mathf.Lerp(p.y,hit.point.y-.12f,Mathf.SmoothStep(0,1,(distance-5)/22));
                    }
                    if(point.z<690 && distance>22) p.y-=.6f;
                    if(point.x>1970 && distance>5)
                    {
                        var offset=p-AtlantisCityRuntime.Center;
                        float terrain=AtlantisCityRuntime.Center.y+Surface(offset.x,offset.z);
                        p.y=Mathf.Lerp(p.y,terrain,Mathf.SmoothStep(0,1,(point.x-1970)/60));
                    }
                    var color=GroundColor(p.x,p.z,p.y-point.y,distance);
                    if (point.z<695)
                        color=Color.Lerp(color,Soil,Mathf.SmoothStep(0,1,(distance-7)/19));
                    color.a = Mathf.Lerp(.35f,1f,Mathf.SmoothStep(0,1,(distance-3f)/6f));
                    Add(p,color);
                    if(i>0 && j>0) Grid(widths.Length);
                }
            }
            var banks = vertices.ToArray();
            Batch("Ridge road and banks",land,true);
            for (int side = 0; side < 2; side++)
            {
                var edge = new List<Vector3>();
                int column = side == 0 ? 0 : widths.Length - 1;
                for (int i = 0; i < path.Count; i++)
                {
                    if (path[i].z < 685 || path[i].x >= 2030) continue;
                    edge.Add(banks[i * widths.Length + column]);
                }
                if (side == 1) edge.Reverse();
                GuardEdge(edge);
            }
            for(int k=32;k<path.Count-24;k+=48)
            {
                var bank=Vector3.Cross(Vector3.up,path[k+1]-path[k-1]).normalized;
                var point=path[k]+bank*((k/48)%2==0?8:-8);
                if(DesertRatSpawner.Ground(point+Vector3.up*4,9,out var foot))
                    DesertRatSpawner.Habitat(transform,foot,false);
            }
            var road = transform.Find("Ridge road and banks").GetComponent<MeshCollider>();
            var detailRandom = new System.Random(121);
            float Scatter(float a,float b) => Mathf.Lerp(a,b,(float)detailRandom.NextDouble());
            for(int i=6;i<path.Count-6;i++)
            {
                var axis = Vector3.Cross(Vector3.up,path[i+1]-path[i-1]).normalized;
                var along = Vector3.ProjectOnPlane(path[i+1]-path[i-1],Vector3.up).normalized;
                for(int side=-1;side<=1;side+=2)
                {
                    for(int j=0;j<7;j++)
                    {
                        float offset=Scatter(4.6f,11.8f);
                        var at=path[i]+axis*(side*offset)+along*Scatter(-1.9f,1.9f);
                        if(!road.Raycast(new Ray(at+Vector3.up*15,Vector3.down),out var hit,30))continue;
                        var basePoint=hit.point-Vector3.up*.07f;
                        if(j==0 || offset<5.4f)Rock(basePoint,Scatter(.055f,.29f));
                        else Tuft(basePoint,Scatter(.22f,.64f),i%13==0 && j==3);
                    }
                    if(i%11==0)
                    {
                        var at=path[i]+axis*(side*Scatter(12,21));
                        if(road.Raycast(new Ray(at+Vector3.up*25,Vector3.down),out var hit,50))
                        {
                            var basePoint=hit.point-Vector3.up*.25f;
                            Rock(basePoint,Scatter(.8f,2.2f));
                            for(int j=0;j<7;j++)
                                Rock(basePoint+along*Scatter(-1.3f,1.3f)+axis*Scatter(-1.1f,1.1f),Scatter(.25f,.76f));
                        }
                    }
                }
                if(vertices.Count>46000)Batch("Road verge",land,false);
            }
            Batch("Road verge",land,false);
            for(int i=8;i<path.Count-5;i++)
            {
                var p=path[i];
                var right=Vector3.Cross(Vector3.up,path[i+1]-path[i-1]).normalized;
                for(int side=-1;side<=1;side+=2)
                {
                    for(int j=0;j<21;j++)
                    {
                        float w=Range(6,38);
                        Vector3 point=p+right*(w*side);
                        point.y+=Mathf.SmoothStep(0,1,(w-5)/65)*(Mathf.PerlinNoise(point.x*.014f,point.z*.014f)-.45f)*28;
                        if(p.x>1970) continue;
                        if(p.z<700) point.y=RoadsideHeight(point, w, plateau);
                        if(j==0 && i%5==0 && w>9) Tree(point,Range(3,8));
                        else if(j==1 && i%3==0) Rock(point,Range(.35f,1.8f));
                        else Tuft(point,Range(.55f,1.3f),i%7==0);
                    }
                    if(i%14==0)
                    {
                        var post=p+right*side*5.7f;
                        var face=right*.15f;
                        Triangle(post-face,post+face,post+Vector3.up*1.6f,Stone);
                        Triangle(post-face+Vector3.up*1.2f,post+face+Vector3.up*1.2f,post+Vector3.up*1.65f,Gold);
                    }
                }
                if(vertices.Count>48000) Batch("Roadside vegetation",land,false);
            }
            Batch("Roadside vegetation",land,false);
            for (int i=0;i<3;i++)
            {
                int index=path.Count*(i+2)/6;
                var point=path[index];
                var right=Vector3.Cross(Vector3.up,path[index+1]-path[index-1]).normalized;
                var station=point+right*(i==1?-29:29);
                station.y+=Mathf.SmoothStep(0,1,24f/65f)*(Mathf.PerlinNoise(station.x*.014f,station.z*.014f)-.45f)*28;
                var ray = new Ray(station+Vector3.up*40,Vector3.down);
                if(road.Raycast(ray,out var surface,80))station=surface.point;
                Landmark(station,i);
            }
            for(int i=0;i<8;i++)
            {
                int index=path.Count*(i+3)/12;
                var p=path[index];
                var right=Vector3.Cross(Vector3.up,path[index+1]-path[index-1]).normalized;
                Cliff(p+right*(i%2==0?155:-155),Range(.28f,.61f));
            }
        }

        static float RoadsideHeight(Vector3 position,float distance,MeshCollider plateau)
        {
            var ray=new Ray(position+Vector3.up*150,Vector3.down);
            if(!plateau.Raycast(ray,out var hit,300)) return position.y;
            return Mathf.Lerp(position.y,hit.point.y,Mathf.SmoothStep(0,1,(distance-5)/22));
        }

        void Landmark(Vector3 site,int variant)
        {
            var group=new GameObject(variant==0?"Ridge weather station":variant==1?"Solar relay":"River lookout");
            group.transform.SetParent(transform,false);
            group.transform.localPosition=site;
            var metal=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            owned.Add(metal);
            metal.SetColor("_BaseColor",new Color(.14f,.19f,.22f));
            var signal=new Material(metal);
            owned.Add(signal);
            signal.EnableKeyword("_EMISSION");
            signal.SetColor("_EmissionColor",new Color(1.7f,.48f,.05f));
            void Part(string name,Vector3 at,Vector3 size,Material material,float tilt=0)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name=name;
                part.transform.SetParent(group.transform,false);
                part.transform.localPosition=at;
                part.transform.localScale=size;
                part.transform.localRotation=Quaternion.Euler(0,0,tilt);
                part.GetComponent<MeshRenderer>().sharedMaterial=material;
            }
            var finish = Resources.Load<Shader>("LongwaveFittings");
            var body = new Material(finish ? finish : metal.shader);
            owned.Add(body);
            body.SetColor("_BaseColor", new Color(.56f,.54f,.48f));
            if(body.HasProperty("_Grain"))body.SetTexture("_Grain",land.GetTexture("_Grain"));
            void Drum(string label, Vector3 center, float diameter, float height, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                part.name=label;
                part.transform.SetParent(group.transform,false);
                part.transform.localPosition=center;
                part.transform.localScale=new Vector3(diameter,height*.5f,diameter);
                part.GetComponent<MeshRenderer>().sharedMaterial=material;
            }
            Drum("Footing",Vector3.down*.5f,12,2.2f,metal);
            Drum("Habitat",Vector3.up*2.7f,10,5.1f,body);
            Drum("Service collar",Vector3.up*4.75f,10.45f,.46f,metal);
            Drum("Roof rim",Vector3.up*5.36f,11.4f,.55f,metal);
            Drum("Roof",Vector3.up*5.83f,9.7f,.55f,body);
            Drum("Cooling ring",Vector3.up*6.3f,7.8f,.42f,metal);
            Drum("Signal band",Vector3.up*4.95f,10.48f,.08f,signal);
            for(int i=0;i<12;i++)
            {
                var radial=Quaternion.Euler(0,i*30,0)*Vector3.forward;
                var vent=GameObject.CreatePrimitive(PrimitiveType.Cube);
                vent.name="Vent grille";
                vent.transform.SetParent(group.transform,false);
                vent.transform.localPosition=radial*5.04f+Vector3.up*3.86f;
                vent.transform.localRotation=Quaternion.Euler(0,i*30,0);
                vent.transform.localScale=new Vector3(1.7f,.54f,.18f);
                vent.GetComponent<MeshRenderer>().sharedMaterial=metal;
            }
            for(int side=-1;side<=1;side+=2)
            {
                Drum("Storage tank",new Vector3(side*5.65f,1.25f,2.35f),1.85f,2.9f,body);
                Drum("Tank cap",new Vector3(side*5.65f,2.75f,2.35f),1.91f,.18f,metal);
                for(int j=0;j<3;j++)
                    Drum("Tank bands",new Vector3(side*5.65f,.7f+j*.64f,2.35f),1.93f,.1f,metal);
                Part("Utility cabinet",new Vector3(side*3.5f,.77f,-4.65f),new Vector3(1.55f,1.5f,1.25f),metal);
                Part("Cabinet lid",new Vector3(side*3.5f,1.54f,-4.65f),new Vector3(1.64f,.11f,1.31f),body);
            }
            Part("Service entry",new Vector3(0,1.7f,-5.03f),new Vector3(2.65f,3.2f,.38f),metal);
            Part("Door light",new Vector3(0,3.12f,-5.25f),new Vector3(2.4f,.11f,.12f),signal);
            Part("Canopy",new Vector3(0,3.5f,-5.9f),new Vector3(4.4f,.27f,2.1f),body);
            float mast=variant==1?13:24;
            Part("Mast",new Vector3(0,mast*.5f,0),new Vector3(.8f,mast,.8f),metal);
            Part("Navigation light",new Vector3(0,mast,0),new Vector3(1,.7f,1),signal);
            if(variant==1)
            {
                for(int side=-1;side<=1;side+=2)
                    Part("Solar array",new Vector3(side*6,7,0),new Vector3(9,.3f,7),metal,side*18);
            }
            else
            {
                for(int side=-1;side<=1;side+=2)
                    Part("Antenna brace",new Vector3(side*3,mast*.65f,0),new Vector3(.45f,mast*.64f,.45f),metal,side*24);
            }
        }

        void CutPass(MeshCollider plateau,List<Vector3> path)
        {
            modifiedPlateau=plateau;
            originalPlateau=plateau.sharedMesh;
            var mesh=Instantiate(originalPlateau);
            owned.Add(mesh);
            var positions=mesh.vertices;
            for(int i=0;i<positions.Length;i++)
            {
                Vector3 p=plateau.transform.TransformPoint(positions[i]);
                if(p.z<250 || Mathf.Abs(p.x-1130)>35) continue;
                int index=path.FindIndex(v=>v.z>=p.z);
                if(index<1) continue;
                var a=path[index-1];
                var b=path[index];
                float height=Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(a.z,b.z,p.z));
                float amount=1-Mathf.SmoothStep(0,1,(Mathf.Abs(p.x-1130)-12)/22);
                p.y=Mathf.Lerp(p.y,Mathf.Min(p.y,height-.32f),amount);
                positions[i]=plateau.transform.InverseTransformPoint(p);
            }
            mesh.vertices=positions;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            plateau.GetComponent<MeshFilter>().sharedMesh=mesh;
            plateau.sharedMesh=mesh;
        }

        void OpenGate(BoxCollider wall)
        {
            Bounds bounds=wall.bounds;
            northWall=wall;
            wall.enabled=false;
            foreach(float side in new[]{-1f,1f})
            {
                float start=1130+side*35;
                float end=side<0?bounds.min.x:bounds.max.x;
                var part=new GameObject("North boundary");
                part.transform.SetParent(transform,false);
                part.layer=wall.gameObject.layer;
                part.transform.position=new Vector3((start+end)*.5f,bounds.center.y,bounds.center.z);
                part.AddComponent<BoxCollider>().size=new Vector3(Mathf.Abs(end-start),bounds.size.y,bounds.size.z);
            }
        }

        void Valley()
        {
            const int size=280;
            for (int j=0;j<=size;j++)
                for (int i=0;i<=size;i++)
                {
                    float x=(i-size/2)*3f, z=(j-size/2)*3f;
                    float h=Surface(x,z);
                    float track=x < -131 ? Mathf.Abs(z-Track(x)) : 100;
                    Color color=GroundColor(x,z,h,track);
                    if (Mathf.Abs(x-River(z))<22 && track>5) color=Color.Lerp(Soil,Grass,Mathf.SmoothStep(0,1,(h+1.7f)/2.5f));
                    if (Mathf.Abs(x)<110 && Mathf.Abs(z)<60) color=Soil;
                    Add(new Vector3(x,h,z),color);
                    if (i>0 && j>0) Grid(size+1);
                }
            Batch("Rolling grassland",land,true);
            // Leave the western approach open where the road joins the valley.
            var rim = new List<Vector3>();
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i <= size; i++)
                {
                    if (side > 0 && i == 0) continue;
                    float t = i * 3f - 420f;
                    float x = side == 0 ? t : side == 1 ? 420f : side == 2 ? -t : -420f;
                    float z = side == 0 ? -420f : side == 1 ? t : side == 2 ? 420f : -t;
                    if (side == 3 && Mathf.Abs(z) < 258f)
                    {
                        GuardEdge(rim);
                        rim.Clear();
                        continue;
                    }
                    rim.Add(new Vector3(x, Surface(x,z), z));
                }
            }
            GuardEdge(rim);
            var riverShader=Resources.Load<Shader>("AtlantisRiver");
            var water=new Material(riverShader ? riverShader : land.shader);
            owned.Add(water);
            water.SetTexture("_Grain",land.GetTexture("_Grain"));
            // Encode the actual riverbed clearance for shallow water and foam.
            const int strips=24;
            for (int i=0;i<=420;i++)
            {
                float z=i*2f-420;
                for(int j=0;j<=strips;j++)
                {
                    float x=River(z)+(j-strips/2)*2f;
                    float depth=Mathf.Clamp01((-1.7f-Surface(x,z))*.25f);
                    Add(new Vector3(x,-1.7f,z),new Color(depth,0,0));
                    if(i>0 && j>0) Grid(strips+1);
                }
            }
            Batch("River",water,false);
            var river=transform.GetChild(transform.childCount-1).GetComponent<MeshRenderer>();
            river.shadowCastingMode=ShadowCastingMode.Off;
            if (riverShader) river.gameObject.AddComponent<RiverMirror>().Init(water,river);
            for (int i=0;i<32;i++)
            {
                float x=-244+i*2;
                foreach(float side in new[]{-1f,1f})
                {
                    float z=Track(x)+side*5.2f;
                    var post=new Vector3(x,-.05f,z);
                    Triangle(post-Vector3.right*.13f,post+Vector3.right*.13f,post+Vector3.up*1.1f,Stone);
                    Triangle(post+Vector3.up*.83f,post+Vector3.up*1.03f,post+Vector3.right*2+Vector3.up*1.03f,Gold);
                    Triangle(post+Vector3.up*.83f,post+Vector3.right*2+Vector3.up*.83f,post+Vector3.right*2+Vector3.up*1.03f,Gold);
                }
            }
            Batch("River crossing rails",land,false);
            for(int tile=0;tile<64;tile++)
            {
                float west=-385+(tile%8)*96.25f;
                float south=-385+(tile/8)*96.25f;
                for(int i=0;i<180;i++)
                {
                    float x=west+Range(0,96.25f), z=south+Range(0,96.25f);
                    if (Mathf.Abs(x)<145 && Mathf.Abs(z)<65 || Mathf.Abs(x-River(z))<19 ||
                        x < -131 && Mathf.Abs(z-Track(x))<8) continue;
                    float y=Surface(x,z);
                    if (y>27) continue;
                    var point=new Vector3(x,y-.13f,z);
                    if(i%45==0) Tree(point,Range(3.2f,9f));
                    else if(i%17==0) Rock(point,Range(.45f,2.4f));
                    else
                    {
                        float scale=Range(.4f,1.1f);
                        Tuft(point,scale,i%13==0);
                        if(i%4==0)
                        {
                            for(int j=0;j<4;j++)
                            {
                                float px=x+Range(-1.4f,1.4f), pz=z+Range(-1.4f,1.4f);
                                Tuft(new Vector3(px,Surface(px,pz)-.13f,pz),scale*.8f,false);
                            }
                        }
                    }
                    if(vertices.Count>48000) Batch("Meadow and trees",land,false);
                }
                Batch("Meadow and trees",land,false);
            }
            for(int i=0;i<4200;i++)
            {
                float z=Range(-330,330);
                float x=River(z)+(i%2==0?1:-1)*Range(13,38);
                if (Mathf.Abs(z-Track(x))<9) continue;
                float y=Surface(x,z);
                if(y<-1.45f || y>20) continue;
                var point=new Vector3(x,y-.13f,z);
                if(i%13==0) Rock(point,Range(.18f,1.15f));
                else Tuft(point,Range(.36f,.88f),i%9==0);
                if(vertices.Count>48000) Batch("Riverbank plants",land,false);
            }
            Batch("Riverbank plants",land,false);
            // Dense patches along the banks, with gravel exposed at the waterline.
            for(int i=0;i<1100;i++)
            {
                float z=Range(-330,330);
                float sign=i%2==0?1:-1;
                float x=River(z)+sign*Range(15,24);
                if(Mathf.Abs(z-Track(x))<10) continue;
                float h=Surface(x,z);
                if(h< -2.3f || h>8) continue;
                if(i%4==0)
                {
                    for(int j=0;j<7;j++)
                    {
                        float px=x+Range(-1.3f,1.3f), pz=z+Range(-1.7f,1.7f);
                        Rock(new Vector3(px,Surface(px,pz)-.08f,pz),Range(.1f,.65f));
                    }
                }
                else
                {
                    float scale=Range(.4f,.91f);
                    for(int j=0;j<8;j++)
                    {
                        float px=x+Range(-1.6f,1.6f), pz=z+Range(-1.8f,1.8f);
                        float ground=Surface(px,pz);
                        if(ground> -1.65f) Tuft(new Vector3(px,ground-.1f,pz),scale,j==0 && i%5==0);
                    }
                }
                if(vertices.Count>48000) Batch("Riverbank detail",land,false);
            }
            Batch("Riverbank detail",land,false);
            for(int i=0;i<11;i++)
            {
                float angle=i*2*Mathf.PI/11;
                var point=new Vector3(Mathf.Cos(angle)*365,0,Mathf.Sin(angle)*365);
                if(point.x < -275 && Mathf.Abs(point.z)<180) continue;
                Cliff(point,Range(.24f,.58f));
            }
        }

        void Add(Vector3 position,Color color)
        {
            vertices.Add(position);
            colors.Add(color);
        }

        void Grid(int stride)
        {
            int d=vertices.Count-1, c=d-1, b=d-stride, a=b-1;
            indices.Add(a); indices.Add(c); indices.Add(b);
            indices.Add(b); indices.Add(c); indices.Add(d);
        }

        void Triangle(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            indices.Add(vertices.Count);
            indices.Add(vertices.Count+1);
            indices.Add(vertices.Count+2);
            Add(a,color); Add(b,color); Add(c,color);
        }

        void Tuft(Vector3 point,float size,bool flower)
        {
            Color blade=Color.Lerp(Grass,Gold,Range(.1f,.95f));
            for(int i=0;i<9;i++)
            {
                float angle=Range(0,6.28f);
                Vector3 lean=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 side=Vector3.Cross(lean,Vector3.up)*size*Range(.022f,.05f);
                Vector3 origin=point+lean*size*Range(.02f,.27f);
                float height=size*Range(.6f,1.1f);
                Vector3 middle=origin+Vector3.up*height*.56f+lean*size*.09f;
                Vector3 tip=origin+Vector3.up*height+lean*size*Range(.2f,.52f);
                int start=vertices.Count;
                Add(origin-side,blade*.52f);
                Add(origin+side,blade*.52f);
                Add(middle-side*.62f,blade);
                Add(middle+side*.62f,blade);
                var bladeTip = blade*1.35f;
                bladeTip.a=.18f;
                Add(tip,bladeTip);
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                indices.Add(start+2); indices.Add(start+1); indices.Add(start+3);
                indices.Add(start+2); indices.Add(start+3); indices.Add(start+4);
            }
            if(!flower) return;
            Color petal=Range(0,1)<.5f?new Color(.83f,.18f,.39f):new Color(.95f,.71f,.22f);
            for(int i=0;i<3;i++)
            {
                Vector3 stem=point+new Vector3(Range(-.18f,.18f),0,Range(-.18f,.18f))*size;
                Vector3 center=stem+Vector3.up*size*Range(.85f,1.25f);
                Triangle(stem-Vector3.right*.012f,stem+Vector3.right*.012f,center,Grass);
                for(int j=0;j<6;j++)
                {
                    Vector3 direction=Quaternion.Euler(0,j*60,0)*Vector3.right;
                    Vector3 side=Vector3.Cross(direction,Vector3.up);
                    Vector3 end=center+direction*.075f+Vector3.up*.03f;
                    Triangle(center,end-side*.034f,end+side*.034f,petal);
                    Triangle(center,end+side*.034f,end+direction*.04f,petal*.85f);
                }
            }
        }

        void Rock(Vector3 point,float size)
        {
            var shade=Color.Lerp(Stone,Soil,Range(.1f,.65f));
            float stretch=Range(.6f,1.55f);
            float rise=Range(.38f,1.12f);
            float rotation=Range(0,6.28f);
            const int sides=12;
            for(int j=0;j<6;j++)
                for(int i=0;i<sides;i++)
                {
                    float a=i*Mathf.PI*2/sides+rotation;
                    float r=size*(j==5?0:j==0?.64f:1f-j*.12f)*Range(.86f,1.15f);
                    float y=(j-.65f)*size*.24f*rise;
                    Vector3 offset=new Vector3(Mathf.Cos(a)*r*stretch,y,Mathf.Sin(a)*r);
                    Add(point+offset,shade*(.67f+j*.094f));
                    if(j>0 && i>0) Grid(sides);
                    if(j>0 && i==sides-1)
                    {
                        int d=vertices.Count-1;
                        indices.Add(d-sides); indices.Add(d); indices.Add(d-2*sides+1);
                        indices.Add(d-2*sides+1); indices.Add(d); indices.Add(d-sides+1);
                    }
                }
        }

        void Branch(Vector3 start,Vector3 end,float radius,float tip,Color bark)
        {
            Vector3 axis=(end-start).normalized;
            Vector3 side=Vector3.Cross(axis,Vector3.forward).normalized;
            Vector3 other=Vector3.Cross(axis,side);
            for(int j=0;j<=1;j++)
                for(int i=0;i<=7;i++)
                {
                    float angle=i*2*Mathf.PI/7;
                    Vector3 offset=side*Mathf.Cos(angle)+other*Mathf.Sin(angle);
                    Add(j==0?start+offset*radius:end+offset*tip,bark);
                    if(j>0 && i>0) Grid(8);
                }
        }

        void Tree(Vector3 point,float height)
        {
            var bark=new Color(.18f,.095f,.052f);
            Vector3 bend=new Vector3(Range(-.14f,.14f),0,Range(-.14f,.14f))*height;
            Vector3 fork=point+Vector3.up*height*.34f+bend*.55f;
            Vector3 trunk=point+Vector3.up*height*.57f+bend;
            Branch(point,fork,height*.052f,height*.033f,bark);
            Branch(fork,trunk,height*.033f,height*.019f,bark);
            float spread=Range(.19f,.42f);
            for(int i=0;i<7;i++)
            {
                Vector3 direction=Quaternion.Euler(0,51*i+Range(-15,15),0)*Vector3.forward;
                var origin=i%2==0?fork:trunk;
                var crown=trunk+direction*height*Range(.12f,spread)+Vector3.up*height*Range(.13f,.39f);
                var elbow=Vector3.Lerp(origin,crown,.52f)+Vector3.up*height*.065f;
                Branch(origin,elbow,height*.021f,height*.012f,bark);
                Branch(elbow,crown,height*.012f,height*.005f,bark);
                for(int k=0;k<42;k++)
                {
                    float angle=k*2.4f;
                    Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    Vector3 leaf=crown+radial*height*Range(.035f,.19f)+Vector3.up*height*Range(-.06f,.08f);
                    Vector3 side=Vector3.Cross(radial,Vector3.up)*height*Range(.035f,.068f);
                    Vector3 tip=leaf+radial*height*.12f+Vector3.up*height*Range(-.085f,.06f);
                    Color color=Color.Lerp(new Color(.045f,.095f,.025f),new Color(.22f,.33f,.08f),Range(0,1));
                    color.a=.05f;
                    Triangle(leaf,Vector3.Lerp(leaf,tip,.45f)-side,Vector3.Lerp(leaf,tip,.45f)+side,color);
                    Triangle(tip,Vector3.Lerp(leaf,tip,.45f)+side,Vector3.Lerp(leaf,tip,.45f)-side,color*1.18f);
                }
            }
        }

        void Cliff(Vector3 point,float size)
        {
            if(!mesa) return;
            var ridge=new GameObject("Sandstone outcrop");
            ridge.transform.SetParent(transform,false);
            ridge.transform.localPosition=point-Vector3.up*size*30;
            ridge.transform.localRotation=Quaternion.Euler(0,Range(0,360),0);
            ridge.transform.localScale=new Vector3(size,size*.85f,size*.65f);
            ridge.AddComponent<MeshFilter>().sharedMesh=mesa.GetComponent<MeshFilter>().sharedMesh;
            ridge.AddComponent<MeshRenderer>().sharedMaterial=mesa.sharedMaterial;
            ridge.AddComponent<MeshCollider>().sharedMesh=ridge.GetComponent<MeshFilter>().sharedMesh;
        }

        void GuardEdge(List<Vector3> edge)
        {
            if (edge.Count < 2) return;
            var barrier = new GameObject("Desert perimeter");
            barrier.transform.SetParent(transform, false);
            var wall = new Mesh { name = "Desert edge collision" };
            owned.Add(wall);
            var points = new Vector3[edge.Count * 2];
            var faces = new int[(edge.Count - 1) * 12];
            for (int i = 0; i < edge.Count; i++)
            {
                points[i * 2] = edge[i] - Vector3.up * 30f;
                points[i * 2 + 1] = edge[i] + Vector3.up * 350f;
                if (i == 0) continue;
                int a = (i - 1) * 2;
                int f = (i - 1) * 12;
                // Both directions must stop a flying player, including at the bends.
                faces[f] = a; faces[f+1] = a+1; faces[f+2] = a+2;
                faces[f+3] = a+2; faces[f+4] = a+1; faces[f+5] = a+3;
                for (int j = 0; j < 6; j++) faces[f+6+j] = faces[f+5-j];
            }
            wall.vertices = points;
            wall.triangles = faces;
            barrier.AddComponent<MeshCollider>().sharedMesh = wall;
        }

        void Batch(string label,Material material,bool collision)
        {
            if(vertices.Count==0) return;
            var mesh=new UnityEngine.Mesh{name=label,indexFormat=IndexFormat.UInt32};
            owned.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            var group=new GameObject(label);
            group.transform.SetParent(transform,false);
            group.AddComponent<MeshFilter>().sharedMesh=mesh;
            group.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collision) group.AddComponent<MeshCollider>().sharedMesh=mesh;
            vertices.Clear(); colors.Clear(); indices.Clear();
        }

        void OnDestroy()
        {
            if(northWall) northWall.enabled=true;
            if(modifiedPlateau && originalPlateau)
            {
                modifiedPlateau.GetComponent<MeshFilter>().sharedMesh=originalPlateau;
                modifiedPlateau.sharedMesh=originalPlateau;
            }
            foreach(var asset in owned) if(asset) Destroy(asset);
        }
    }
}

namespace FarAwayHome.Gameplay
{
    internal sealed class RiverMirror : MonoBehaviour
    {
        Camera mirror;
        RenderTexture image;
        Material water;
        Renderer river;
        float next;
        public void Init(Material m, Renderer r) { water=m; river=r; }

        void LateUpdate()
        {
            if (!river || !water) return;
            var eye=Camera.main;
            if (!eye || !river.isVisible || !FAHQuality.Enabled || FAHQuality.Level<FAHQuality.Tier.High ||
                river.bounds.SqrDistance(eye.transform.position)>14400f || eye.transform.position.y<=river.bounds.center.y+.1f)
            {
                water.SetFloat("_Live",0);
                return;
            }
            if (Time.unscaledTime<next) return;
            next=Time.unscaledTime+.066f;
            if (!mirror)
            {
                mirror=new GameObject("River reflection").AddComponent<Camera>();
                mirror.enabled=false;
                image=new RenderTexture(512,288,16);
                var data=mirror.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderShadows=false;
                data.renderPostProcessing=false;
                data.requiresColorTexture=false;
                data.requiresDepthTexture=false;
            }
            mirror.CopyFrom(eye);
            mirror.enabled=false;
            mirror.targetTexture=image;
            mirror.allowMSAA=false;
            mirror.useOcclusionCulling=false;
            mirror.farClipPlane=Mathf.Min(eye.farClipPlane,220);
            float h=river.bounds.center.y;
            var flip=Matrix4x4.Scale(new Vector3(1,-1,1));
            flip.m13=2*h;
            mirror.transform.position=flip.MultiplyPoint3x4(eye.transform.position);
            mirror.worldToCameraMatrix=eye.worldToCameraMatrix*flip;
            var normal=mirror.worldToCameraMatrix.MultiplyVector(Vector3.up);
            var point=mirror.worldToCameraMatrix.MultiplyPoint3x4(Vector3.up*(h+.04f));
            mirror.ResetProjectionMatrix();
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(point,normal)));
            bool prior=GL.invertCulling;
            try
            {
                river.forceRenderingOff=true;
                GL.invertCulling=!prior;
                mirror.Render();
            }
            finally { GL.invertCulling=prior; river.forceRenderingOff=false; }
            water.SetMatrix("_MirrorVP",GL.GetGPUProjectionMatrix(mirror.projectionMatrix,true)*mirror.worldToCameraMatrix);
            water.SetTexture("_Mirror",image);
            water.SetFloat("_Live",1);
        }

        void OnDisable()
        {
            if(water) water.SetFloat("_Live",0);
            if(mirror) Destroy(mirror.gameObject);
            if(image) Destroy(image);
        }
    }
}
