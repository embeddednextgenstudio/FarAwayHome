using System.Collections;
using System.Collections.Generic;
using FarAwayHome.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    // One mesh per stretch of road. The highway is independent of the street and tunnel meshes.
    internal sealed class FAHMegaHighway : MonoBehaviour
    {
        static readonly Color Asphalt = new(.19f,.22f,.22f);
        static readonly Color Concrete = new(.47f,.46f,.39f);
        static readonly Color Steel = new(.22f,.28f,.27f);
        static readonly Color Amber = new(1f,.49f,.12f);
        static readonly Color White = new(.85f,.86f,.76f);
        readonly List<Mesh> meshes = new();
        readonly List<Route> routes = new();
        readonly Matrix4x4[] traffic = new Matrix4x4[512];
        readonly System.Random random = new(5717);
        Transform viewer;
        FreeRoamSession session;
        GameObject carModel;
        Matrix4x4 carOffset;
        MeridianTrafficCar personalCar;
        FAHHoverbike personalCraft;
        float nextCall;
        Transform ally;
        float nextAlly;
        bool onHighway;
        readonly List<HighwayVehicle> nearby = new();
        readonly Collider[] laneObstacles = new Collider[24];

        static int FleetType(Route route, int slot)
        {
            if (route.closed && slot/6%6==2 && (slot%6==1 || slot%6==4)) return -2;
            if (!route.closed || slot % 3 != 2) return -1;
            int group = slot / 6 % 18;
            return group == 1 ? 3 : group == 4 ? -2 : group == 6 ? 2 : group % 4 == 0 ? 0 : group % 3 == 0 ? 1 : -1;
        }

        float HalfLength(int type) => type < 0 ? 2.3f : fleet[type].bounds.extents.z;

        float LimitTravel(Vector3 point, Quaternion heading, float length, float travel, HighwayVehicle tracked)
        {
            var forward = heading * Vector3.forward;
            var center = point + Vector3.up * .74f + forward * (length + travel * .5f);
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(1.05f,.52f,travel*.5f+.25f),
                laneObstacles, heading, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i=0; i<count; i++)
            {
                var hit = laneObstacles[i];
                if(hit && hit.GetComponentInParent<PoliceResponder>())return 0;
                if (!hit || !hit.attachedRigidbody || tracked != null && hit.attachedRigidbody.transform == tracked.body) continue;
                if (hit.attachedRigidbody.name=="Highway vehicle · collision body" ||
                    hit.GetComponentInParent<VehicleIntegrity>() || hit.GetComponentInParent<MeridianTrafficCar>())
                    return 0f;
            }
            return travel;
        }
        readonly MountedVehicleCrew seatSolver=new();
        MarsUmaStreaming roster;
        float nextTheft;
        Vector3 helixPassage;
        bool hasHelixPassage;
        internal Transform OpeningRider;
        Material surface;
        Material regolith;
        readonly Dictionary<MeshRenderer,Material> originalTerrain=new();
        Material contactMaterial;
        Mesh contactMesh;
        readonly Matrix4x4[] contacts = new Matrix4x4[512];
        int contactCount;
        MeshFilter highRise;
        Material[] highRiseMaterials;
        readonly List<CarPart> parts = new();
        readonly List<Material> trafficPaint = new();
        readonly List<Material> bodyFinishes = new();
        readonly int[] carColors = new int[512];
        const int FleetKinds = 5;
        readonly Mesh[] fleet = new Mesh[FleetKinds*2];
        readonly Matrix4x4[] fleetMatrices = new Matrix4x4[512];
        readonly int[] fleetTypes = new int[512];
        int fleetCount;
        readonly List<Transform> serviceBays = new();
        readonly List<TMPro.TextMeshPro> signals = new();
        Transform activeBay;
        Transform controlledBay;
        readonly List<GameObject> barriers = new();
        float resupplyAt, overrideUntil;
        const int ShieldCost=250;
        readonly Matrix4x4[] partMatrices = new Matrix4x4[512];
        Material thrustMaterial;
        readonly Plane[] frustum = new Plane[6];
        int visible;

        internal static void Install(FreeRoamSession session)
        {
            if (!session.Player || session.GetComponentInChildren<FAHMegaHighway>()) return;
            var root = new GameObject("Mars · intercity expressways");
            root.transform.SetParent(session.transform, false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var highway=root.AddComponent<FAHMegaHighway>();
            highway.session=session;
            highway.viewer=session.Player.transform;
        }

        sealed class Route
        {
            internal readonly List<Vector3> points = new();
            internal readonly List<float> stations = new();
            internal int lanes;
            internal bool feeder, closed;
            internal readonly List<Vector3> junctions = new();
            internal float[] distances;
            internal float[] speeds;
            internal Route[] path;
            internal int[] lane;
            internal float[] nextExit,clearance;
            internal bool[] admitted;
            internal Route source;
            internal readonly List<Route> exits=new();
            internal readonly List<Occupant> traffic=new();
            internal Route destination;
            internal int fromLane,toLane;
            internal float departure,arrival;
            internal bool Ramp => destination!=null;
            internal readonly HashSet<int> tunnel = new();
            internal readonly HashSet<int> removed = new();
            internal int accessDirection;
            internal float Length => stations[stations.Count-1];

            internal void Add(Vector3 point)
            {
                if (points.Count == 0) stations.Add(0f);
                else
                {
                    float distance = Vector3.Distance(points[points.Count-1],point);
                    if (distance < .01f) return;
                    stations.Add(Length + distance);
                }
                points.Add(point);
            }

            internal Vector3 Side(int index)
            {
                int last=points.Count-1;
                int before=closed && index==0 ? last-1 : Mathf.Max(0,index-1);
                int after=closed && index==last ? 1 : Mathf.Min(index+1,last);
                var tangent = points[after] - points[before];
                return Vector3.Cross(Vector3.up,tangent).normalized;
            }
        }

        Route Road(int lanes, bool feeder, params Vector3[] knots)
        {
            var route = new Route { lanes = lanes, feeder = feeder };
            for (int i=0; i<knots.Length-1; i++)
            {
                var a = knots[Mathf.Max(0,i-1)];
                var b = knots[i];
                var c = knots[i+1];
                var d = knots[Mathf.Min(i+2,knots.Length-1)];
                int steps = Mathf.CeilToInt(Vector3.Distance(b,c)/4f);
                for (int j=0; j<steps; j++)
                    route.Add(FAHFuturisticRoad.CatmullRom(a,b,c,d,(float)j/steps));
            }
            route.Add(knots[knots.Length-1]);
            routes.Add(route);
            return route;
        }

        IEnumerator Start()
        {
            surface = Resources.Load<Material>("FAHExpresswaySurface");
            if (!surface || !surface.shader.isSupported) yield break;
            contactMaterial = new Material(surface) { enableInstancing=true, renderQueue=2995 };
            contactMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            contactMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            contactMaterial.SetFloat("_Fleet",2f);
            contactMaterial.SetFloat("_DepthWrite",0f);
            var footprint = new Geometry();
            footprint.Face(new(-1,0,-1),new(-1,0,1),new(1,0,1),new(1,0,-1),Color.black);
            contactMesh = footprint.Finish("Traffic contact shadow");
            meshes.Add(contactMesh);

            var architecture = Resources.Load<GameObject>("WorldAdditions/modern-night-building-game-ready");
            if (architecture)
            {
                var model = architecture.GetComponentInChildren<MeshFilter>();
                if (model && model.sharedMesh && model.TryGetComponent<MeshRenderer>(out var facade))
                {
                    highRise = model;
                    highRiseMaterials = facade.sharedMaterials;
                }
            }
            LoadTraffic();
            if(bodyFinishes.Count>=6)
            {
                var coating=new Material(Shader.Find("Universal Render Pipeline/Lit"))
                    { name="Phoenix GT · patrol navy", enableInstancing=true };
                coating.SetColor("_BaseColor",new Color(.035f,.09f,.18f));
                coating.SetFloat("_Metallic",.08f);
                coating.SetFloat("_Smoothness",.37f);
                coating.SetFloat("_EnvironmentReflections",0f);
                coating.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                patrolPaint=bodyFinishes.Count;
                bodyFinishes.Add(coating);
                trafficPaint.Add(coating);
            }
            thrustMaterial = new Material(surface) { enableInstancing=true };
            thrustMaterial.SetFloat("_Fleet",1f);
            EquipStreetPatrol();
            yield return null;
            var ring=BuildRing();
            foreach (var home in FindObjectsByType<AtlantisFamilyTower>())
                foreach (var facade in home.GetComponentsInChildren<MeshRenderer>())
                    if (facade.bounds.size.y>25f && !facade.GetComponent<Collider>()) towerBounds.Add(facade.bounds);
            foreach(var rock in FindObjectsByType<MeshFilter>())
            {
                if (rock.TryGetComponent<MeshRenderer>(out var ground) && ground.sharedMaterial &&
                    ground.sharedMaterial.name=="Main Scene Regolith" && ground.sharedMaterial.GetTexture("_BaseMap"))
                {
                    if(!regolith)
                    {
                        regolith=new Material(surface);
                        regolith.SetFloat("_Regolith",1f);
                        regolith.SetTexture("_RoadTex",ground.sharedMaterial.GetTexture("_BaseMap"));
                        regolith.SetTexture("_RoadNormal",ground.sharedMaterial.GetTexture("_BumpMap"));
                    }
                    originalTerrain.Add(ground,ground.sharedMaterial);
                    ground.sharedMaterial=regolith;
                }
                if (!rock.name.StartsWith("Mesa") && rock.name!="Sandstone outcrop" &&
                    rock.name!="Mars Hills and Mountain Ring") continue;
                if (!rock.sharedMesh || !rock.sharedMesh.isReadable || rock.sharedMesh.subMeshCount!=1) continue;
                var collider=rock.GetComponent<MeshCollider>();
                if (!collider)
                {
                    collider=rock.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh=rock.sharedMesh;
                    surveyColliders.Add(collider);
                }
                if (collider.sharedMesh==rock.sharedMesh) mountainMeshes.Add(collider,rock.sharedMesh);
            }
            yield return ClearRing(ring);
            CutMountainPassages(ring);
            BuildConnections(ring);
            var cross=BuildCrossway(ring);
            yield return ClearRing(cross);
            BuildInterchange(ring,cross);
            OpenRoadCrossings();
            BuildTowerPassage(ring);
            BuildFleet();
            foreach (var route in routes)
            {
                int lanes=route.lanes*2;
                int count=route.closed ? Mathf.Max(1,Mathf.FloorToInt(route.Length/58f))*lanes : 0;
                route.distances=new float[count];
                route.speeds=new float[count];
                route.path=new Route[count];
                route.lane=new int[count];
                route.nextExit=new float[count];
                route.clearance=new float[count];
                route.admitted=new bool[count];
                for(int i=0;i<count;i++)
                {
                    route.distances[i]=route.Length*(i+.5f)/count;
                    route.path[i]=route;
                    route.lane[i]=(i%lanes<route.lanes ? 1 : -1)*(1+i%route.lanes);
                }
                for (int start=0; start<route.points.Count-1; start+=32)
                {
                    BuildSpan(route,start,Mathf.Min(start+32,route.points.Count-1));
                    yield return null;
                }
            }
            foreach (float x in new[]{270f, 955f, 1450f})
            {
                int index = ring.points.FindIndex(p => p.x >= x);
                if (index < 0) continue;
                var bay = new Geometry();
                bay.Box(new(13f,.1f,0),new(2.4f,.2f,14f),Steel);
                bay.Box(new(13.6f,1f,0),new(.9f,1.8f,1.3f),Concrete);
                bay.Box(new(13.1f,1.4f,0),new(.12f,.4f,.9f),Amber);
                var site = Surface("Expressway · service bay",bay).transform;
                site.SetPositionAndRotation(ring.points[index],Quaternion.LookRotation(Vector3.Cross(ring.Side(index),Vector3.up)));
                serviceBays.Add(site);
                if (carModel && bodyFinishes.Count>0) BuildPatrolPost(site);
                var gate = new Geometry();
                gate.Box(new(6.1f,.65f,0),new(11.9f,1.3f,.35f),Steel);
                gate.Box(new(6.1f,1.1f,-.2f),new(11.9f,.14f,.08f),Color.red);
                for(int stripe=0;stripe<18;stripe++)
                    gate.Box(new(.52f+.65f*stripe,.58f,0),new(.31f,.68f,.39f),stripe%2==0?White:Amber);
                foreach(float beaconX in new[]{.7f,11.4f})
                {
                    gate.Box(new(beaconX,1.56f,0),new(.18f,.6f,.2f),Steel);
                    gate.Box(new(beaconX,1.91f,0),new(.52f,.22f,.28f),beaconX<6?Color.red:Color.blue);
                }
                gate.Box(new(6.1f,1.78f,0),new(7f,1.1f,.3f),Steel);
                var barrier = Surface("Police roadblock",gate);
                CityDistrictAmenities.Label(barrier.transform,"POLICE   STOP",new(6.1f,1.8f,-.2f),4.6f);
                barrier.transform.SetParent(site,false);
                barrier.AddComponent<BoxCollider>().size = new Vector3(11.9f,1.3f,.35f);
                barrier.GetComponent<BoxCollider>().center = new Vector3(6.1f,.65f,0);
                barrier.SetActive(false);
                barriers.Add(barrier);
                CityDistrictAmenities.Label(site,"SERVICE",new(13.6f,2.4f,-.7f),2f);
                site.Find("SERVICE").localRotation=Quaternion.Euler(0,90,0);
                CityDistrictAmenities.Label(site,"OPEN",new(13.6f,1.9f,-.7f),1.6f);
                site.Find("OPEN").localRotation=Quaternion.Euler(0,90,0);
                signals.Add(site.Find("OPEN").GetComponent<TMPro.TextMeshPro>());
            }
            Sign(0, .04f, 1, "GLASS MERIDIAN", "STRAIGHT AHEAD");
            Sign(0, .092f, 1, "ATLANTIS", "FOLLOW EXPRESSWAY");
            Sign(0, .068f, -1, "HELIX CITY", "KEEP RIGHT");
            Sign(0, .12f, -1, "HELIX CITY", "STRAIGHT AHEAD");
            for (int row=0; row<6; row++)
            {
                BuildBlocks(row);
                yield return null;
            }
        }

        // The ring follows the open valley on its return leg. Keep the two ends of the
        // spline identical so the physical deck and traffic do not break at the seam.
        Route BuildRing()
        {
            hasHelixPassage=AtlantisFamilyTower.TryHelixPassage(out helixPassage);
            if (!hasHelixPassage) helixPassage=new Vector3(0,55,-72);
            var knots = new Vector3[]
            {
                helixPassage, helixPassage+Vector3.right*55f, helixPassage+Vector3.right*110f,
                new(210,55,-72), new(520,65,-72), new(795,61,-72),
                new(1050,57,-72), new(1320,62,-72), new(1580,72,30), new(1740,78,420),
                new(1990,95,890), new(2370,115,1370), new(2500,120,1650),
                new(2350,125,1900), new(1760,113,1970), new(1110,92,1770),
                new(560,89,1380), new(55,74,910), new(-215,62,460), new(-235,55,80),
                helixPassage-Vector3.right*110f, helixPassage-Vector3.right*55f
            };
            var route = new Route { lanes=3, closed=true };
            for (int i=0;i<knots.Length;i++)
            {
                var a=knots[(i+knots.Length-1)%knots.Length];
                var b=knots[i];
                var c=knots[(i+1)%knots.Length];
                var d=knots[(i+2)%knots.Length];
                int steps=Mathf.CeilToInt(Vector3.Distance(b,c)/6f);
                for (int j=0;j<steps;j++)
                    route.Add(FAHFuturisticRoad.CatmullRom(a,b,c,d,(float)j/steps));
            }
            route.Add(route.points[0]);
            routes.Add(route);
            return route;
        }

        // Sample the whole width, including the edges of the deck. Carry the required
        // clearance out along the approach so the road does not jump at a roof or ridge.
        IEnumerator ClearRing(Route route)
        {
            var heights=new float[route.points.Count];
            for (int i=0;i<route.points.Count-1;i++)
            {
                var p=route.points[i];
                heights[i]=p.y;
                // The tower roof is above the road. Survey the approaches outside its footprint.
                if (!InHelixPassage(p,24f) && GroundHeight(p,route.Side(i),route==routes[0] ? 13.5f : 12.9f,out float floor))
                    heights[i]=Mathf.Max(p.y,floor+9f);
                if (i%64==63) yield return null;
            }
            int count=route.points.Count-1;
            for (int pass=0;pass<2;pass++)
            {
                for (int i=0;i<count;i++)
                {
                    int next=(i+1)%count;
                    float rise=Vector3.Distance(route.points[i],route.points[next])*.12f;
                    heights[next]=Mathf.Max(heights[next],heights[i]-rise);
                }
                for (int i=count-1;i>=0;i--)
                {
                    int next=(i+1)%count;
                    float rise=Vector3.Distance(route.points[i],route.points[next])*.12f;
                    heights[i]=Mathf.Max(heights[i],heights[next]-rise);
                }
            }
            // The passage is a fixed elevation. Work outward from both portals before
            // building the mesh so a distant mountain cannot lift the adjacent span.
            if (hasHelixPassage && route==routes[0])
            {
                LimitHelixApproach(route,heights,1);
                LimitHelixApproach(route,heights,-1);
            }
            heights[count]=heights[0];
            for (int i=0;i<route.points.Count;i++)
            {
                var p=route.points[i];
                p.y=heights[i];
                route.points[i]=p;
                if (i>0) route.stations[i]=route.stations[i-1]+Vector3.Distance(p,route.points[i-1]);
            }
        }

        // Keep the road inside the ridge only where the terrain mesh can be opened.
        // The enclosing walls and ceiling follow the same cross sections as the deck.
        readonly Dictionary<MeshCollider,Mesh> mountainMeshes=new();
        readonly List<MeshCollider> surveyColliders=new();
        void CutMountainPassages(Route ring)
        {
            var passage=new Geometry();
            var lining=new Geometry();
            for(int i=0;i<ring.points.Count-1;i++)
            {
                var p=ring.points[i];
                if (!CanTunnel(p)) continue;
                foreach(var collider in mountainMeshes.Keys)
                {
                    var bounds=collider.bounds;
                    bounds.Expand(new Vector3(30f,0,30f));
                    if (!bounds.Contains(p)) continue;
                    var ray=new Ray(p+Vector3.up*260f,Vector3.down);
                    if (collider.Raycast(ray,out var rock,264f) && rock.point.y>=p.y-2f)
                        ring.tunnel.Add(i);
                }
            }
            if (ring.tunnel.Count==0) return;
            var openings=new HashSet<int>(ring.tunnel);
            foreach(int i in ring.tunnel)
                for(int j=Mathf.Max(0,i-3);j<=Mathf.Min(i+3,ring.points.Count-2);j++) openings.Add(j);
            foreach(int i in openings)
            {
                ring.tunnel.Add(i);
                var a=ring.points[i];
                var b=ring.points[i+1];
                var sideA=ring.Side(i);
                var sideB=ring.Side(i+1);
                Vector3 A(float x,float y)=>a+sideA*x+Vector3.up*y;
                Vector3 B(float x,float y)=>b+sideB*x+Vector3.up*y;
                passage.Face(A(-14f,10f),B(-14f,10f),B(14f,10f),A(14f,10f),Steel);
                foreach(int side in new[]{-1,1})
                {
                    float edge=side*14f;
                    float inner=edge-side*.24f;
                    lining.Face(A(inner,0),A(inner,10),A(edge,10),A(edge,0),Concrete);
                    lining.Face(A(inner,1),B(inner,1),B(inner,2.1f),A(inner,2.1f),Concrete);
                    if(i%2==0)
                    {
                        float light=side*6.2f;
                        lining.Face(A(light-.3f,9.86f),B(light-.3f,9.86f),B(light+.3f,9.86f),A(light+.3f,9.86f),White);
                    }
                    passage.Face(A(edge,-2f),B(edge,-2f),B(edge,10f),A(edge,10f),Steel);
                    lining.Face(A(edge-side*.04f,4f),B(edge-side*.04f,4f),B(edge-side*.04f,4.24f),A(edge-side*.04f,4.24f),Amber);
                    lining.Face(A(edge-side*.08f,8.5f),B(edge-side*.08f,8.5f),B(edge-side*.08f,8.8f),A(edge-side*.08f,8.8f),White);
                }
                if (!openings.Contains(i-1) || !openings.Contains(i+1))
                {
                    bool exit=openings.Contains(i-1);
                    var end=exit ? b : a;
                    var right=exit ? sideB : sideA;
                    var inward=Vector3.Cross(right,Vector3.up)*(exit ? -1 : 1);
                    // Retaining walls extend into the cut, with a solid lintel and stepped shoulders.
                    void Beam(float x,float y,float width,float height,float depth,Color tint)
                    {
                        Vector3 Corner(float u,float v)=>end+right*(x+u*width)+Vector3.up*(y+v*height);
                        var l=Corner(-.5f,-.5f); var r=Corner(.5f,-.5f);
                        var h=Vector3.up*height; var d=inward*depth;
                        passage.Face(l,r,r+h,l+h,tint);
                        passage.Face(l+d,l+h+d,r+h+d,r+d,tint);
                        passage.Face(l,l+h,l+h+d,l+d,tint);
                        passage.Face(r,r+d,r+h+d,r+h,tint);
                        passage.Face(l+h,r+h,r+h+d,l+h+d,tint);
                        passage.Face(l,l+d,r+d,r,tint);
                    }
                    Beam(0,12,30,4,8,Concrete);
                    Beam(0,15,34,2,12,Steel);
                    foreach(int s in new[]{-1,1})
                    {
                        Beam(s*16,4,4,20,12,Concrete);
                        Beam(s*21,2,6,16,10,Steel);
                        Beam(s*27,-.5f,6,11,8,Concrete);
                    }
                }
            }
            foreach(var pair in mountainMeshes)
            {
                var collider=pair.Key;
                var bounds=collider.bounds;
                bounds.Expand(new Vector3(40f,20f,40f));
                var samples=new List<Vector3>();
                foreach(int i in openings)
                    if (bounds.Contains(ring.points[i])) samples.Add(ring.points[i]);
                if (samples.Count==0) continue;
                var original=pair.Value;
                var points=original.vertices;
                var indices=original.triangles;
                var clear=new bool[points.Length];
                for(int v=0;v<points.Length;v++)
                {
                    var world=collider.transform.TransformPoint(points[v]);
                    foreach(var sample in samples)
                    {
                        var gap=world-sample;
                        if (gap.y < -4f || gap.y>15f || gap.x*gap.x+gap.z*gap.z>17f*17f) continue;
                        clear[v]=true;
                        break;
                    }
                }
                var kept=new List<int>(indices.Length);
                for(int i=0;i<indices.Length;i+=3)
                {
                    if(clear[indices[i]] || clear[indices[i+1]] || clear[indices[i+2]]) continue;
                    kept.Add(indices[i]);
                    kept.Add(indices[i+1]);
                    kept.Add(indices[i+2]);
                }
                if (kept.Count==indices.Length) continue;
                var cut=Instantiate(original);
                cut.SetTriangles(kept,0);
                collider.GetComponent<MeshFilter>().sharedMesh=collider.sharedMesh=cut;
                meshes.Add(cut);
            }
            var tunnel=Surface("Mountain tunnel · lining",passage);
            tunnel.AddComponent<MeshCollider>().sharedMesh=tunnel.GetComponent<MeshFilter>().sharedMesh;
            Surface("Mountain tunnel · guidance",lining);
        }

        void LimitHelixApproach(Route route,float[] heights,int direction)
        {
            int last=route.points.Count-1;
            int previous=direction>0 ? 0 : last;
            float elevation=helixPassage.y;
            heights[previous]=elevation;
            for(int i=previous+direction;i>0 && i<last;i+=direction)
            {
                Vector3 p=route.points[i];
                if(InHelixPassage(p,24f)) heights[i]=helixPassage.y;
                else
                {
                    float run=Vector3.ProjectOnPlane(p-route.points[previous],Vector3.up).magnitude;
                    float limit=elevation+run*(direction>0 ? .17f : .21f);
                    if(heights[i]<=limit) break;
                    heights[i]=limit;
                }
                elevation=heights[i];
                previous=i;
            }
        }

        bool InHelixPassage(Vector3 point,float extent)
        {
            return hasHelixPassage && Mathf.Abs(point.x-helixPassage.x)<=extent &&
                Mathf.Abs(point.z-helixPassage.z)<14f;
        }

        readonly List<Bounds> towerBounds = new();
        readonly RaycastHit[] surveyHits=new RaycastHit[48];
        bool CanTunnel(Vector3 point) => !InHelixPassage(point,35f) &&
            (point.x<520f || point.x>660f || Mathf.Abs(point.z+72f)>60f);

        bool GroundHeight(Vector3 p,Vector3 side,float width,out float height)
        {
            height = 0f;
            var rotation=Quaternion.LookRotation(Vector3.Cross(side,Vector3.up));
            var origin=new Vector3(p.x,420f,p.z);
            bool found=false;
            int count=Physics.BoxCastNonAlloc(origin,new Vector3(width,.2f,3.8f),Vector3.down,
                surveyHits,rotation,435f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=surveyHits[i];
                if (hit.collider.attachedRigidbody || hit.collider.bounds.size.y>=290f ||
                    hit.transform.IsChildOf(transform)) continue;
                if (hit.collider is MeshCollider rock && mountainMeshes.ContainsKey(rock) && width>13f &&
                    CanTunnel(p) && hit.point.y>p.y-2f) continue;
                height=Mathf.Max(height,hit.point.y);
                found=true;
            }
            foreach (var tower in towerBounds)
            {
                if (Mathf.Abs(p.x-tower.center.x)>tower.extents.x+width ||
                    Mathf.Abs(p.z-tower.center.z)>tower.extents.z+width) continue;
                height=Mathf.Max(height,tower.max.y);
                found=true;
            }
            return found;
        }

        readonly List<Collider> openedWalls=new();
        void OpenRoadCrossings()
        {
            foreach(var wall in FindObjectsByType<BoxCollider>())
            {
                if (!wall.enabled || (wall.name!="North boundary" && wall.name!="Lake outer east boundary" &&
                    wall.name!="Lake north boundary" && wall.name!="Lake south boundary")) continue;
                var bounds=wall.bounds;
                bool east=wall.name=="Lake outer east boundary";
                var axis=east ? Vector3.forward : Vector3.right;
                var normal=east ? Vector3.right : Vector3.forward;
                var openings=new List<Bounds>();
                foreach(var road in routes)
                {
                    bool crosses=false;
                    foreach(var point in road.points)
                    {
                        if (Mathf.Abs(Vector3.Dot(point-bounds.center,normal))>Vector3.Dot(bounds.extents,normal)+14f ||
                            Mathf.Abs(Vector3.Dot(point-bounds.center,axis))>Vector3.Dot(bounds.extents,axis)+14f)
                        { crosses=false; continue; }
                        if (!crosses) openings.Add(new Bounds(point,Vector3.zero));
                        else
                        {
                            var span=openings[openings.Count-1];
                            span.Encapsulate(point);
                            openings[openings.Count-1]=span;
                        }
                        crosses=true;
                    }
                }
                if (openings.Count==0) continue;
                float left=Vector3.Dot(bounds.min,axis), right=Vector3.Dot(bounds.max,axis);
                void Section(float x0,float x1,float y0,float y1)
                {
                    if(x1<=x0 || y1<=y0) return;
                    var section=new GameObject("Expressway boundary").transform;
                    section.SetParent(transform,false);
                    section.gameObject.layer=wall.gameObject.layer;
                    section.position=normal*Vector3.Dot(bounds.center,normal)+axis*((x0+x1)*.5f)+Vector3.up*((y0+y1)*.5f);
                    section.gameObject.AddComponent<BoxCollider>().size=axis*(x1-x0)+normal*Vector3.Dot(bounds.size,normal)+Vector3.up*(y1-y0);
                }
                openings.Sort((a,b)=>Vector3.Dot(a.min-b.min,axis).CompareTo(0f));
                for(int i=0;i<openings.Count;i++)
                {
                    var opening=openings[i];
                    while(i+1<openings.Count && Vector3.Dot(openings[i+1].min-opening.max,axis)<32f)
                        opening.Encapsulate(openings[++i]);
                    float from=Mathf.Clamp(Vector3.Dot(opening.min,axis)-16f,left,right);
                    float to=Mathf.Clamp(Vector3.Dot(opening.max,axis)+16f,left,right);
                    Section(left,from,bounds.min.y,bounds.max.y);
                    Section(from,to,bounds.min.y,opening.min.y-4f);
                    Section(from,to,opening.max.y+16f,bounds.max.y);
                    left=to;
                }
                Section(left,right,bounds.min.y,bounds.max.y);
                wall.enabled=false;
                openedWalls.Add(wall);
            }
            foreach(var wall in FindObjectsByType<MeshCollider>())
            {
                if (wall.name!="Desert perimeter" || !wall.enabled || !wall.sharedMesh || !wall.sharedMesh.isReadable) continue;
                var original=wall.sharedMesh;
                var vertices=original.vertices;
                var triangles=original.triangles;
                var kept=new List<int>(triangles.Length);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var bounds=new Bounds(wall.transform.TransformPoint(vertices[triangles[i]]),Vector3.zero);
                    bounds.Encapsulate(wall.transform.TransformPoint(vertices[triangles[i+1]]));
                    bounds.Encapsulate(wall.transform.TransformPoint(vertices[triangles[i+2]]));
                    bounds.Expand(new Vector3(34f,0f,34f));
                    if (routes.Exists(road=>road.points.Exists(p=>bounds.Contains(p)))) continue;
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i+1]);
                    kept.Add(triangles[i+2]);
                }
                if (kept.Count==triangles.Length) continue;
                var copy=Instantiate(original);
                copy.SetTriangles(kept,0);
                meshes.Add(copy);
                var edge=new GameObject("Desert perimeter · expressway crossing");
                edge.transform.SetParent(transform,false);
                edge.transform.SetPositionAndRotation(wall.transform.position,wall.transform.rotation);
                edge.transform.localScale=wall.transform.lossyScale;
                edge.layer=wall.gameObject.layer;
                edge.AddComponent<MeshCollider>().sharedMesh=copy;
                wall.enabled=false;
                openedWalls.Add(wall);
            }
        }

        Vector3 Junction(Route ring, float x, float z, float side)
        {
            int best=0;
            float distance=float.MaxValue;
            for (int i=0;i<ring.points.Count-1;i++)
            {
                var point=ring.points[i];
                float range=(point.x-x)*(point.x-x)+(point.z-z)*(point.z-z);
                if (range>=distance) continue;
                best=i;
                distance=range;
            }
            var join=ring.points[best]+ring.Side(best)*side;
            ring.junctions.Add(join);
            return join;
        }

        // The second divided mainline crosses the original ring at two elevations.
        Route BuildCrossway(Route ring)
        {
            float y=85f;
            foreach(var p in ring.points)
                if (Mathf.Abs(p.z+72f)<45f && p.x>250f && p.x<1380f) y=Mathf.Max(y,p.y+18f);
            var cross=new Route { closed=true,lanes=3 };
            Vector3[] knots={new(1060,y,-360),new(1060,y,-72),new(1060,y,220),
                new(1060,y,570),new(976,y,775),new(730,y,870),new(484,y,775),
                new(400,y,570),new(400,y,220),new(400,y,-72),new(400,y,-360),
                new(485,y,-567),new(730,y,-660),new(975,y,-567)};
            for(int i=0;i<knots.Length;i++)
            {
                int n=knots.Length;
                int count=Mathf.CeilToInt(Vector3.Distance(knots[i],knots[(i+1)%n])/6f);
                for(int j=0;j<count;j++)
                    cross.Add(FAHFuturisticRoad.CatmullRom(knots[(i+n-1)%n],knots[i],
                        knots[(i+1)%n],knots[(i+2)%n],(float)j/count));
            }
            cross.Add(cross.points[0]);
            routes.Add(cross);
            return cross;
        }

        static int NearestStation(Route road,Vector3 target)
        {
            int best=0;
            float range=float.MaxValue;
            for(int i=0;i<road.points.Count-1;i++)
            {
                var delta=road.points[i]-target;
                delta.y=0;
                if(delta.sqrMagnitude>=range) continue;
                range=delta.sqrMagnitude;
                best=i;
            }
            return best;
        }

        void BuildInterchange(Route ring,Route cross)
        {
            // Each connector leaves a right shoulder and ends tangent to the receiving lane.
            void Turn(Route source,int from,Route target,int to,float x,float radius)
            {
                var center=new Vector3(x,0,-72);
                Vector3 Travel(Route road,int index,int dir) =>
                    Vector3.Cross(road.Side(index),Vector3.up)*dir;
                int a=NearestStation(source,center-Travel(source,NearestStation(source,center),from)*radius);
                int b=NearestStation(target,center+Travel(target,NearestStation(target,center),to)*radius);
                var p=source.points[a]+source.Side(a)*(from*9.125f);
                var q=target.points[b]+target.Side(b)*(to*9.125f);
                var c=p+Travel(source,a,from)*(radius*.59f);
                var d=q-Travel(target,b,to)*(radius*.59f);
                var ramp=new Route { lanes=1,feeder=true,source=source,destination=target,fromLane=from*3,toLane=to*3,
                    departure=source.stations[a],arrival=target.stations[b] };
                int steps=Mathf.CeilToInt(radius*.45f);
                float DeckHeight(Route main,int join,Vector3 position)
                {
                    int i=join;
                    while(i>0 && Vector3.Dot(position-main.points[i],main.points[i]-main.points[i-1])<0) i--;
                    while(i<main.points.Count-2 && Vector3.Dot(position-main.points[i+1],main.points[i+1]-main.points[i])>0) i++;
                    var segment=main.points[i+1]-main.points[i];
                    float rise=segment.y;
                    segment.y=0;
                    return main.points[i].y+rise*Vector3.Dot(position-main.points[i],segment)/segment.sqrMagnitude;
                }
                for(int j=0;j<=steps;j++)
                {
                    float t=(float)j/steps,u=1-t;
                    var point=u*u*u*p+3*u*u*t*c+3*u*t*t*d+t*t*t*q;
                    // Keep the apron flush with the live, terrain-adjusted mainline.
                    // Begin changing elevation only after the ramp has cleared its shoulder.
                    float startHeight=DeckHeight(source,a,point);
                    float endHeight=DeckHeight(target,b,point);
                    float blend=Mathf.InverseLerp(.19f,.81f,t);
                    point.y=Mathf.Lerp(startHeight,endHeight,blend)+.012f;
                    ramp.Add(point);
                }
                source.junctions.Add(p);
                target.junctions.Add(q);
                source.exits.Add(ramp);
                routes.Add(ramp);
            }
            foreach(int dir in new[]{-1,1})
            {
                Turn(ring,dir,cross,-dir,1060,195);
                Turn(cross,dir,ring,dir,1060,195);
                // The western leg runs south. Its northern pair of ramps avoids
                // the street approaches and the service turnout on the south side.
                if(dir<0) Turn(ring,dir,cross,dir,400,157);
                if(dir>0) Turn(cross,dir,ring,-dir,400,157);
            }
        }

        void BuildConnections(Route ring)
        {
            // Street access is directional. Keep the third route's street anchor for the mission.
            Road(1,true,new(168,-11.9f,-72),new(185,-9,-72),new(200,-6,-105),
                new(214,2,-185),new(265,10,-237),new(381,23,-285),
                new(512,39,-306),new(598,53,-275),new(650,65,-180),new(682,80,-112),
                Junction(ring,750,-72,10));
            Road(1,true,new(-57,-11.3f,-218),new(-24,-10,-218),new(55,0,-225),
                new(145,10,-200),new(212,21,-155),new(270,33,-115),new(340,45,-89),
                Junction(ring,428,-72,10));
            Road(1,true,new(948,-5.8f,-72),new(906,-4,-72),new(860,2,-86),
                new(818,11,-128),new(790,20,-202),new(741,32,-244),
                new(649,46,-236),new(560,58,-222),new(487,67,-156),
                new(420,85,-91),Junction(ring,365,-72,9.125f));
            Road(1,true,new(1130,-5.95f,252),new(1160,-3,264),new(1220,6,283),
                new(1300,19,259),new(1390,31,176),new(1420,44,77),new(1400,55,-9),
                Junction(ring,1340,-72,-10));
            Road(1,true,new(2326,45.96f,1700),new(2270,50,1700),new(2200,57,1730),
                new(2140,68,1810),new(2085,82,1870),new(2030,96,1890),
                Junction(ring,1970,1940,-9.125f));
            Road(1,true,new(2326,45.96f,1700),new(2280,50,1690),new(2210,61,1630),
                new(2175,72,1540),new(2195,84,1440),new(2270,99,1370),
                Junction(ring,2370,1370,-9.125f));
            foreach (var route in routes)
            {
                if (route==ring) continue;
                // Match the last stretch to the shoulder tangent without crossing the median.
                int join=NearestStation(ring,route.points[route.points.Count-1]);
                var right=ring.Side(join);
                int side=Vector3.Dot(route.points[route.points.Count-1]-ring.points[join],right)>0 ? 1 : -1;
                var travel=Vector3.Cross(right,Vector3.up)*side;
                int approach=Mathf.Max(0,route.points.Count-14);
                route.accessDirection=Vector3.Dot(route.points[route.points.Count-1]-route.points[approach],travel)>0 ? 1 : -1;
                var tip=ring.points[join]+right*(side*9.125f);
                for(int i=approach;i<route.points.Count;i++)
                {
                    float d=route.Length-route.stations[i];
                    route.points[i]=Vector3.Lerp(route.points[i],tip-travel*(d*route.accessDirection),
                        Mathf.SmoothStep(1,0,d/50f));
                }
                for(int i=1;i<route.points.Count;i++)
                    route.stations[i]=route.stations[i-1]+Vector3.Distance(route.points[i],route.points[i-1]);
                int last=route.points.Count-1;
                float start = route.points[0].y;
                float end = route.points[last].y;
                for (int i=1;i<last;i++)
                {
                    var p=route.points[i];
                    float progress=route.stations[i]/route.Length;
                    p.y=Mathf.Lerp(start,end,progress);
                    if (GroundHeight(p,route.Side(i),route.lanes*3.65f+1.6f,out float floor))
                        p.y=Mathf.Max(p.y,floor+Mathf.Min(8f,route.stations[i]*.12f));
                    route.points[i]=p;
                }
                // Smooth the approaches without moving the two actual junctions.
                for (int i=last-1;i>0;i--)
                {
                    var p=route.points[i];
                    float grade=(route.stations[i+1]-route.stations[i])*.16f;
                    p.y=Mathf.Max(p.y,route.points[i+1].y-grade);
                    route.points[i]=p;
                }
                for (int i=1;i<last;i++)
                {
                    var p=route.points[i];
                    float grade=(route.stations[i]-route.stations[i-1])*.16f;
                    p.y=Mathf.Max(p.y,route.points[i-1].y-grade);
                    route.points[i]=p;
                }
                // Do not remove the deck to bridge an obstruction. Limit the
                // elevation envelope from both landings to keep it driveable.
                float gradeLimit=Mathf.Max(.16f,Mathf.Abs(end-start)/route.Length+.01f);
                for(int i=1;i<last;i++)
                {
                    var p=route.points[i];
                    p.y=Mathf.Min(p.y,Mathf.Min(start+route.stations[i]*gradeLimit,
                        end+(route.Length-route.stations[i])*gradeLimit));
                    route.points[i]=p;
                }
                for (int i=1;i<route.points.Count;i++)
                    route.stations[i]=route.stations[i-1]+Vector3.Distance(route.points[i],route.points[i-1]);
            }
        }

        // A purpose-built tower straddles the deck. Its two wings have separate colliders;
        // the passage has a real roof and no solid volume across the carriageway.
        void BuildTowerPassage(Route ring)
        {
            int index=ring.points.FindIndex(p=>p.x>=590f);
            if (index<1 || index>=ring.points.Count-1) return;
            Vector3 center=ring.points[index];
            var tunnel=new Geometry();
            const float length=52f;
            for (int side=-1;side<=1;side+=2)
            {
                var wing=center+new Vector3(0,16f,side*27f);
                tunnel.Box(wing,new(length,166f,28f),Steel,true);
                tunnel.Box(center+new Vector3(0,5.5f,side*12.7f),new(length,16f,.6f),Concrete);
                tunnel.Box(center+new Vector3(0,5.8f,side*12.3f),new(length,.21f,.2f),Amber);
                var wall=gameObject.AddComponent<BoxCollider>();
                wall.center=wing;
                wall.size=new(length,166f,28f);
            }
            var roof=center+Vector3.up*15f;
            tunnel.Box(roof,new(length,3f,26f),Concrete);
            var ceiling=gameObject.AddComponent<BoxCollider>();
            ceiling.center=roof;
            ceiling.size=new(length,3f,26f);
            tunnel.Box(center+Vector3.up*59.5f,new(length,86f,26f),Steel,true);
            var upper=gameObject.AddComponent<BoxCollider>();
            upper.center=center+Vector3.up*59.5f;
            upper.size=new(length,86f,26f);
            for(int side=-1;side<=1;side+=2)
            {
                tunnel.Box(center+new Vector3(0,103,side*12.6f),new(length,1,.8f),Concrete);
                for(int vent=-18;vent<=18;vent+=12)
                    tunnel.Box(center+new Vector3(vent,103.3f,side*7f),new(6,1.6f,3.8f),Steel);
            }
            for (int x=-24;x<=24;x+=6)
            {
                tunnel.Box(center+new Vector3(x,13.3f,0),new(.43f,.4f,25f),Steel);
                tunnel.Box(center+new Vector3(x,13.06f,0),new(.14f,.08f,20f),White);
            }
            Surface("Meridional tower · enclosed crossing",tunnel);
        }

        void Sign(int routeIndex, float progress, int direction, string destination, string guidance)
        {
            var route=routes[routeIndex];
            int i=Mathf.RoundToInt(progress*(route.points.Count-1));
            Vector3 tangent=route.points[i+1]-route.points[i-1];
            var frame=new Geometry();
            float edge=route.lanes*3.65f+.75f;
            foreach (int side in new[]{-1,1})
                frame.Box(new(side*edge,3.55f,0),new(.25f,7.1f,.32f),Steel);
            frame.Box(new(0,7f,0),new(edge*2,.32f,.5f),Steel);
            frame.Box(new(0,7f,0),new(9f,2.1f,.6f),Steel);
            frame.Box(new(0,8f,-.31f),new(9f,.09f,.04f),Amber);
            var sign=Surface(destination+" · expressway sign",frame).transform;
            sign.SetPositionAndRotation(route.points[i],Quaternion.LookRotation(
                Vector3.ProjectOnPlane(tangent*direction,Vector3.up)));
            CityDistrictAmenities.Label(sign,destination,new(0,7.35f,-.33f),5.2f);
            CityDistrictAmenities.Label(sign,guidance,new(0,6.65f,-.33f),3.1f);
        }

        sealed class Geometry
        {
            readonly List<Vector3> vertices = new();
            readonly List<Color> colors = new();
            readonly List<Vector2> uv = new();
            readonly List<int> indices = new();
            internal bool HasFaces => indices.Count > 0;

            internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, bool windows=false,bool covered=false)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int i=0;i<4;i++) colors.Add(tint);
                float width = windows ? Vector3.Distance(a,b)/3.2f : 0f;
                float height = windows ? Vector3.Distance(b,c)/3.5f : 0f;
                if (tint.r==Asphalt.r && tint.g==Asphalt.g && tint.b==Asphalt.b)
                    for (int i=0;i<4;i++) uv.Add(new Vector2(-1,covered ? 1 : 0));
                else
                {
                    uv.Add(Vector2.zero); uv.Add(new(width,0)); uv.Add(new(width,height)); uv.Add(new(0,height));
                }
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                indices.Add(start); indices.Add(start+2); indices.Add(start+3);
            }

            internal void Box(Vector3 center, Vector3 size, Color tint, bool windows=false)
            {
                var x = Vector3.right*size.x*.5f;
                var y = Vector3.up*size.y*.5f;
                var z = Vector3.forward*size.z*.5f;
                var a = center-x-y-z;
                var b = a+2*x;
                var c = b+2*z;
                var d = a+2*z;
                Face(b,a,a+2*y,b+2*y,tint,windows);
                Face(c,b,b+2*y,c+2*y,tint,windows);
                Face(d,c,c+2*y,d+2*y,tint,windows);
                Face(a,d,d+2*y,a+2*y,tint,windows);
                Face(a,b,c,d,tint);
                Face(d+2*y,c+2*y,b+2*y,a+2*y,tint);
            }

            internal void Hauler(Color paint,bool cargo,bool distant)
            {
                var rubber=new Color(.025f,.03f,.034f);
                var glass=new Color(.06f,.14f,.19f);
                var alloy=new Color(.43f,.48f,.51f);
                // Longitudinal sections, with chamfered shoulders and a raked windscreen.
                void Band(float y,float w,float back,float front,float top,float tw,float tb,float tf,Color tint)
                {
                    Vector3[] Ring(float h,float r,float a,float b) => new Vector3[] {
                        new(-r+.2f,h,a),new(r-.2f,h,a),new(r,h,a+.22f),new(r,h,b-.22f),
                        new(r-.2f,h,b),new(-r+.2f,h,b),new(-r,h,b-.22f),new(-r,h,a+.22f) };
                    var lo=Ring(y,w,back,front);
                    var hi=Ring(top,tw,tb,tf);
                    for(int i=0;i<8;i++)
                    {
                        int j=(i+1)%8;
                        Face(lo[i],hi[i],hi[j],lo[j],tint);
                    }
                    Face(hi[7],hi[6],hi[3],hi[2],tint);
                    Face(hi[0],hi[7],hi[2],hi[1],tint);
                    Face(hi[6],hi[5],hi[4],hi[3],tint);
                }
                Box(new(0,.62f,0),new(1.63f,.44f,6.84f),Steel);
                Band(.44f,.98f,1.14f,3.38f,1.25f,1.1f,1.12f,3.49f,paint);
                Band(1.25f,1.1f,1.12f,3.49f,1.48f,1.09f,1.12f,3.36f,Steel);
                Band(1.48f,1.09f,1.12f,3.36f,2.29f,.95f,1.19f,2.98f,glass);
                Band(2.29f,.95f,1.19f,2.98f,2.43f,.86f,1.26f,2.87f,paint);
                float roof=cargo ? 2.98f : 2.14f;
                Band(.85f,1.13f,-3.48f,1f,roof-.32f,1.13f,-3.48f,1f,paint);
                Band(roof-.32f,1.13f,-3.48f,1f,roof,.88f,-3.38f,.9f,cargo ? alloy : paint);
                Box(new(0,.93f,3.5f),new(1.13f,.46f,.08f),rubber);
                int segments=distant ? 16 : 40;
                foreach(int side in new[]{-1,1})
                {
                    Box(new(side*.77f,.96f,3.49f),new(.34f,.13f,.09f),White);
                    Box(new(side*.83f,1.17f,-3.49f),new(.19f,.42f,.05f),new Color(1,.035f,.015f));
                    foreach(float z in new[]{-2.54f,-1.38f,2.25f})
                    {
                        Vector3 Rim(int i,float r,float x)
                        {
                            float a=i*2*Mathf.PI/segments;
                            return new(side*x,.5f+Mathf.Sin(a)*r,z+Mathf.Cos(a)*r);
                        }
                        for(int i=0;i<segments;i++)
                        {
                            int a=side>0 ? i+1 : i,b=side>0 ? i : i+1;
                            Face(Rim(a,.5f,.82f),Rim(b,.5f,.82f),Rim(b,.5f,1.18f),Rim(a,.5f,1.18f),rubber);
                            Face(Rim(a,.5f,1.18f),Rim(b,.5f,1.18f),Rim(b,.29f,1.18f),Rim(a,.29f,1.18f),rubber);
                            Face(Rim(a,.29f,1.18f),Rim(b,.29f,1.18f),Rim(b,0,1.21f),Rim(a,0,1.21f),alloy);
                        }
                    }
                    if (distant) continue;
                    for(int panel=0;panel<3;panel++)
                    {
                        float station=-2.72f+panel*1.39f;
                        Box(new(side*1.15f,1.08f,station),new(.05f,.12f,1.27f),alloy);
                        Box(new(side*1.18f,1.09f,station),new(.025f,.055f,.34f),Amber);
                        Box(new(side*1.16f,roof-.46f,station),new(.05f,.055f,1.33f),Steel);
                    }
                    for(int rib=0;rib<6;rib++)
                        Box(new(side*1.16f,1.24f+.065f*rib,-.05f),new(.035f,.038f,.85f),rubber);
                    Box(new(side*.89f,2.4f,2.85f),new(.13f,.065f,.13f),Amber);
                    Box(new(side*.55f,1.58f,3.32f),new(.69f,.04f,.04f),rubber);
                    Box(new(side*.52f,1.42f,-3.54f),new(.29f,.07f,.06f),Steel);
                    Box(new(side*1.04f,1.88f,2.1f),new(.12f,.86f,.085f),Steel);
                    Box(new(side*1.1f,1.31f,1.73f),new(.075f,.065f,.29f),rubber);
                    Box(new(side*1.08f,.51f,1.28f),new(.32f,.11f,.63f),alloy);
                    Box(new(side*.78f,.98f,3.47f),new(.39f,.17f,.09f),White);
                    Box(new(side*.83f,1.15f,-3.49f),new(.26f,.13f,.06f),Color.red);
                    for(int j=0;j<5;j++)
                        Box(new(side*.29f,.77f+.08f*j,3.55f),new(.52f,.025f,.03f),alloy);
                    foreach(float axle in new[]{-2.54f,-1.38f,2.25f})
                    {
                        Box(new(side*1.22f,.5f,axle),new(.07f,.22f,.22f),Steel);
                        for(int bolt=0;bolt<8;bolt++)
                        {
                            float angle=bolt*Mathf.PI/4f;
                            Box(new(side*1.21f,.5f+.2f*Mathf.Cos(angle),axle+.2f*Mathf.Sin(angle)),
                                new(.04f,.045f,.045f),rubber);
                        }
                    }
                    for(int j=0;j<7;j++)
                        Box(new(side*1.14f,roof*.5f+.31f,-3.08f+j*.61f),
                            new(.045f,roof-1.25f,.065f),cargo ? alloy : Steel);
                    Box(new(side*1.18f,1.87f,2.85f),new(.32f,.11f,.12f),Steel);
                    Box(new(side*1.31f,1.85f,2.85f),new(.12f,.36f,.18f),rubber);
                    Box(new(side*.44f,roof*.5f+.28f,-3.5f),new(.045f,roof-1.24f,.06f),alloy);
                }
            }

            internal void CoachBody(float length, float height,Color paint,bool bus)
            {
                var glass=new Color(.065f,.14f,.19f);
                var rubber=new Color(.045f,.055f,.065f);
                var chrome=new Color(.55f,.61f,.65f);
                var red=new Color(.94f,.065f,.04f);
                float rear=-length*.5f, nose=length*.5f;
                // Swept sections with rounded corners, a raked windshield and roof fairing.
                Vector3 Section(float angle,float level,float radius,float inset,float rake)
                {
                    float x=Mathf.Cos(angle), z=Mathf.Sin(angle);
                    return new Vector3(Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),.22f)*radius,level,
                        Mathf.Sign(z)*Mathf.Pow(Mathf.Abs(z),.16f)*(nose-inset)-Mathf.Max(0f,z)*rake);
                }
                var bands=new (float y,float radius,float inset,float rake,Color color)[]
                {
                    (.24f,.94f,.24f,0,rubber),(.4f,1.08f,.1f,0,Steel),(.59f,1.13f,.04f,0,paint),
                    (.85f,1.15f,.02f,0,paint),(1.05f,1.15f,.02f,0,bus?White:red),
                    (1.14f,1.15f,.02f,0,paint),(1.31f,1.14f,.03f,0,rubber),
                    (1.39f,1.11f,.05f,0,glass),(height-.38f,1.08f,.07f,.23f,Steel),
                    (height-.29f,1.09f,.08f,.25f,paint),(height-.12f,1.04f,.14f,.31f,paint),
                    (height,.86f,.28f,.38f,Steel)
                };
                int skinStart=vertices.Count;
                for(int band=1;band<bands.Length;band++)
                {
                    var lower=bands[band-1];
                    var upper=bands[band];
                    Vector3 At(float angle,bool top)
                    {
                        var row=top ? upper : lower;
                        return Section(angle,row.y,row.radius,row.inset,row.rake);
                    }
                    for(int i=0;i<64;i++)
                    {
                        float a=i*Mathf.PI/32f,b=(i+1)*Mathf.PI/32f;
                        Face(At(a,false),At(a,true),At(b,true),At(b,false),lower.color);
                        if (band==bands.Length-1)
                            Face(At(b,true),At(a,true),new(0,height,0),new(0,height,0),paint);
                    }
                }
                skinEnd=vertices.Count;
                skinBegin=skinStart;
                foreach(int side in new[]{-1,1})
                {
                    float x=side*1.14f;
                    // Continuous belt rail, roof gutter and recessed service vents.
                    Box(new(x,1.32f,0),new(.045f,.052f,length-1f),chrome);
                    Box(new(side*1.09f,height-.31f,-.1f),new(.055f,.05f,length-1.24f),rubber);
                    for(int slat=0;slat<6;slat++)
                        Box(new(side*1.16f,.61f+slat*.048f,rear+.85f),new(.025f,.026f,.62f),rubber);
                    if (!bus)
                    {
                        // Opaque patient compartment with inset privacy glazing.
                        Box(new(side*1.112f,1.85f,-.8f),new(.07f,.94f,3.98f),paint);
                        Box(new(side*1.157f,2.02f,-1.7f),new(.035f,.43f,1.45f),rubber);
                        Box(new(side*1.18f,2.02f,-1.7f),new(.02f,.35f,1.36f),glass);
                        Box(new(side*1.17f,1.62f,-.7f),new(.04f,.10f,3.9f),red);
                        Box(new(side*.5f,1.92f,rear-.07f),new(.74f,.58f,.065f),rubber);
                        Box(new(side*.5f,1.92f,rear-.11f),new(.65f,.49f,.035f),glass);
                        Box(new(side*.15f,1.38f,rear-.09f),new(.19f,.065f,.08f),chrome);
                    }
                    else
                    {
                        for(int bay=0;bay<6;bay++)
                        {
                            float center=rear+1.24f+bay*1.48f;
                            if(side>0 && Mathf.Abs(center+.45f)<1.35f) continue;
                            Box(new(side*1.12f,2.48f,center),new(.045f,.035f,1.39f),Steel);
                            Box(new(side*1.17f,.82f,center),new(.035f,.055f,.21f),chrome);
                        }
                        Box(new(side*.86f,1.85f,rear-.06f),new(.105f,1.21f,.07f),rubber);
                        for(int lamp=0;lamp<5;lamp++)
                            Box(new(side*.86f,1.42f+.21f*lamp,rear-.105f),new(.08f,.15f,.04f),red);
                    }
                    for(int panel=0;panel<(bus ? 7 : 3);panel++)
                    {
                        float z=rear+.55f+panel*(length-1.1f)/(bus?7:3);
                        Box(new(x,.73f,z),new(.036f,.55f,.024f),rubber);
                        Box(new(side*1.12f,(height+1f)*.5f,z),new(.04f,height-1.76f,.06f),Steel);
                    }
                    for(int axle=0;axle<2;axle++)
                    {
                        float z=(axle==0 ? rear+1.6f : nose-1.7f);
                        void Wheel(float depth,float radius,float width,Color tint)
                        {
                            Vector3 Point(float angle,float offset)=>new(side*(depth+offset),.48f+radius*Mathf.Sin(angle),z+radius*Mathf.Cos(angle));
                            for(int k=0;k<32;k++)
                            {
                                float a=k*Mathf.PI/16f,b=(k+1)*Mathf.PI/16f;
                                Face(Point(a,0),Point(b,0),Point(b,width),Point(a,width),tint);
                                Face(Point(a,width),Point(b,width),new(side*(depth+width),.48f,z),new(side*(depth+width),.48f,z),tint);
                            }
                        }
                        Wheel(.89f,.48f,.28f,rubber);
                        for (int k=0;k<24;k++)
                        {
                            float a=k*Mathf.PI/24f, b=(k+1)*Mathf.PI/24f;
                            Vector3 Arch(float angle,float radius) => new(side*1.16f,
                                .48f+radius*Mathf.Sin(angle),z+radius*Mathf.Cos(angle));
                            Face(Arch(a,.49f),Arch(b,.49f),Arch(b,.56f),Arch(a,.56f),Steel);
                        }
                        Wheel(1.17f,.31f,.02f,chrome);
                        Wheel(1.19f,.24f,.01f,Steel);
                        Wheel(1.2f,.115f,.025f,chrome);
                        for(int k=0;k<8;k++)
                        {
                            float a=k*Mathf.PI/4f;
                            Box(new(side*1.205f,.48f+.19f*Mathf.Cos(a),z+.19f*Mathf.Sin(a)),new(.025f,.055f,.055f),chrome);
                        }
                    }
                    Box(new(side*.77f,.76f,nose+.02f),new(.61f,.24f,.12f),rubber);
                    Box(new(side*.77f,.79f,nose+.09f),new(.51f,.11f,.04f),White);
                    Box(new(side*.77f,.66f,nose+.09f),new(.51f,.04f,.04f),Amber);
                    Box(new(side*.91f,1.12f,rear-.025f),new(.18f,.74f,.09f),rubber);
                    Box(new(side*.91f,1.17f,rear-.075f),new(.12f,.58f,.03f),red);
                    Box(new(side*1.26f,1.85f,nose-.46f),new(.34f,.07f,.12f),rubber);
                    Box(new(side*1.41f,1.75f,nose-.46f),new(.15f,.43f,.24f),Steel);
                    Box(new(side*1.41f,1.75f,nose-.59f),new(.13f,.36f,.023f),chrome);
                    if (bus && side>0)
                    {
                        foreach(float z in new[]{nose-.88f,-.45f})
                        {
                            Box(new(1.17f,1.39f,z),new(.06f,2.1f,1.22f),rubber);
                            foreach(int half in new[]{-1,1})
                            {
                                Box(new(1.21f,1.62f,z+half*.3f),new(.04f,1.48f,.49f),glass);
                                Box(new(1.22f,.58f,z+half*.3f),new(.04f,.36f,.49f),paint);
                            }
                            Box(new(1.22f,.34f,z),new(.16f,.06f,1.16f),Amber);
                        }
                    }
                    if (!bus)
                    {
                        Box(new(side*1.13f,1.9f,-.95f),new(.12f,1.12f,3.55f),paint);
                        Box(new(side*1.21f,1.78f,-1.23f),new(.04f,.52f,1.16f),glass);
                        Box(new(side*1.22f,1.87f,.62f),new(.04f,1.9f,.033f),rubber);
                        Box(new(side*1.23f,1.41f,.39f),new(.05f,.06f,.19f),chrome);
                        for(int fin=0;fin<6;fin++)
                            Box(new(side*1.21f,2.1f-fin*.07f,-2.36f),new(.025f,.032f,.53f),Steel);
                        Box(new(side*1.18f,1.05f,0),new(.05f,.64f,.19f),red);
                        Box(new(side*1.19f,1.05f,0),new(.04f,.19f,.66f),red);
                        Box(new(side*.59f,height+.15f,nose-1f),new(.97f,.18f,.38f),side>0?red:new Color(.15f,.56f,1f));
                    }
                }
                Box(new(0,.52f,nose+.06f),new(1.75f,.15f,.1f),Steel);
                Box(new(0,1.42f,nose+.03f),new(1.94f,.065f,.045f),rubber);
                Box(new(0,height+.11f,0),new(1.62f,.22f,length*.48f),Steel);
                for(int i=0;i<20;i++) Box(new(0,height+.23f,(i-10)*.09f),new(1.38f,.024f,.035f),rubber);
                Box(new(0,.8f,rear-.05f),new(.62f,.24f,.04f),White);
                for(int fin=0;fin<5;fin++)
                    Box(new(0,.66f+fin*.06f,nose+.02f),new(.79f,.032f,.045f),rubber);
                for(int side=-1;side<=1;side+=2)
                {
                    Box(new(side*.47f,1.48f,nose-.006f),new(.76f,.032f,.04f),rubber);
                    Box(new(side*.51f,1.61f,nose-.045f),new(.72f,.025f,.03f),rubber);
                    Box(new(side*.67f,1.16f,rear-.025f),new(.15f,.05f,.04f),Amber);
                    Box(new(side*.67f,1.06f,rear-.025f),new(.15f,.05f,.04f),White);
                }
                if (!bus)
                {
                    Box(new(0,1.84f,rear-.025f),new(.035f,1.96f,.06f),rubber);
                    Box(new(0,height+.14f,rear+.01f),new(1.7f,.13f,.13f),red);
                    Box(new(0,1.08f,rear-.03f),new(1.68f,.12f,.05f),red);
                }
                if (bus)
                {
                    Box(new(0,height-.53f,nose-.17f),new(1.85f,.28f,.21f),rubber);
                    for(int i=0;i<30;i++) if(i%5!=0)
                        Box(new((i-15)*.055f,height-.51f,nose-.05f),new(.035f,.09f,.03f),Amber);
                }
            }

            int skinBegin,skinEnd;
            internal Mesh Finish(string label)
            {
                var mesh = new Mesh { name=label };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                if(skinEnd>skinBegin)
                {
                    // Average coincident normals on the swept shell only. Trim keeps crisp edges.
                    var normals=mesh.normals;
                    var sums=new Dictionary<Vector3Int,Vector3>();
                    for(int i=skinBegin;i<skinEnd;i++)
                    {
                        var key=Vector3Int.RoundToInt(vertices[i]*1000f);
                        sums.TryGetValue(key,out var sum);
                        sums[key]=sum+normals[i];
                    }
                    for(int i=skinBegin;i<skinEnd;i++)
                    {
                        var smooth=sums[Vector3Int.RoundToInt(vertices[i]*1000f)].normalized;
                        if(Vector3.Dot(normals[i],smooth)>.66f) normals[i]=smooth;
                    }
                    mesh.normals=normals;
                }
                return mesh;
            }
        }

        GameObject Surface(string name, Geometry geometry)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform,false);
            var mesh = geometry.Finish(name);
            meshes.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        void BuildSpan(Route route, int start, int end)
        {
            var deck = new Geometry();
            var rails = new Geometry();
            var trim = new Geometry();
            float half = !route.closed ? 2.85f : route.lanes*3.65f + 1.1f;
            for (int i=start; i<end; i++)
            {
                Vector3 a=route.points[i], b=route.points[i+1];
                Vector3 x=route.Side(i), y=route.Side(i+1);
                Vector3 A(float offset,float rise) => a+x*offset+Vector3.up*rise;
                Vector3 B(float offset,float rise) => b+y*offset+Vector3.up*rise;
                void Strip(float left,float right,float height,Color tint)
                {
                    trim.Face(A(left,height),B(left,height),B(right,height),A(right,height),tint);
                }
                deck.Face(A(-half,0),B(-half,0),B(half,0),A(half,0),Asphalt,covered:route.tunnel.Contains(i));
                trim.Face(A(half,-1.2f),B(half,-1.2f),B(-half,-1.2f),A(-half,-1.2f),Steel);
                if (route.closed)
                {
                    Strip(-.31f,-.21f,.025f,Amber);
                    Strip(.21f,.31f,.025f,Amber);
                    rails.Face(A(-.15f,0),B(-.15f,0),B(-.15f,.64f),A(-.15f,.64f),Concrete);
                    rails.Face(B(.15f,0),A(.15f,0),A(.15f,.64f),B(.15f,.64f),Concrete);
                    Strip(-.15f,.15f,.64f,Steel);
                }
                if (i%6==0)
                    trim.Face(A(-half,.011f),Vector3.Lerp(A(-half,.011f),B(-half,.011f),.025f),
                        Vector3.Lerp(A(half,.011f),B(half,.011f),.025f),A(half,.011f),Steel);
                if(!route.closed && i%10==4)
                {
                    int dir=route.Ramp ? 1 : route.accessDirection;
                    var middle=(a+b)*.5f+Vector3.up*.034f;
                    var f=(b-a).normalized*dir;
                    foreach(int edgeSign in new[]{-1,1})
                    {
                        var wing=middle+x*(edgeSign*.74f)-f*.55f;
                        trim.Face(wing,wing-f*.32f,middle+f*.42f,middle+f*.74f,White);
                    }
                }
                for (int side=-1;side<=1;side+=2)
                {
                    float edge=side*half;
                    bool mouth=route.Ramp && Mathf.Min(route.stations[i],route.Length-route.stations[i])<58f ||
                        route.junctions.Exists(join=>(join-a).sqrMagnitude<62f*62f && Vector3.Dot(join-a,x)*side>0f);
                    if (mouth) continue;
                    float line=side*(half-.85f);
                    if (i%2==0)
                        trim.Box(A(line+side*.24f,.025f),new(.12f,.045f,.46f),new Color(.23f,.86f,1f));
                    if (i%5==0)
                        for (int slat=0;slat<5;slat++)
                            trim.Box(A(line+side*(.35f+.07f*slat),.014f),new(.035f,.02f,.62f),Steel);
                    Strip(line-.07f,line+.07f,.025f,White);
                    if (i%9==0 && !route.feeder && route.stations[i]>25f && route.Length-route.stations[i]>25f &&
                        !route.tunnel.Contains(i) &&
                    !InHelixPassage(a,25f) && (!route.closed || a.x<550f || a.x>630f || a.z>0f))
                    {
                        trim.Box(A(edge,2.7f),new(.16f,5.4f,.16f),Steel);
                        trim.Box(A(edge-side*.8f,5.4f),new(1.75f,.18f,.33f),Steel);
                        trim.Box(A(edge-side*1.25f,5.29f),new(.8f,.05f,.32f),Amber);
                    }
                    if (i%3==0)
                        for (int lane=1;lane<route.lanes;lane++)
                        {
                            float offset=side*lane*3.65f;
                            Strip(offset-.065f,offset+.065f,.025f,lane==2 ? new Color(.32f,.85f,1f) : White);
                        }
                    Vector3 p=A(edge,-1.2f), q=B(edge,-1.2f);
                    if (side<0) trim.Face(q,p,A(edge,0),B(edge,0),Concrete);
                    else trim.Face(p,q,B(edge,0),A(edge,0),Concrete);
                    if (!route.closed && (route.stations[i]<40f || route.Length-route.stations[i]<40f)) continue;
                    float inside=edge-side*.34f;
                    if (side<0) rails.Face(B(inside,0),A(inside,0),A(inside,1),B(inside,1),Concrete);
                    else rails.Face(A(inside,0),B(inside,0),B(inside,1),A(inside,1),Concrete);
                    Strip(Mathf.Min(inside,edge),Mathf.Max(inside,edge),1f,Concrete);
                    if (i%4==0) Strip(inside-.08f,inside+.08f,1.02f,Amber);
                }
                if (route.Ramp || i%8!=0 || route.stations[i]<35f || route.Length-route.stations[i]<35f || InHelixPassage(a,25f)) continue;
                if (route.junctions.Exists(join=>(join-a).sqrMagnitude<35f*35f)) continue;
                foreach (int side in new[]{-1,1})
                {
                    Vector3 top=A(side*(half-1.6f),-1.2f);
                    if (!Physics.Raycast(top,Vector3.down,out var hit,240f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        hit.distance<3f || hit.collider.attachedRigidbody || hit.transform.IsChildOf(transform)) continue;
                    if (!hit.collider.name.Contains("Mountain Ring") && !hit.collider.name.Contains("Plateau") &&
                        !hit.collider.name.Contains("Terrain") && !hit.collider.name.Contains("grassland")) continue;
                    if (Physics.CheckBox(top-Vector3.up*(hit.distance*.5f),new Vector3(1.6f,hit.distance*.5f-.2f,1.6f),
                        Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    trim.Box(top-Vector3.up*hit.distance*.5f,new(2.2f,hit.distance,2.2f),Concrete);
                    trim.Box(top-Vector3.up*.45f,new(3.8f,.9f,3.8f),Steel);
                }
            }
            if (!deck.HasFaces) return;
            var part=Surface("Expressway · deck",deck);
            if(rails.HasFaces)
            {
                var barrier=Surface("Expressway · rail",rails);
                barrier.AddComponent<MeshCollider>().sharedMesh=barrier.GetComponent<MeshFilter>().sharedMesh;
            }
            part.AddComponent<MeshCollider>().sharedMesh=part.GetComponent<MeshFilter>().sharedMesh;
            Surface("Expressway · structure",trim);
        }

        bool PlaceHighRise(Vector3 ground, float height, float width, float depth)
        {
            if (!highRise) return false;
            var bounds = highRise.sharedMesh.bounds;
            if (bounds.size.y < .01f || bounds.size.x < .01f || bounds.size.z < .01f) return false;
            var building = new GameObject("Meridional · high rise");
            building.transform.SetParent(transform,false);
            var scale = new Vector3(width/bounds.size.x,height/bounds.size.y,depth/bounds.size.z);
            building.transform.localScale = Vector3.Scale(scale, new Vector3(
                Mathf.Sign(highRise.transform.localScale.x), Mathf.Sign(highRise.transform.localScale.y),
                Mathf.Sign(highRise.transform.localScale.z)));
            building.transform.position = ground + Vector3.up*(height*.5f-1f) -
                Vector3.Scale(bounds.center,building.transform.localScale);
            building.AddComponent<MeshFilter>().sharedMesh = highRise.sharedMesh;
            var facade = building.AddComponent<MeshRenderer>();
            facade.sharedMaterials = highRiseMaterials;
            facade.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        void BuildBlocks(int row)
        {
            var blocks = new Geometry();
            int side = row%2==0 ? 1 : -1;
            for (int i=0;i<17;i++)
            {
                float x=232f+i*39f+random.Next(-5,6);
                float z=-72+side*(64f+row/2*47f);
                if (x>670 && (side<0 || x>740)) continue;
                if (x<330 && side<0) continue;
                var point = new Vector3(x,0,z);
                bool tower = row>=2 && (i+row*2)%7==0;
                float width = tower ? 34f : random.Next(21,34);
                float depth = tower ? 38f : random.Next(23,37);
                if (!Physics.Raycast(point+Vector3.up*160f,Vector3.down,out var hit,220f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || hit.collider.attachedRigidbody ||
                    hit.transform.IsChildOf(transform)) continue;
                point.y=hit.point.y;
                float height = tower ? random.Next(115,193) : random.Next(16,54);
                if (Physics.CheckBox(point+Vector3.up*(height*.5f+2f),
                    new Vector3(width*.5f,height*.5f,depth*.5f),Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var tint = Color.Lerp(Concrete,Steel,(float)random.NextDouble());
                var center=point+Vector3.up*(height*.5f-2f);
                var collider=gameObject.AddComponent<BoxCollider>();
                collider.center=center;
                collider.size=new(width,height+4,depth);
                if ((tower || i%3==0) && PlaceHighRise(point,height,width,depth)) continue;
                blocks.Box(center,new(width,height+4,depth),tint,true);
                blocks.Box(point+Vector3.up*height,new(width+1,.9f,depth+1),Concrete);
                blocks.Box(point+Vector3.up*(height+2),new(width*.55f,4f,depth*.42f),Steel);
                foreach (int sideVent in new[]{-1,1})
                    blocks.Box(point+new Vector3(sideVent*width*.35f,height+1f,depth*.25f),new(3.6f,2f,4f),Concrete);
                blocks.Box(point+Vector3.up*(height+6),new(.45f,8f,.45f),Steel);
                blocks.Box(point+Vector3.up*(height+10),new(.6f,.6f,.6f),Amber);
                if (tower)
                {
                    for (int floor=18; floor<height-5;floor+=24)
                        blocks.Box(point+Vector3.up*floor,new(width+5,3f,depth+4),Concrete);
                    blocks.Box(center+Vector3.forward*(depth*.5f+.2f),new(2f,height*.72f,.55f),Steel);
                    blocks.Box(center+Vector3.forward*(depth*.5f+.55f),new(.45f,height*.68f,.22f),
                        i%2==0 ? Amber : new Color(.92f,.27f,.61f));
                }
            }
            if (blocks.HasFaces) Surface("Meridional · residential blocks",blocks);
        }

        internal bool SampleOpening(float x, out Vector3 position, out Vector3 forward)
        {
            position = default;
            forward = Vector3.right;
            if (routes.Count == 0 || routes[0].distances == null) return false;
            var road = routes[0];
            for (int i=1;i<road.points.Count;i++)
            {
                var a=road.points[i-1];
                var b=road.points[i];
                if (b.x<x) continue;
                forward=(b-a).normalized;
                position=Vector3.Lerp(a,b,Mathf.InverseLerp(a.x,b.x,x));
                position+=road.Side(i)*5.475f;
                return true;
            }
            return false;
        }

        internal bool SampleExit(out Vector3 position)
        {
            position=default;
            if (routes.Count<4) return false;
            position=routes[3].points[0];
            return true;
        }

        sealed class CarPart
        {
            internal Mesh mesh;
            internal Matrix4x4 offset;
            internal Material[] materials;
        }

        readonly Dictionary<string,Material> lampFinishes = new();

        void TuneLamps(string part, Material[] slots)
        {
            if (part!="Head Lights" && part!="Sport Tail light" && part!="Reverse Light" &&
                part!="Extra Lights 1" && part!="Extra Lights 2") return;
            for (int i=0;i<slots.Length;i++)
            {
                var src=slots[i];
                if (!src || !src.name.Contains("Emi") || !src.HasProperty("_EmissionColor")) continue;
                if (!lampFinishes.TryGetValue(part,out var lamp))
                {
                    lamp=new Material(src) { enableInstancing=true };
                    bool tail=part=="Sport Tail light";
                    var tint=tail ? new Color(1f,.025f,.008f) : new Color(.93f,.96f,1f);
                    lamp.SetColor("_BaseColor",tint);
                    lamp.EnableKeyword("_EMISSION");
                    bool auxiliary=part.StartsWith("Extra Lights");
                    if(auxiliary) lamp.SetColor("_BaseColor",new Color(.12f,.15f,.17f));
                    lamp.SetColor("_EmissionColor",tint*(part=="Reverse Light" || auxiliary ? 0f : tail ? 3f : 2.2f));
                    lampFinishes.Add(part,lamp);
                    trafficPaint.Add(lamp);
                }
                slots[i]=lamp;
            }
        }

        void LoadTraffic()
        {
            var model=Resources.Load<GameObject>("WorldAdditions/invasion-civilian-car");
            if (!model) return;
            carModel=model;
            var materials=new Dictionary<Material,Material>();
            var filters=new List<MeshFilter>();
            Bounds bounds=default;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                string name=filter.name;
                if (name.Contains("Damper") || name.Contains("arm") || name.Contains("Brake") ||
                    name.Contains("Hub") || name.Contains("Steering") || name.Contains("Undercarriage")) continue;
                if (filters.Count==0) bounds=renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                filters.Add(filter);
            }
            if (bounds.size.z<.01f) return;
            var normalize=Matrix4x4.Scale(Vector3.one*(4.6f/bounds.size.z)) *
                Matrix4x4.Translate(-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            carOffset=normalize;
            foreach (var filter in filters)
            {
                var slots=filter.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i=0;i<slots.Length;i++)
                {
                    if (!slots[i]) continue;
                    if (!materials.TryGetValue(slots[i],out var finish))
                    {
                        finish=new Material(slots[i]) { enableInstancing=true };
                        materials.Add(slots[i],finish);
                        trafficPaint.Add(finish);
                        if(slots[i].name=="GLass")
                            finish.SetColor("_BaseColor",new Color(.68f,.78f,.84f,.95f));
                        if(slots[i].name.StartsWith("Phoenix GT"))
                        {
                            foreach(var color in new[]{new Color(.91f,.93f,.96f),new Color(.53f,.59f,.64f),
                                new Color(.06f,.25f,.53f),new Color(.08f,.095f,.115f),
                                new Color(.99f,.68f,.08f),new Color(.54f,.09f,.055f)})
                            {
                                var paint=new Material(finish) { enableInstancing=true };
                                paint.SetTexture("_BaseMap",null);
                                paint.SetColor("_BaseColor",color);
                                paint.SetColor("_Color",color);
                                paint.SetColor("_EmissionColor",Color.black);
                                paint.SetFloat("_Metallic",.36f);
                                paint.SetFloat("_Smoothness",.81f);
                                bodyFinishes.Add(paint);
                                trafficPaint.Add(paint);
                            }
                        }
                    }
                    slots[i]=finish;
                }
                TuneLamps(filter.name,slots);
                parts.Add(new CarPart { mesh=filter.sharedMesh, materials=slots,
                    offset=normalize*filter.transform.localToWorldMatrix });
            }
        }

        sealed class HighwayVehicle
        {
            internal Route route;
            internal int slot;
            internal Transform body;
            internal Health health;
            internal float speed;
            internal bool detached;
            internal int type;
            internal int seen;
            internal Quaternion heading;
            internal TrafficDriver driver;
            internal Transform seat;
            internal bool stolen;
            internal GameObject shell;
            internal VehicleSeatPose policePose;
        }

        readonly System.Collections.Generic.List<(MeridianTrafficCar car, Route route, int slot, float since)> leftCars = new();

        void ClearLeftCars()
        {
            for (int i = leftCars.Count - 1; i >= 0; i--)
            {
                var left = leftCars[i];
                if (left.car && MeridianTrafficCar.ActiveStolenVehicle == left.car.transform)
                {
                    left.since = Time.time;
                    leftCars[i] = left;
                    continue;
                }
                var path = left.route.path[left.slot];
                int index = path.stations.BinarySearch(left.route.distances[left.slot]);
                if (index < 0) index = ~index - 1;
                var respawn = path.points[Mathf.Clamp(index, 0, path.points.Count - 1)];
                if (Time.time - left.since < 45f || (viewer.position - respawn).sqrMagnitude < 120f * 120f ||
                    left.car && (viewer.position - left.car.transform.position).sqrMagnitude < 120f * 120f) continue;
                if (left.car) Destroy(left.car.gameObject);
                if(!GapAvailable(path,left.route.lane[left.slot],left.route.distances[left.slot],2.3f)) continue;
                left.route.speeds[left.slot] = 0f;
                left.route.removed.Remove(left.slot);
                leftCars.RemoveAt(i);
            }
        }

        int patrolPaint;
        int PaintIndex(int type,int slot) => type==-2 ? patrolPaint : (slot%6+slot/6*5)%6;

        GameObject CarShell(Transform parent,int paintIndex)
        {
            var visual=Instantiate(carModel,parent,false);
            visual.transform.localScale=carOffset.lossyScale;
            visual.transform.localPosition=carOffset.GetColumn(3);
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                if (paintIndex>=0 && paintIndex<bodyFinishes.Count)
                    for(int i=0;i<slots.Length;i++)
                        if(slots[i] && slots[i].name.StartsWith("Phoenix GT"))
                            slots[i]=bodyFinishes[paintIndex==patrolPaint && renderer.name.EndsWith("Door") ? 0 : paintIndex];
                if (lampFinishes.ContainsKey(renderer.name)) TuneLamps(renderer.name,slots);
                renderer.sharedMaterials=slots;
            }
            return visual;
        }

        MeridianTrafficCar MakeCar(Vector3 point, Quaternion rotation,bool owned,int paintIndex=-1,GameObject shell=null)
        {
            if (!carModel) return null;
            var root=new GameObject(owned ? "Personal expressway car" : "Expressway traffic car");
            root.transform.SetParent(transform,false);
            root.transform.SetPositionAndRotation(point,rotation);
            if (shell) shell.transform.SetParent(root.transform,false);
            else CarShell(root.transform,paintIndex);
            var box=root.AddComponent<BoxCollider>();
            box.center=new Vector3(0,.65f,0);
            box.size=new Vector3(1.95f,1.3f,4.5f);
            root.AddComponent<Rigidbody>();
            void Seat(string label,float x)
            {
                var anchor=new GameObject(label).transform;
                anchor.SetParent(root.transform,false);
                anchor.localPosition=CabinAnchor(x);
                anchor.localScale=Vector3.one*.91f;
            }
            Seat("CyberSoldier driver seat",-.43f);
            Seat("Companion front passenger seat",.43f);
            var car=root.AddComponent<MeridianTrafficCar>();
            car.ExpresswayVehicle=true;
            car.ExpresswayOwned=owned;
            car.PlaceOnExpressway(point,rotation);
            return car;
        }

        static Vector3 CabinAnchor(float side) => new(Mathf.Sign(side)*.34f,.13f,-.19f);

        readonly List<Transform> posts=new();
        float nextPostCheck;
        Mesh policeTrim;
        Mesh armour,utilityBelt;
        internal bool FitOfficer(Transform chest, Transform hips)
        {
            if(!thrustMaterial || !chest) return false;
            if(!armour)
            {
                var kit=new Geometry();
                var navy=new Color(.018f,.045f,.095f);
                var graphite=new Color(.028f,.037f,.048f);
                var blue=new Color(.025f,.52f,1f);
                // Tapered plates wrap the torso without enclosing the head or upper arms.
                Vector3 Ring(int k,float y,float width,float depth)
                {
                    float a=k*Mathf.PI/8f;
                    return new Vector3(Mathf.Sin(a)*width,y,Mathf.Cos(a)*depth);
                }
                for(int k=0;k<16;k++)
                {
                    var a=Ring(k,-.15f,.166f,.145f);
                    var b=Ring(k+1,-.15f,.166f,.145f);
                    var c=Ring(k+1,.085f,.218f,.184f);
                    var d=Ring(k,.085f,.218f,.184f);
                    kit.Face(a,b,c,d,navy);
                    kit.Face(d,c,Ring(k+1,.17f,.142f,.107f),Ring(k,.17f,.142f,.107f),graphite);
                }
                foreach(int side in new[]{-1,1})
                {
                    kit.Box(new(side*.144f,.137f,0),new(.072f,.055f,.19f),navy);
                    kit.Box(new(side*.144f,.167f,0),new(.058f,.009f,.102f),blue);
                    kit.Box(new(0,.044f,side*.164f),new(.246f,.101f,.049f),graphite);
                    kit.Box(new(0,.104f,side*.175f),new(.21f,.01f,.014f),blue);
                }
                kit.Box(new(-.105f,.126f,.136f),new(.04f,.05f,.012f),Amber);
                kit.Box(new(.111f,.12f,.164f),new(.052f,.085f,.046f),graphite);
                kit.Box(new(.127f,.18f,.161f),new(.009f,.073f,.009f),navy);
                kit.Box(new(.111f,.135f,.19f),new(.032f,.012f,.008f),blue);
                armour=kit.Finish("Patrol · segmented armour");
                var belt=new Geometry();
                belt.Box(new(0,.03f,0),new(.355f,.074f,.26f),graphite);
                belt.Box(new(0,.03f,.137f),new(.09f,.055f,.012f),Steel);
                belt.Box(new(.191f,-.062f,-.054f),new(.065f,.168f,.088f),graphite);
                belt.Box(new(.192f,.038f,-.086f),new(.049f,.073f,.112f),navy);
                foreach(int side in new[]{-1,1})
                    belt.Box(new(side*.179f,.005f,0),new(.071f,.119f,.111f),navy);
                utilityBelt=belt.Finish("Patrol · duty belt");
                meshes.Add(armour);
                meshes.Add(utilityBelt);
            }
            Transform Attach(Transform bone,Mesh mesh)
            {
                var part=new GameObject(mesh.name);
                part.transform.SetParent(bone,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=thrustMaterial;
                return part.transform;
            }
            var vest=Attach(chest,armour);
            if(hips) Attach(hips,utilityBelt);
            CityDistrictAmenities.Label(vest,"POLICE",new(0,.043f,-.19f),.49f);
            CityDistrictAmenities.Label(vest,"POLICE",new(0,.043f,.19f),.49f);
            vest.GetChild(1).localRotation=Quaternion.Euler(0,180f,0);
            return true;
        }
        readonly List<GameObject> streetKits=new();
        readonly Matrix4x4[] distantPatrol=new Matrix4x4[512];
        int patrolCount;

        void EquipStreetPatrol()
        {
            var cars=FindObjectsByType<MeridianTrafficCar>();
            for(int district=0;district<CityStreet.Centers.Length;district++)
            {
                var center=CityStreet.Centers[district];
                MeridianTrafficCar candidate=null;
                bool hasCruiser=false;
                foreach(var car in cars)
                {
                    if(car.ExpresswayVehicle || car.Route==null || car.Route.Length<3 ||
                        CityStreet.District(car.transform.position)!=district) continue;
                    if(car.PoliceCar)
                    {
                        hasCruiser=true;
                        Decorate(car);
                    }
                    else if(!candidate || (car.transform.position-center).sqrMagnitude <
                        (candidate.transform.position-center).sqrMagnitude) candidate=car;
                }
                if(!hasCruiser && candidate) Decorate(candidate);
            }

            void Decorate(MeridianTrafficCar car)
            {
                car.PoliceCar=true;
                var kit=new GameObject("District response package");
                streetKits.Add(kit);
                kit.transform.SetParent(car.transform,false);
                var paint=new MaterialPropertyBlock();
                float floor=float.PositiveInfinity;
                foreach(var part in car.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(part.name.EndsWith("Tyre")) floor=Mathf.Min(floor,part.bounds.min.y);
                    if(part.name!="Sport Car" && part.name!="Hood" && part.name!="Roof" &&
                        part.name!="Left Door" && part.name!="Right Door") continue;
                    part.GetPropertyBlock(paint);
                    paint.SetColor("_BaseColor",part.name.Contains("Door") ? Color.white : new Color(.05f,.09f,.16f));
                    part.SetPropertyBlock(paint);
                }
                if(!float.IsPositiveInfinity(floor))
                    kit.transform.position+=Vector3.up*(floor-car.transform.position.y);
                MarkCruiser(kit.transform);
            }
        }

        void BuildPoliceTrim()
        {
            var kit=new Geometry();
            var navy=new Color(.014f,.028f,.055f);
            var alloy=new Color(.34f,.44f,.56f);
            var ice=new Color(.04f,.78f,1f);
            var red=new Color(1f,.025f,.012f);
            var blue=new Color(.02f,.25f,1f);
            // Low lidar bridge, swept armour over the sills and twin rear stabilizers.
            kit.Box(new(0,1.10f,-.21f),new(1.16f,.072f,.25f),navy);
            foreach(int side in new[]{-1,1})
            {
                kit.Box(new(side*.41f,1.025f,-.21f),new(.12f,.15f,.23f),navy);
                kit.Box(new(side*.94f,.57f,0),new(.05f,.25f,1.78f),navy);
                kit.Box(new(side*.975f,.415f,0),new(.025f,.055f,1.83f),ice);
            }
            kit.Box(new(0,1.17f,-.21f),new(.23f,.10f,.21f),alloy);
            kit.Box(new(0,.43f,2.27f),new(1.44f,.135f,.105f),navy);
            kit.Box(new(0,.29f,-2.27f),new(1.68f,.19f,.11f),navy);
            for(int i=-3;i<=3;i++)
                kit.Box(new(i*.2f,.21f,-2.24f),new(.036f,.23f,.21f),alloy);
            foreach(int side in new[]{-1,1})
            {
                var lamp=side<0 ? red : blue;
                kit.Box(new(side*.337f,1.176f,-.21f),new(.43f,.092f,.205f),lamp);
                kit.Box(new(side*.48f,.44f,2.33f),new(.38f,.06f,.018f),lamp);
                kit.Box(new(side*.52f,.34f,-2.33f),new(.45f,.045f,.025f),lamp);
                kit.Box(new(side*.968f,.48f,0),new(.045f,.295f,1.29f),navy);
                kit.Box(new(side*.995f,.335f,0),new(.014f,.023f,1.32f),ice);
                kit.Box(new(side*.96f,.185f,-.11f),new(.14f,.155f,1.96f),navy);
                kit.Box(new(side*1.034f,.19f,-.11f),new(.014f,.03f,1.64f),ice);
                Vector3 Fin(float x,float y,float z)=>new(side*x,y,z);
                var a=Fin(.71f,.81f,-1.34f);
                var b=Fin(.88f,1.16f,-2.13f);
                var c=Fin(.88f,.84f,-2.16f);
                var d=Fin(.77f,.67f,-1.54f);
                var thickness=Vector3.right*(side*.065f);
                kit.Face(a,b,c,d,navy);
                kit.Face(d+thickness,c+thickness,b+thickness,a+thickness,navy);
                kit.Face(a,a+thickness,b+thickness,b,ice);
                kit.Face(b,b+thickness,c+thickness,c,lamp);
                kit.Face(c,c+thickness,d+thickness,d,alloy);
                kit.Face(d,d+thickness,a+thickness,a,navy);
            }
            policeTrim=kit.Finish("Meridian interceptor · pursuit kit");
            meshes.Add(policeTrim);
        }

        void MarkCruiser(Transform root)
        {
            if(!policeTrim) BuildPoliceTrim();
            var trim=new GameObject("Highway patrol");
            trim.transform.SetParent(root,false);
            trim.AddComponent<MeshFilter>().sharedMesh=policeTrim;
            trim.AddComponent<MeshRenderer>().sharedMaterial=thrustMaterial;
            foreach(int side in new[]{-1,1})
            {
                CityDistrictAmenities.Label(trim.transform,"POLICE",new(side*1.002f,.49f,0),2.05f);
                var label=trim.transform.GetChild(trim.transform.childCount-1);
                label.localRotation=Quaternion.Euler(0,-90*side,0);
            }
            CityDistrictAmenities.Label(trim.transform,"POLICE",new(0,.53f,-2.34f),1.52f);
        }

        void BuildPatrolPost(Transform site)
        {
            var pad=new Geometry();
            pad.Box(new(17f,-.22f,0),new(6f,.44f,14f),Concrete);
            pad.Box(new(19.85f,.48f,0),new(.3f,.96f,14f),Steel);
            var deck=Surface("Highway patrol turnout",pad);
            deck.transform.SetParent(site,false);
            deck.AddComponent<MeshCollider>().sharedMesh=deck.GetComponent<MeshFilter>().sharedMesh;
            var car=new GameObject("Police cruiser").transform;
            car.SetParent(site,false);
            car.localPosition=new(17f,.01f,0);
            var visual=Instantiate(carModel,car,false);
            visual.transform.localScale=carOffset.lossyScale;
            visual.transform.localPosition=carOffset.GetColumn(3);
            foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                    if(slots[i] && slots[i].name.StartsWith("Phoenix GT"))
                        slots[i]=bodyFinishes[renderer.name.EndsWith("Door") ? 0 : patrolPaint];
                TuneLamps(renderer.name,slots);
                renderer.sharedMaterials=slots;
            }
            MarkCruiser(car);
            var hull=car.gameObject.AddComponent<BoxCollider>();
            hull.center=new(0,.59f,0);
            hull.size=new(1.96f,1.18f,4.6f);
            VehicleIntegrity.Attach(car.gameObject,350f);
            car.GetComponent<Health>().OnDamaged+=(amount,source)=>
            {
                if(source && source.GetComponentInParent<PlayerCharacterController>())
                    PoliceResponder.Report(car.position,true);
            };
            foreach(int side in new[]{-1,1})
            {
                var post=new GameObject(side<0 ? "Female officer post" : "Male officer post").transform;
                post.SetParent(site,false);
                post.localPosition=new(15.15f,.015f,side*1.65f);
                post.localRotation=Quaternion.Euler(0,-90f+side*25f,0);
                posts.Add(post);
            }
        }

        void StaffPatrolPosts()
        {
            if(Time.time<nextPostCheck || posts.Count==0) return;
            nextPostCheck=Time.time+1f;
            if(!roster) roster=FindAnyObjectByType<MarsUmaStreaming>();
            if(!roster) return;
            var eye=Camera.main;
            var at=eye ? eye.transform.position : viewer.position;
            for(int i=0;i<posts.Count;i++)
            {
                var post=posts[i];
                float distance=(post.position-at).sqrMagnitude;
                if(post.childCount>0)
                {
                    if(distance>170f*170f) Destroy(post.GetChild(0).gameObject);
                    continue;
                }
                if(distance>130f*130f) continue;
                var officer=roster.BoardDriver(post,CityStreet.District(post.position),officer:true,maleOfficer:i%2==1);
                if(officer)
                {
                    officer.StandWatch();
                    PoliceResponder.Enlist(officer,officer.transform,false,false);
                }
            }
        }

        float nextCheckpoint;
        void Update()
        {
            if (!session || !session.Player || !viewer || Time.timeScale<=0f) return;
            ClearLeftCars();
            StaffPatrolPosts();
            var keys=Keyboard.current;
            if (Time.time>=nextAlly)
            {
                nextAlly=Time.time+.5f;
                var partner=MarsInvasion.MissionPartner(session.Player);
                ally=partner ? partner.transform : CompanionBedSleep.CommandOwner?.transform;
                onHighway=Physics.Raycast(viewer.position+Vector3.up,Vector3.down,out var deck,3f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && deck.transform.IsChildOf(transform);
            }
            if (controlledBay && Time.time>=overrideUntil)
            {
                barriers[serviceBays.IndexOf(controlledBay)].SetActive(false);
                controlledBay=null;
            }
            var pursued=MeridianTrafficCar.ActiveStolenVehicle;
            if (!controlledBay && pursued && Time.time>=nextCheckpoint && CitySecurityPatrol.PursuingDriver(pursued.position))
            {
                nextCheckpoint=Time.time+.5f;
                foreach(var bay in serviceBays)
                {
                    var approach=bay.InverseTransformPoint(pursued.position);
                    if (approach.z > -90f || approach.z < -220f || approach.x<0 || approach.x>16f ||
                        Mathf.Abs(approach.y)>15f || Vector3.Dot(pursued.forward,bay.forward)<.75f) continue;
                    if (Physics.CheckBox(bay.TransformPoint(6.1f,1f,0),new Vector3(5.8f,.8f,5f),
                        bay.rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    controlledBay=bay;
                    barriers[serviceBays.IndexOf(bay)].SetActive(true);
                    overrideUntil=Time.time+14f;
                    nextCheckpoint=Time.time+35f;
                    session.Notify("Police roadblock ahead · Slow down");
                    break;
                }
            }
            for(int i=0;i<signals.Count;i++)
            {
                bool closed=controlledBay==serviceBays[i];
                string message=closed ? "STOP" : MarsInvasion.RaidTrafficAt(serviceBays[i].position) ? "CAUTION" : "OPEN";
                if (signals[i].text!=message) signals[i].text=message;
                signals[i].color=closed ? Color.red : message=="CAUTION" ? Amber : Color.cyan;
            }
            if (!viewer.gameObject.activeInHierarchy || session.Player.IsDead || MarsInvasion.CapturesInput ||
                MarsInvasion.SuppressSurfaceWeather || PhotoMode.CapturesInput || FieldTerminal.CapturesInput ||
                keys==null || Time.time<nextCall) return;
            activeBay = serviceBays.Find(bay => (viewer.position-bay.TransformPoint(13f,0,0)).sqrMagnitude < 49f);
            if (activeBay && keys.hKey.wasPressedThisFrame)
            {
                if (Physics.CheckBox(activeBay.TransformPoint(6.1f,.65f,0),new Vector3(5.9f,.6f,.35f),
                    activeBay.rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    session.Notify("Wait for the lane to clear");
                    return;
                }
                if (controlledBay) barriers[serviceBays.IndexOf(controlledBay)].SetActive(false);
                controlledBay=activeBay;
                barriers[serviceBays.IndexOf(controlledBay)].SetActive(true);
                overrideUntil = Time.time + 25f;
            }
            if (activeBay && keys.uKey.wasPressedThisFrame && session.Player.TryGetComponent<MainHubPlayerShield>(out var shield))
            {
                var economy=FreeRoamEconomy.Instance;
                if (economy && !shield.ExtendedProtection && economy.Data.credits>=ShieldCost)
                {
                    economy.Data.credits-=ShieldCost;
                    economy.Data.extendedShield=true;
                    shield.ExtendedProtection=true;
                    economy.Commit();
                    session.Notify("Shield upgraded · 10 seconds");
                }
                else if (!shield.ExtendedProtection) session.Notify("Shield upgrade requires 250 credits");
            }
            if (activeBay && keys.rKey.wasPressedThisFrame && Time.time >= resupplyAt)
            {
                var weapon = session.Player.GetComponent<PlayerWeaponsManager>()?.GetActiveWeapon();
                if (weapon && weapon.HasPhysicalBullets)
                {
                    weapon.AddCarriablePhysicalBullets(30);
                    resupplyAt = Time.time + 45f;
                }
            }
            bool craft=keys.f10Key.wasPressedThisFrame;
            if (!craft && !keys.f5Key.wasPressedThisFrame) return;
            nextCall=Time.time+1f;
            var forward=Vector3.ProjectOnPlane(viewer.forward,Vector3.up).normalized;
            if (forward.sqrMagnitude<.1f) forward=Vector3.forward;
            var vehicle=craft ? personalCraft ? personalCraft.transform : null : personalCar ? personalCar.transform : null;
            if (!FindDelivery(forward,vehicle,out var location))
            {
                session.Notify("No open space nearby for vehicle delivery");
                return;
            }
            var rotation=Quaternion.LookRotation(forward);
            if (craft)
            {
                if (!personalCraft)
                {
                    var prefab=Resources.Load<GameObject>("WorldAdditions/helix-player-hovercraft");
                    if (!prefab) return;
                    personalCraft=Instantiate(prefab,transform).GetComponent<FAHHoverbike>();
                    if (!personalCraft) return;
                    personalCraft.ExpresswayFlight=true;
                }
                if (!personalCraft.IsDriving)
                    personalCraft.transform.SetPositionAndRotation(location+Vector3.up*personalCraft.HoverHeight,rotation);
            }
            else if (!personalCar) personalCar=MakeCar(location,rotation,true);
            else if (!MeridianTrafficCar.ActiveStolenVehicle)
                personalCar.PlaceOnExpressway(location,rotation);
        }

        bool FindDelivery(Vector3 heading,Transform vehicle,out Vector3 point)
        {
            foreach(float distance in new[]{3.5f,5f,7f,10f,14f})
            foreach(int side in new[]{0,1,-1,2,-2,3,-3,4})
            {
                var direction=Quaternion.AngleAxis(side*45f,Vector3.up)*heading;
                var anchor=viewer.position+direction*distance;
                if (!Physics.Raycast(anchor+Vector3.up*3f,Vector3.down,out var hit,12f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || hit.normal.y<.72f ||
                    hit.rigidbody || hit.point.y>viewer.position.y+2f) continue;
                var volume=Physics.OverlapBox(hit.point+Vector3.up*1.35f,new Vector3(1.15f,.88f,2.4f),
                    Quaternion.LookRotation(heading),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if (System.Array.Exists(volume,c=>!c.transform.IsChildOf(viewer) &&
                    (!vehicle || !c.transform.IsChildOf(vehicle)))) continue;
                point=hit.point;
                return true;
            }
            point=default;
            return false;
        }

        static GUIStyle trafficHint;
        internal static void TrafficHint(float bottom, string text)
        {
            trafficHint ??= new GUIStyle(GUI.skin.box) { alignment=TextAnchor.MiddleCenter, wordWrap=true };
            trafficHint.fontSize=Mathf.Clamp(Screen.height/54,17,30);
            float width=Mathf.Min(Screen.width*.52f,trafficHint.fontSize*31f);
            var content=new GUIContent(text);
            float height=trafficHint.CalcHeight(content,width)+12f;
            GUI.Box(new Rect(22f,Screen.height-bottom-height,width,height),content,trafficHint);
        }

        void OnGUI()
        {
            if (!viewer || !viewer.gameObject.activeInHierarchy || MarsInvasion.CapturesInput ||
                PhotoMode.IsActive || FieldTerminal.CapturesInput || Time.timeScale<=0f) return;
            float bottom=Mathf.Max(116f,Screen.height*.15f);
            if (nearby.Exists(v=>v.type<0 && v.body && !v.detached && v.speed<3f &&
                (viewer.position-v.body.position).sqrMagnitude<25f))
                TrafficHint(bottom,"E / X · Take stopped vehicle");
            else if (activeBay)
            {
                var shield=session.Player.GetComponent<MainHubPlayerShield>();
                string service = Time.time<resupplyAt ? $"Ammo in {resupplyAt-Time.time:0}s" : "R  Resupply";
                string signal = activeBay==controlledBay ? $"Lane held · {overrideUntil-Time.time:0}s" : "H  Override signal";
                string upgrade=shield && !shield.ExtendedProtection ? "   U  Shield · 250 cr" : "";
                TrafficHint(bottom,$"{signal}   {service}{upgrade}");
            }
            else if (onHighway) TrafficHint(bottom,"F5  Call car     F10  Call hovercraft");
        }

        static float FollowDistance(Vector3 point,Vector3 forward,Transform target,float speed,float width=2.3f)
        {
            if (!target || !target.gameObject.activeInHierarchy) return speed;
            var gap=target.position-point;
            float ahead=Vector3.Dot(gap,forward);
            if (ahead<0f || ahead>28f || (gap-forward*ahead).sqrMagnitude>width*width) return speed;
            return Mathf.Min(speed,Mathf.Max(0f,(ahead-4.5f)*1.3f));
        }

        void Detach(HighwayVehicle vehicle, bool collision, bool attacked=false)
        {
            if (vehicle.detached || !vehicle.body) return;
            vehicle.detached=true;
            if (vehicle.type>=0)
            {
                vehicle.route.removed.Add(vehicle.slot);
                var wreck=vehicle.body.gameObject;
                wreck.AddComponent<MeshFilter>().sharedMesh=fleet[vehicle.type];
                wreck.AddComponent<MeshRenderer>().sharedMaterial=thrustMaterial;
                wreck.name="Abandoned transport";
                vehicle.body=null;
                VehicleIntegrity.Attach(wreck,350f);
                return;
            }
            var car=MakeCar(vehicle.body.position,vehicle.heading,false,PaintIndex(vehicle.type,vehicle.slot),vehicle.shell);
            if (!car) return;
            if (vehicle.type==-2)
            {
                car.PoliceCar=true;
                MarkCruiser(car.transform);
            }
            if (vehicle.driver) car.AssignHighwayDriver(vehicle.driver);
            if (car.PoliceCar) car.EvacuateOfficer(attacked);
            leftCars.Add((car, vehicle.route, vehicle.slot, Time.time));
            vehicle.route.removed.Add(vehicle.slot);
            vehicle.body.gameObject.SetActive(false);
            Destroy(vehicle.body.gameObject);
            var hull=VehicleIntegrity.Attach(car.gameObject,270f,car.DisableWreck,onRepair:car.RestoreAfterRepair);
            if (collision)
            {
                if (MarsInvasion.RaidTrafficAt(car.transform.position))
                    car.GetComponent<Health>().TakeDamage(270f,null);
                else if (vehicle.health && vehicle.health.CurrentHealth<270f)
                    car.GetComponent<Health>().TakeDamage(270f-vehicle.health.CurrentHealth,null);
                else hull.HitObstacle(Mathf.Max(10f,vehicle.speed),car.transform.position);
                CivilianEvacuation.RaiseAlarm(new[]{car.transform.position},22f,12f);
            }
            else if(!car.PoliceCar) car.TryExpresswayEntry(session.Player);
        }

        void TrackVehicle(Route route,int slot,Vector3 point,Quaternion heading,float speed,int type)
        {
            var vehicle=nearby.Find(v=>v.route==route && v.slot==slot);
            if (vehicle==null)
            {
                var proxy=new GameObject("Highway vehicle · collision body");
                proxy.transform.SetParent(transform,false);
                var box=proxy.AddComponent<BoxCollider>();
                box.size=new Vector3(1.95f,1.3f,4.6f);
                box.center=Vector3.up*.68f;
                if (type>=0)
                {
                    box.size=fleet[type].bounds.size;
                    box.center=fleet[type].bounds.center;
                }
                var body=proxy.AddComponent<Rigidbody>();
                body.isKinematic=true;
                body.useGravity=false;
                var health=proxy.AddComponent<Health>();
                health.MaxHealth=270f;
                health.Restore(270f);
                proxy.AddComponent<Damageable>();
                vehicle=new HighwayVehicle {route=route,slot=slot,body=proxy.transform,health=health,type=type};
                health.OnDamaged+=(amount,source)=>{
                    if (source && source.GetComponentInParent<PlayerCharacterController>())
                        CitySecurityPatrol.ReportRoadCrime(proxy.transform.position);
                    Detach(vehicle,true,source && source.GetComponentInParent<PlayerCharacterController>());
                };
                if(type==-2) MarkCruiser(proxy.transform);
                nearby.Add(vehicle);
            }
            if (vehicle.detached) return;
            vehicle.seen=Time.frameCount;
            if (vehicle.speed>9f && speed<.5f && MarsInvasion.RaidTrafficAt(point))
            {
                Detach(vehicle,true);
                return;
            }
            vehicle.speed=speed;
            if(type<0)
            {
                if(!vehicle.body.TryGetComponent<PatrolTrafficSpeed>(out var state))
                    state=vehicle.body.gameObject.AddComponent<PatrolTrafficSpeed>();
                state.Stopped=speed<.25f;
            }
            vehicle.heading=heading;
            vehicle.body.SetPositionAndRotation(point,heading);
            if (type==4)
            {
                if (!vehicle.seat)
                {
                    bool motorbike=slot%2==0;
                    var patrol=Resources.Load<GameObject>(motorbike ? "WorldAdditions/xr7-shuttle-visual" : "WorldAdditions/helix-player-hovercraft");
                    if (patrol)
                    {
                        var shell=Instantiate(patrol,vehicle.body,false);
                        foreach(var script in shell.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled=false;
                        foreach(var collider in shell.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                        foreach(var camera in shell.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
                        foreach(var audio in shell.GetComponentsInChildren<AudioSource>(true)) audio.enabled=false;
                        foreach(var rigid in shell.GetComponentsInChildren<Rigidbody>(true))
                        {
                            rigid.isKinematic=true;
                            rigid.detectCollisions=false;
                        }
                        var craft=shell.GetComponent<FAHHoverbike>();
                        if (craft) vehicle.policePose=craft.DriverSeat;
                        else
                        {
                            var seat=new GameObject("Motorcycle saddle").transform;
                            seat.SetParent(shell.transform,false);
                            seat.localPosition=new Vector3(0,.84f,-.2f);
                            vehicle.policePose=new VehicleSeatPose {Seat=seat,LeftHand=new(-.32f,.22f,.48f),
                                RightHand=new(.32f,.22f,.48f),LeftFoot=new(-.3f,-.45f,.13f),RightFoot=new(.3f,-.45f,.13f)};
                        }
                        vehicle.seat=vehicle.policePose.Seat;
                        if (!roster) roster=FindAnyObjectByType<MarsUmaStreaming>();
                        if (roster && vehicle.seat)
                            vehicle.driver=roster.BoardDriver(vehicle.seat,CityStreet.District(point),officer:true,maleOfficer:motorbike);
                        var beacon=new GameObject("Police response beacon").AddComponent<Light>();
                        beacon.transform.SetParent(shell.transform,false);
                        beacon.transform.localPosition=new Vector3(0,1.35f,-1.2f);
                        beacon.range=5f;
                        beacon.intensity=2f;
                        beacon.color=Color.blue;
                    }
                }
                if (vehicle.seat && vehicle.driver)
                {
                    vehicle.driver.SeatDriver(vehicle.policePose,seatSolver);
                }
                return;
            }
            if (type>=0) return;
            if (!vehicle.shell && carModel && (point-viewer.position).sqrMagnitude<25f*25f)
                vehicle.shell=CarShell(vehicle.body,PaintIndex(type,slot));
            if (!vehicle.driver && (type==-2 || slot%3!=0 && (point-viewer.position).sqrMagnitude<28f*28f))
            {
                if (!roster) roster=FindAnyObjectByType<MarsUmaStreaming>();
                if (roster && !vehicle.seat)
                {
                    vehicle.seat=new GameObject("Driver position").transform;
                    vehicle.seat.SetParent(vehicle.body,false);
                    vehicle.seat.localPosition=CabinAnchor(-1f);
                    vehicle.seat.localScale=Vector3.one*.91f;
                    vehicle.driver=roster.BoardDriver(vehicle.seat,CityStreet.District(point),
                        officer:type==-2,maleOfficer:slot%6==4);
                }
            }
            if (vehicle.driver)
            {
                vehicle.driver.SeatDriver(MeridianTrafficCar.HighwayPose(vehicle.seat),seatSolver);
            }
            if (type==-2 || !viewer.gameObject.activeInHierarchy || (viewer.position-point).sqrMagnitude>25f) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame==true || Gamepad.current?.buttonWest.wasPressedThisFrame==true)
            {
                if (speed<3f) Detach(vehicle,false);
                return;
            }
            if (speed<.5f && vehicle.driver && !vehicle.stolen && Time.time>nextTheft &&
                activeBay && (activeBay.position-point).sqrMagnitude<144f &&
                !MarsInvasion.RaidTrafficAt(point) && !vehicle.detached && (point-viewer.position).sqrMagnitude>16f)
            {
                nextTheft=Time.time+85f;
                StartCoroutine(HighwayTheft(vehicle));
            }
        }

        IEnumerator HighwayTheft(HighwayVehicle vehicle)
        {
            if (!roster || !vehicle.body) yield break;
            var origin=vehicle.body.TransformPoint(-2.2f,0f,-3.3f);
            if (!UnityEngine.AI.NavMesh.SamplePosition(origin,out _,.45f,UnityEngine.AI.NavMesh.AllAreas))
                yield break;
            if (!Physics.Raycast(origin+Vector3.up,Vector3.down,out var ground,2.1f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || ground.normal.y<.7f) yield break;
            var actor=roster.BoardDriver(vehicle.seat,CityStreet.District(origin),true);
            if (!actor) yield break;
            actor.Disembark(ground.point,false,origin);
            var pedestrian=actor.GetComponent<MarsUmaCivilian>();
            if (pedestrian) pedestrian.enabled=false;
            vehicle.stolen=true;
            float start=Time.time;
            while (vehicle.body && !vehicle.detached && Time.time-start<2f)
            {
                var target=vehicle.body.TransformPoint(-1.6f,0f,.2f);
                actor.transform.position=Vector3.MoveTowards(actor.transform.position,target,Time.deltaTime*2.7f);
                if ((actor.transform.position-target).sqrMagnitude<.16f) break;
                yield return null;
            }
            if (!vehicle.body || vehicle.detached || vehicle.speed>2f)
            {
                actor.Depart(origin);
                yield break;
            }
            var exit=vehicle.body.TransformPoint(-1.8f,0f,1.9f);
            if (!vehicle.driver) { actor.Depart(origin); yield break; }
            vehicle.driver.Disembark(exit,true,vehicle.body.position);
            vehicle.driver=actor;
            actor.Board(vehicle.seat);
            MainHubGuard.ReportFromDriver(vehicle.body.position);
            session.Notify("Vehicle hijacked · Police responding");
        }

        void BuildFleet()
        {
            var colors = new[]{new Color(.23f,.51f,.63f), new Color(.73f,.48f,.19f),
                new Color(.84f,.87f,.88f),new Color(.24f,.32f,.22f),new Color(.13f,.22f,.33f)};
            for (int type=0; type<FleetKinds; type++)
            {
                var shell = new Geometry();
                var paint = colors[type];
                if (type==1 || type==3)
                {
                    var distant=new Geometry();
                    shell.Hauler(paint,type==1,false);
                    distant.Hauler(paint,type==1,true);
                    fleet[type]=shell.Finish(type==1 ? "Cargo hauler" : "Military transport");
                    fleet[type+FleetKinds]=distant.Finish(fleet[type].name+" distant");
                    meshes.Add(fleet[type]);
                    meshes.Add(fleet[type+FleetKinds]);
                    continue;
                }
                if (type==0 || type==2)
                {
                    shell.CoachBody(type==0 ? 11.6f : 6.7f,type==0 ? 3.15f : 2.67f,paint,type==0);
                    fleet[type]=shell.Finish(type==0 ? "Meridian electric bus" : "911 ambulance");
                    meshes.Add(fleet[type]);
                    continue;
                }
                // Distant patrol craft. Nearby patrols use the rideable prefab.
                const float length=5f, height=2.1f;
                shell.Box(new(0,.52f,0),new(2.22f,.48f,length),Steel);
                shell.Box(new(0,1.17f,0),new(2.16f,.98f,length-.15f),paint);
                shell.Box(new(0,1.67f,length*.5f-.85f),new(2.12f,1.55f,1.45f),paint);
                shell.Box(new(0,1.93f,length*.5f-.1f),new(1.95f,.8f,.08f),Asphalt);
                shell.Box(new(0,1.77f,-.76f),new(2.18f,height-1.6f,length-1.7f),paint);
                foreach (int side in new[]{-1,1})
                {
                    shell.Box(new(side*.77f,.95f,length*.5f),new(.5f,.14f,.08f),White);
                    shell.Box(new(side*.77f,.95f,-length*.5f),new(.5f,.14f,.08f),new Color(1f,.12f,.04f));
                    shell.Box(new(side*1.08f,1.94f,length*.5f-.8f),new(.08f,.75f,1.15f),Asphalt);
                    shell.Box(new(side*.74f,.23f,0),new(.53f,.18f,length-.7f),new Color(.16f,.79f,1f));
                    for(int panel=0; panel<(int)length-2; panel++)
                        shell.Box(new(side*1.1f,1.97f,-length*.5f+.55f+panel),new(.05f,.69f,.88f),
                            Steel);
                    shell.Box(new(side*.51f,2.55f,length*.5f-.84f),new(.89f,.16f,.34f),
                        side==1 ? Color.red : new Color(.13f,.57f,1f));
                }
                shell.Box(new(0,height-.15f,-.75f),new(2.2f,.25f,length-1.7f),paint);
                fleet[type] = shell.Finish("Patrol craft");
                meshes.Add(fleet[type]);
            }
        }

        struct Occupant
        {
            internal Route owner;
            internal int slot,lane;
            internal float station,length;
            internal static int Compare(Occupant a,Occupant b) =>
                a.lane==b.lane ? a.station.CompareTo(b.station) : a.lane.CompareTo(b.lane);
        }

        // Snapshot all lanes before moving anything. A vehicle belongs to its original
        // roster slot even after it takes an exit onto a different mainline.
        void MeasureGaps()
        {
            foreach(var road in routes) road.traffic.Clear();
            foreach(var owner in routes)
            {
                if(owner.distances==null) continue;
                for(int i=0;i<owner.distances.Length;i++)
                {
                    if(owner.removed.Contains(i)) continue;
                    owner.clearance[i]=float.PositiveInfinity;
                    var path=owner.path[i];
                    var car=new Occupant { owner=owner,slot=i,lane=owner.lane[i],
                        station=owner.distances[i],length=HalfLength(FleetType(owner,i)) };
                    path.traffic.Add(car);
                    if(!path.Ramp) continue;
                    // While the lanes overlap, the vehicle occupies both corridors.
                    if(car.station<42f)
                    {
                        car.lane=path.fromLane;
                        car.station=path.departure+Mathf.Sign(car.lane)*car.station;
                        path.source.traffic.Add(car);
                    }
                    else if(owner.admitted[i])
                    {
                        car.lane=path.toLane;
                        car.station=path.arrival-Mathf.Sign(car.lane)*(path.Length-car.station);
                        path.destination.traffic.Add(car);
                    }
                }
            }
            foreach(var path in routes)
            {
                var list=path.traffic;
                list.Sort(Occupant.Compare);
                for(int start=0,end;start<list.Count;start=end)
                {
                    end=start+1;
                    while(end<list.Count && list[end].lane==list[start].lane) end++;
                    for(int j=start;j<end;j++)
                    {
                        var car=list[j];
                        int sign=car.lane>0 ? 1 : -1;
                        int k=j+sign;
                        if(k<start || k>=end)
                        {
                            if(!path.closed || end-start==1) continue;
                            k=sign>0 ? start : end-1;
                        }
                        var leader=list[k];
                        float gap=(leader.station-car.station)*sign;
                        if(gap<0) gap+=path.Length;
                        car.owner.clearance[car.slot]=Mathf.Min(car.owner.clearance[car.slot],
                            gap-car.length-leader.length);
                    }
                }
            }
        }

        static bool GapAvailable(Route road,int lane,float station,float length)
        {
            foreach(var car in road.traffic)
            {
                if(car.lane!=lane) continue;
                float gap=Mathf.Abs(car.station-station);
                if(road.closed) gap=Mathf.Min(gap,road.Length-gap);
                if(gap<length+car.length+8f) return false;
            }
            return true;
        }

        void Advance(Route owner,int slot,Route path,int direction,float distance,float travel)
        {
            float next=distance+direction*travel;
            if(path.Ramp)
            {
                if(next<path.Length || !owner.admitted[slot])
                {
                    owner.distances[slot]=Mathf.Min(next,path.Length);
                    return;
                }
                owner.path[slot]=path.destination;
                owner.lane[slot]=path.toLane;
                owner.distances[slot]=path.arrival+Mathf.Sign(path.toLane)*(next-path.Length);
                owner.admitted[slot]=false;
                owner.nextExit[slot]=Time.time+25f;
                return;
            }
            owner.distances[slot]=Mathf.Repeat(next,path.Length);
            if(Time.time<owner.nextExit[slot] || travel<=0f) return;
            foreach(var ramp in path.exits)
            {
                if(owner.lane[slot]!=ramp.fromLane) continue;
                float ahead=(ramp.departure-distance)*direction;
                if(ahead<0 || ahead>travel || (slot/6+(int)(Time.time/45f))%3!=0 ||
                    !GapAvailable(ramp,1,0,HalfLength(FleetType(owner,slot)))) continue;
                owner.path[slot]=ramp;
                owner.lane[slot]=1;
                owner.distances[slot]=travel-ahead;
                break;
            }
        }

        HighwayVehicle interceptor;
        Transform pursuedDriver;
        float lostAt, nextDispatch, stalledSince;
        void DispatchPatrol()
        {
            var suspect=MeridianTrafficCar.ActiveStolenVehicle;
            if(!suspect || !CitySecurityPatrol.PursuingDriver(suspect.position) || suspect!=pursuedDriver)
            {
                interceptor=null;
                pursuedDriver=suspect;
                return;
            }
            if(interceptor!=null)
            {
                if(interceptor.detached || !interceptor.body || Time.time>lostAt)
                {interceptor=null;nextDispatch=Time.time+4;return;}
                var delta=suspect.position-interceptor.body.position;
                if(delta.sqrMagnitude<65f*65f && !Physics.Linecast(interceptor.body.position+Vector3.up*1.6f,
                    suspect.position+Vector3.up*1.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    lostAt=Time.time+8;
                if(interceptor.speed>1f)stalledSince=Time.time;
                if((delta.sqrMagnitude<14*14 || Time.time-stalledSince>2f) &&
                   suspect.GetComponent<MeridianTrafficCar>().StoppedForPolice &&
                   interceptor.speed<2 && interceptor.driver)
                {
                    Detach(interceptor,false);
                    session.Notify("Police · Officers approaching on foot");
                    interceptor=null;nextDispatch=Time.time+25;
                }
                return;
            }
            if(Time.time<nextDispatch)return;
            nextDispatch=Time.time+.5f;
            float nearest=65f;
            foreach(var unit in nearby)
            {
                if(unit.type!=-2 || !unit.body || !unit.driver || unit.detached)continue;
                var delta=suspect.position-unit.body.position;
                if(Mathf.Abs(delta.y)>12 || delta.magnitude>=nearest || Vector3.Dot(delta,unit.body.forward)<0 ||
                    Vector3.Dot(suspect.forward,unit.body.forward)<.55f)continue;
                interceptor=unit;nearest=delta.magnitude;
            }
            if(interceptor!=null)
            {
                lostAt=Time.time+8;
                stalledSince=Time.time;
                session.Notify("Police interceptor · Pull over");
            }
        }

        void LateUpdate()
        {
            if (!viewer || parts.Count==0 || !SystemInfo.supportsInstancing) return;
            if (MarsInvasion.SuppressSurfaceWeather)
            {
                foreach (var proxy in nearby)
                    if (proxy.body && !proxy.detached) Destroy(proxy.body.gameObject);
                nearby.Clear();
                return;
            }
            visible=0;
            fleetCount=0;
            bool airCombat=MarsInvasion.CityAirCombat;
            float displayRange=airCombat ? 125f : 290f;
            var eye=Camera.main;
            var position=eye ? eye.transform.position : viewer.position;
            if (eye) GeometryUtility.CalculateFrustumPlanes(eye,frustum);
            DispatchPatrol();
            MeasureGaps();
            foreach (var route in routes)
            {
                if (route.distances==null) continue;
                for (int i=0;i<route.distances.Length;i++)
                {
                    if (route.removed.Contains(i)) continue;
                    var path=route.path[i];
                    int direction=route.lane[i]>0 ? 1 : -1;
                    int lane=Mathf.Abs(route.lane[i])-1;
                    float distance=route.distances[i];
                    int index=path.stations.BinarySearch(distance);
                    if (index<0) index=~index-1;
                    index=Mathf.Clamp(index,0,path.points.Count-2);
                    Vector3 a=path.points[index], b=path.points[index+1];
                    float t=Mathf.InverseLerp(path.stations[index],path.stations[index+1],distance);
                    Vector3 forward=(b-a).normalized;
                    float lateral=path.Ramp ? 0f : direction*(lane+.5f)*3.65f;
                    Vector3 point=Vector3.Lerp(a,b,t);
                    Vector3 side=Vector3.Lerp(path.Side(index),path.Side(index+1),t).normalized;
                    point+=side*lateral;
                    int type=FleetType(route,i);
                    float halfLength=HalfLength(type);
                    float clearance=route.clearance[i];
                    float speed=path.Ramp ? 15f : type>=0 ? 17f : 23f-lane*2f;
                    if(interceptor!=null && interceptor.route==route && interceptor.slot==i && pursuedDriver)
                    {
                        float pursuitGap=Vector3.Dot(pursuedDriver.position-point,forward*direction);
                        speed=Mathf.Clamp((pursuitGap-7f)*1.6f,0,path.Ramp?17f:34f);
                    }
                    if(path.Ramp && !route.admitted[i] && path.Length-distance<58f)
                    {
                        float station=path.arrival-Mathf.Sign(path.toLane)*(path.Length-distance);
                        if(GapAvailable(path.destination,path.toLane,station,halfLength))
                            route.admitted[i]=true;
                        else clearance=Mathf.Min(clearance,path.Length-distance-39f);
                    }
                    bool raid=MarsInvasion.RaidTrafficAt(point);
                    if(raid && type!=3 && type!=4) speed=Mathf.Min(speed,8f);
                    if(controlledBay && direction==1 && path==routes[0])
                        speed=FollowDistance(point,forward*direction,controlledBay,speed,13f);
                    speed=Mathf.Min(speed,Mathf.Max(0f,(clearance-2.5f)*1.25f));
                    var driver=OpeningRider ? OpeningRider : viewer;
                    var tracked=nearby.Find(v=>v.route==route && v.slot==i);
                    if (tracked!=null && tracked.stolen && Time.time<=nextTheft-83f)
                        speed=0f;
                    speed=FollowDistance(point,forward*direction,driver,speed);
                    speed=FollowDistance(point,forward*direction,ally,speed);
                    var driven=MeridianTrafficCar.ActiveStolenVehicle;
                    if (driven)
                        speed=FollowDistance(point+forward*direction*halfLength,forward*direction,driven,speed,2.7f);
                    speed=FollowDistance(point,forward*direction,FAHHoverbike.PlayerRide?.transform,speed);
                    if (!OpeningRider && (position-point).sqrMagnitude<95f*95f &&
                        Physics.Raycast(point+Vector3.up*.68f+forward*direction*(halfLength+.25f),forward*direction,
                            out var obstacle,24f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                        obstacle.collider.GetComponentInParent<VehicleIntegrity>())
                        speed=Mathf.Min(speed,Mathf.Max(0f,(obstacle.distance-3f)*1.2f));
                    speed=Mathf.MoveTowards(route.speeds[i],speed,Time.deltaTime*(speed<route.speeds[i] ? 24f : 9f));
                    var gap=driver.position-point;
                    var heading=Quaternion.LookRotation(forward*direction,Vector3.Cross(forward,side));
                    float travel=Mathf.Min(speed*Time.deltaTime,Mathf.Max(0f,clearance-1.5f));
                    if (travel>0f && (position-point).sqrMagnitude<75f*75f)
                        travel=LimitTravel(point,heading,halfLength,travel,tracked);
                    speed=Time.deltaTime>0f ? travel/Time.deltaTime : 0f;
                    route.speeds[i]=speed;
                    if ((position-point).sqrMagnitude<68f*68f && (!OpeningRider || gap.sqrMagnitude>25f))
                    {
                        TrackVehicle(route,i,point,heading,speed,type);
                        if (route.removed.Contains(i)) continue;
                    }
                    Advance(route,i,path,direction,distance,travel);
                    if ((position-point).sqrMagnitude>displayRange*displayRange ||
                        (eye && !GeometryUtility.TestPlanesAABB(frustum,new Bounds(point,Vector3.one*10f))) ||
                        (OpeningRider && gap.sqrMagnitude<25f)) continue;
                    if (type==4 && nearby.Exists(v=>v.route==route && v.slot==i && v.seat)) continue;
                    if ((position-point).sqrMagnitude < 85f*85f)
                    {
                        // Follow the deck pitch and clear the raised lane markings.
                        contacts[contactCount++] = Matrix4x4.TRS(point+heading*Vector3.up*.055f,heading,
                            new Vector3(type<0 ? 1.24f : 1.52f,1f,halfLength*1.14f));
                        if (contactCount==contacts.Length) DrawContacts();
                    }
                    if (type>=0)
                    {
                        fleetTypes[fleetCount]=fleet[type+FleetKinds] && (point-position).sqrMagnitude>95f*95f
                            ? type+FleetKinds : type;
                        fleetMatrices[fleetCount++]=Matrix4x4.TRS(point,heading,Vector3.one);
                        if (fleetCount==fleetMatrices.Length) DrawTraffic();
                        continue;
                    }
                    if (tracked!=null && tracked.shell || tracked==null && nearby.Exists(v=>v.route==route && v.slot==i && v.shell)) continue;
                    float scale = 1f;
                    carColors[visible]=PaintIndex(type,i);
                    traffic[visible++]=Matrix4x4.TRS(point,heading,
                        new Vector3(1f,scale,scale));
                    if(type==-2 && (tracked==null || tracked.seen!=Time.frameCount) &&
                        (position-point).sqrMagnitude>=68f*68f)
                        distantPatrol[patrolCount++]=traffic[visible-1];
                    if (visible==traffic.Length) DrawTraffic();
                }
            }
            DrawTraffic();
            for(int i=nearby.Count-1;i>=0;i--)
            {
                var vehicle=nearby[i];
                if (vehicle.seen==Time.frameCount && !vehicle.detached) continue;
                if (vehicle.body) Destroy(vehicle.body.gameObject);
                nearby.RemoveAt(i);
            }
        }

        void DrawContacts()
        {
            if (contactCount==0) return;
            Graphics.DrawMeshInstanced(contactMesh,0,contactMaterial,contacts,contactCount,null,
                ShadowCastingMode.Off,false,0,null,LightProbeUsage.Off);
            contactCount=0;
        }

        void DrawTraffic()
        {
            DrawContacts();
            if(patrolCount>0)
            {
                if(!policeTrim) BuildPoliceTrim();
                Graphics.DrawMeshInstanced(policeTrim,0,thrustMaterial,distantPatrol,patrolCount,null,
                    ShadowCastingMode.On,true);
                patrolCount=0;
            }
            if (fleetCount>0)
            {
                for (int type=0; type<fleet.Length; type++)
                {
                    int count=0;
                    for (int i=0;i<fleetCount;i++)
                        if (fleetTypes[i]==type) partMatrices[count++]=fleetMatrices[i];
                    if (count>0 && fleet[type]) Graphics.DrawMeshInstanced(fleet[type],0,thrustMaterial,partMatrices,count,
                        null,ShadowCastingMode.On,true);
                }
                fleetCount=0;
            }
            if (visible==0) return;
            foreach (var part in parts)
            {
                for (int i=0;i<visible;i++) partMatrices[i]=traffic[i]*part.offset;
                int count=Mathf.Min(part.mesh.subMeshCount,part.materials.Length);
                for (int slot=0;slot<count;slot++)
                {
                    var finish=part.materials[slot];
                    if (!finish || !finish.shader.isSupported) continue;
                    if(bodyFinishes.Count>0 && finish.name.StartsWith("Phoenix GT"))
                    {
                        for(int color=0;color<bodyFinishes.Count;color++)
                        {
                            int cars=0;
                            for(int i=0;i<visible;i++)
                                if(carColors[i]==color) partMatrices[cars++]=traffic[i]*part.offset;
                            if(cars>0) Graphics.DrawMeshInstanced(part.mesh,slot,bodyFinishes[color],partMatrices,cars,
                                null,ShadowCastingMode.On,true);
                        }
                        for(int i=0;i<visible;i++) partMatrices[i]=traffic[i]*part.offset;
                        continue;
                    }
                    Graphics.DrawMeshInstanced(part.mesh,slot,finish,partMatrices,visible,null,
                        ShadowCastingMode.On,true);
                }
            }
            visible=0;
        }

        void OnDestroy()
        {
            foreach(var kit in streetKits) if(kit) Destroy(kit);
            foreach(var pair in originalTerrain)
                if(pair.Key && pair.Key.sharedMaterial==regolith) pair.Key.sharedMaterial=pair.Value;
            if(regolith) Destroy(regolith);
            foreach (var wall in openedWalls) if (wall) wall.enabled=true;
            foreach(var pair in mountainMeshes)
                if (pair.Key && meshes.Contains(pair.Key.sharedMesh))
                    pair.Key.GetComponent<MeshFilter>().sharedMesh=pair.Key.sharedMesh=pair.Value;
            foreach(var collider in surveyColliders) if (collider) Destroy(collider);
            foreach (var mesh in meshes) Destroy(mesh);
            foreach (var material in trafficPaint) Destroy(material);
            if (thrustMaterial) Destroy(thrustMaterial);
            if (contactMaterial) Destroy(contactMaterial);
        }
    }
}
