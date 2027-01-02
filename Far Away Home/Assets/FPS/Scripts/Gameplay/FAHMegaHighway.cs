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
            if (!route.closed || slot % 3 != 2) return -1;
            int group = slot / 6 % 18;
            return group < 3 ? 3 : group == 4 ? 4 : group == 6 ? 2 : group % 4 == 0 ? 0 : group % 3 == 0 ? 1 : -1;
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
                if (!hit || !hit.attachedRigidbody || tracked != null && hit.attachedRigidbody.transform == tracked.body) continue;
                if (hit.GetComponentInParent<VehicleIntegrity>() || hit.GetComponentInParent<MeridianTrafficCar>())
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
        Material glassDeck;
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
        readonly Mesh[] fleet = new Mesh[5];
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
        readonly Matrix4x4[] thrusters = new Matrix4x4[512];
        Mesh thrustMesh;
        Material thrustMaterial;
        int airborne;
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
            internal int[] mergedLanes;
            internal float[] turnaround;
            internal float[] mergeTime;
            internal Quaternion[] mergeHeading;
            internal int startJoin=-1, endJoin=-1;
            internal readonly HashSet<int> tunnel = new();
            internal readonly HashSet<int> removed = new();
            internal int flightStart = -1, flightEnd = -1;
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
            glassDeck=new Material(surface) { renderQueue=2990 };
            glassDeck.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glassDeck.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            contactMaterial = new Material(glassDeck) { enableInstancing=true, renderQueue=2995 };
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
            var jets = new Geometry();
            foreach (int side in new[]{-1,1})
            {
                jets.Box(new(side*.65f,.14f,-1.45f),new(.38f,.16f,.52f),Steel);
                jets.Box(new(side*.65f,.04f,-1.45f),new(.31f,.06f,.43f),White);
                jets.Box(new(side*.65f,-.21f,-1.45f),new(.11f,.45f,.13f),new Color(.25f,.85f,1f));
            }
            thrustMesh = jets.Finish("Flight thrusters");
            meshes.Add(thrustMesh);
            thrustMaterial = new Material(surface) { enableInstancing=true };
            thrustMaterial.SetFloat("_Fleet",1f);
            yield return null;
            var ring=BuildRing();
            foreach (var home in FindObjectsByType<AtlantisFamilyTower>())
                foreach (var facade in home.GetComponentsInChildren<MeshRenderer>())
                    if (facade.bounds.size.y>25f && !facade.GetComponent<Collider>()) towerBounds.Add(facade.bounds);
            foreach(var rock in FindObjectsByType<MeshFilter>())
            {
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
            OpenReturnCrossing(ring);
            BuildConnections(ring);
            BuildTowerPassage(ring);
            BuildFleet();
            foreach (var route in routes)
            {
                int lanes = route.lanes * 2;
                route.distances = new float[Mathf.Max(1, Mathf.FloorToInt(route.Length / 48f)) * lanes];
                route.speeds = new float[route.distances.Length];
                route.mergedLanes = new int[route.distances.Length];
                route.turnaround = new float[route.distances.Length];
                route.mergeTime = new float[route.distances.Length];
                route.mergeHeading = new Quaternion[route.distances.Length];
                for (int i=0;i<route.distances.Length;i++)
                    route.distances[i] = route.Length * (i + .5f) / route.distances.Length;
                if (!route.closed)
                {
                    route.startJoin = FindJoin(ring,route.points[0]);
                    route.endJoin = FindJoin(ring,route.points[route.points.Count-1]);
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
                var gate = new Geometry();
                gate.Box(new(6.1f,.65f,0),new(11.9f,1.3f,.35f),Steel);
                gate.Box(new(6.1f,1.1f,-.2f),new(11.9f,.14f,.08f),Color.red);
                var barrier = Surface("Emergency barrier",gate);
                barrier.transform.SetParent(site,false);
                barrier.AddComponent<BoxCollider>().size = new Vector3(11.9f,1.3f,.35f);
                barrier.GetComponent<BoxCollider>().center = new Vector3(6.1f,.65f,0);
                barrier.SetActive(false);
                barriers.Add(barrier);
                CityDistrictAmenities.Label(site,"SERVICE",new(13.6f,2.4f,-.7f),2f);
                CityDistrictAmenities.Label(site,"OPEN",new(13.6f,1.9f,-.7f),1.6f);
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
                if (!InHelixPassage(p,24f) && GroundHeight(p,route.Side(i),13.5f,out float floor))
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
            if (hasHelixPassage)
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
                var a=ring.points[i];
                var b=ring.points[i+1];
                var sideA=ring.Side(i);
                var sideB=ring.Side(i+1);
                Vector3 A(float x,float y)=>a+sideA*x+Vector3.up*y;
                Vector3 B(float x,float y)=>b+sideB*x+Vector3.up*y;
                passage.Face(A(-14f,10f),B(-14f,10f),B(14f,10f),A(14f,10f),Concrete);
                foreach(int side in new[]{-1,1})
                {
                    float edge=side*14f;
                    passage.Face(A(edge,-2f),B(edge,-2f),B(edge,10f),A(edge,10f),Steel);
                    lining.Face(A(edge-side*.04f,4f),B(edge-side*.04f,4f),B(edge-side*.04f,4.24f),A(edge-side*.04f,4.24f),Amber);
                    lining.Face(A(edge-side*.08f,8.5f),B(edge-side*.08f,8.5f),B(edge-side*.08f,8.8f),A(edge-side*.08f,8.8f),White);
                }
                if (!openings.Contains(i-1) || !openings.Contains(i+1))
                {
                    bool exit=openings.Contains(i-1);
                    var end=exit ? b : a;
                    var right=exit ? sideB : sideA;
                    var portal = end+Vector3.up*10.4f;
                    lining.Face(portal-right*14f,portal+right*14f,portal+right*14f+Vector3.up,portal-right*14f+Vector3.up,Concrete);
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
        void OpenReturnCrossing(Route ring)
        {
            foreach(var wall in FindObjectsByType<BoxCollider>())
            {
                if (!wall.enabled || (wall.name!="North boundary" && wall.name!="Lake outer east boundary")) continue;
                var bounds=wall.bounds;
                bool east=wall.name=="Lake outer east boundary";
                var axis=east ? Vector3.forward : Vector3.right;
                var normal=east ? Vector3.right : Vector3.forward;
                var opening=new Bounds();
                bool crosses=false;
                foreach(var point in ring.points)
                {
                    if (Mathf.Abs(Vector3.Dot(point-bounds.center,normal))>Vector3.Dot(bounds.extents,normal)+14f ||
                        Mathf.Abs(Vector3.Dot(point-bounds.center,axis))>Vector3.Dot(bounds.extents,axis)+14f) continue;
                    if (!crosses) opening=new Bounds(point,Vector3.zero);
                    else opening.Encapsulate(point);
                    crosses=true;
                }
                if (!crosses) continue;
                float left=Vector3.Dot(bounds.min,axis), right=Vector3.Dot(bounds.max,axis);
                float from=Vector3.Dot(opening.min,axis)-16f, to=Vector3.Dot(opening.max,axis)+16f;
                void Section(float x0,float x1,float y0,float y1)
                {
                    if(x1<=x0 || y1<=y0) return;
                    var section=new GameObject("Expressway boundary").transform;
                    section.SetParent(transform,false);
                    section.gameObject.layer=wall.gameObject.layer;
                    section.position=normal*Vector3.Dot(bounds.center,normal)+axis*((x0+x1)*.5f)+Vector3.up*((y0+y1)*.5f);
                    section.gameObject.AddComponent<BoxCollider>().size=axis*(x1-x0)+normal*Vector3.Dot(bounds.size,normal)+Vector3.up*(y1-y0);
                }
                Section(left,from,bounds.min.y,bounds.max.y);
                Section(to,right,bounds.min.y,bounds.max.y);
                Section(from,to,bounds.min.y,opening.min.y-4f);
                Section(from,to,opening.max.y+16f,bounds.max.y);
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
                    if (ring.points.Exists(p=>bounds.Contains(p))) continue;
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

        static int FindJoin(Route ring, Vector3 point)
        {
            if (!ring.junctions.Contains(point)) return -1;
            int best = 0;
            float nearest = float.MaxValue;
            for (int i=0;i<ring.points.Count-1;i++)
            {
                float range = (ring.points[i]-point).sqrMagnitude;
                if (range >= nearest) continue;
                best = i;
                nearest = range;
            }
            return best;
        }

        void BuildConnections(Route ring)
        {
            // Street links are two-way. The ridge tunnel stays open beneath the expressway.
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
                new(420,85,-91),Junction(ring,365,-72,-10));
            Road(1,true,new(1130,-5.95f,252),new(1160,-3,264),new(1220,6,283),
                new(1300,19,259),new(1390,31,176),new(1420,44,77),new(1400,55,-9),
                Junction(ring,1340,-72,-10));
            Road(2,false,Junction(ring,815,-72,-10),new(866,65,-49),new(922,75,5),
                new(1000,83,64),new(1082,85,94),new(1170,80,74),new(1240,72,12),
                Junction(ring,1310,-72,-10));
            Road(1,true,Junction(ring,835,-72,10),new(881,68,-110),new(955,76,-169),
                new(1060,78,-160),new(1160,68,-106),Junction(ring,1230,-72,10));
            Road(1,true,new(2326,45.96f,1700),new(2270,50,1700),new(2200,57,1730),
                new(2140,68,1810),new(2085,82,1870),new(2030,96,1890),
                Junction(ring,1970,1940,8));
            Road(1,true,new(2326,45.96f,1700),new(2280,50,1690),new(2210,61,1630),
                new(2175,72,1540),new(2195,84,1440),new(2270,99,1370),
                Junction(ring,2370,1370,8));
            foreach (var route in routes)
            {
                if (route==ring) continue;
                // Let each connection meet the final height of the surveyed ring.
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
                FindFlightLink(route);
                for (int i=1;i<route.points.Count;i++)
                    route.stations[i]=route.stations[i-1]+Vector3.Distance(route.points[i],route.points[i-1]);
            }
        }

        // A roof near a street entrance can force the first or last span almost vertical.
        // Keep the street and elevated landing surfaces, and fly across the gap.
        static void FindFlightLink(Route route)
        {
            int first = -1, last = -1;
            for (int i=0;i<route.points.Count-1;i++)
            {
                var span = route.points[i+1]-route.points[i];
                if (Mathf.Abs(span.y) <= Vector2.Distance(Vector2.zero,new Vector2(span.x,span.z))*.24f) continue;
                if (first < 0) first = i;
                last = i+1;
            }
            if (first < 0) return;
            var landing = route.points[0];
            var heading = Vector3.ProjectOnPlane(route.points[1]-landing,Vector3.up).normalized;
            if (first==0 && heading.sqrMagnitude>.5f)
            {
                // Add a level run on the street side of a blocked ramp.
                for (int i=1;i<=5;i++)
                {
                    var pad=landing-heading*(i*4f);
                    var side=Vector3.Cross(Vector3.up,heading);
                    for(int edge=-1;edge<=1;edge++)
                    {
                        var origin=pad+side*(edge*4.75f)+Vector3.up*2.5f;
                        if(Physics.Raycast(origin,Vector3.down,out var ground,4f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                            ground.normal.y>.65f && !ground.collider.attachedRigidbody)
                            pad.y=Mathf.Max(pad.y,ground.point.y+.06f);
                    }
                    route.points.Insert(0,pad);
                    route.stations.Insert(0,route.stations[0]-4f);
                }
                first+=5;
                last+=5;
                for (int i=0;i<route.stations.Count;i++) route.stations[i]+=20f;
            }
            float start = route.stations[first], end = route.stations[last];
            while (first>5 && start-route.stations[first]<22f) first--;
            while (last<route.points.Count-1 && route.stations[last]-end<42f) last++;
            route.flightStart=first;
            route.flightEnd=last;
        }

        static void FlightPose(Route route, float distance, ref Vector3 point, ref Vector3 forward)
        {
            int first=route.flightStart, last=route.flightEnd;
            float t=Mathf.InverseLerp(route.stations[first],route.stations[last],distance);
            forward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
            if (forward.sqrMagnitude<.5f) forward=Vector3.Cross(route.Side(first),Vector3.up);
            point.y+=Mathf.Sin(t*Mathf.PI)*Mathf.Sin(t*Mathf.PI)*8f;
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

            internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, bool windows=false)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int i=0;i<4;i++) colors.Add(tint);
                float width = windows ? Vector3.Distance(a,b)/3.2f : 0f;
                float height = windows ? Vector3.Distance(b,c)/3.5f : 0f;
                if (tint.r==Asphalt.r && tint.g==Asphalt.g && tint.b==Asphalt.b)
                    for (int i=0;i<4;i++) uv.Add(Vector2.left);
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
                        Face(At(a,false),At(b,false),At(b,true),At(a,true),lower.color);
                        if (band==bands.Length-1)
                            Face(At(a,true),At(b,true),new(0,height,0),new(0,height,0),paint);
                    }
                }
                foreach(int side in new[]{-1,1})
                {
                    float x=side*1.14f;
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

            internal Mesh Finish(string label)
            {
                var mesh = new Mesh { name=label };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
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
            bool hasGlass = false;
            var trim = new Geometry();
            float half = route.lanes*3.65f + 1.1f;
            for (int i=start; i<end; i++)
            {
                if (i>=route.flightStart && i<route.flightEnd) continue;
                Vector3 a=route.points[i], b=route.points[i+1];
                Vector3 x=route.Side(i), y=route.Side(i+1);
                Vector3 A(float offset,float rise) => a+x*offset+Vector3.up*rise;
                Vector3 B(float offset,float rise) => b+y*offset+Vector3.up*rise;
                void Strip(float left,float right,float height,Color tint)
                {
                    trim.Face(A(left,height),B(left,height),B(right,height),A(right,height),tint);
                }
                bool cityGlass=route.closed && a.x>810f && a.x<1380f && Mathf.Abs(a.z+72f)<100f;
                var pavement=Asphalt;
                pavement.a=cityGlass ? .78f : 1f;
                hasGlass |= cityGlass;
                deck.Face(A(-half,0),B(-half,0),B(half,0),A(half,0),pavement);
                if (!cityGlass)
                    trim.Face(A(half,-1.2f),B(half,-1.2f),B(-half,-1.2f),A(-half,-1.2f),Steel);
                else
                {
                    Strip(-half,-half+.55f,.015f,Steel);
                    Strip(half-.55f,half,.015f,Steel);
                }
                Strip(-.09f,.09f,.025f,Amber);
                if (i%6==0)
                    trim.Face(A(-half,.011f),Vector3.Lerp(A(-half,.011f),B(-half,.011f),.025f),
                        Vector3.Lerp(A(half,.011f),B(half,.011f),.025f),A(half,.011f),Steel);
                if (route.flightStart>=0 && (Mathf.Abs(i-route.flightStart)<=3 || Mathf.Abs(i-route.flightEnd)<=3))
                {
                    Strip(-half+.5f,-half+.72f,.04f,Amber);
                    Strip(half-.72f,half-.5f,.04f,Amber);
                    if (i==route.flightEnd || i==route.flightStart-1)
                        trim.Face(A(-half,.04f),Vector3.Lerp(A(-half,.04f),B(-half,.04f),.15f),
                            Vector3.Lerp(A(half,.04f),B(half,.04f),.15f),A(half,.04f),Amber);
                }
                for (int side=-1;side<=1;side+=2)
                {
                    float edge=side*half;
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
                    if (!route.closed && (route.stations[i]<24f || route.Length-route.stations[i]<24f)) continue;
                    if (route.junctions.Exists(join=>(join-a).sqrMagnitude<35f*35f)) continue;
                    float inside=edge-side*.34f;
                    if (side<0) deck.Face(B(inside,0),A(inside,0),A(inside,1),B(inside,1),Concrete);
                    else deck.Face(A(inside,0),B(inside,0),B(inside,1),A(inside,1),Concrete);
                    Strip(Mathf.Min(inside,edge),Mathf.Max(inside,edge),1f,Concrete);
                    if (i%4==0) Strip(inside-.08f,inside+.08f,1.02f,Amber);
                }
                if (i%8!=0 || route.stations[i]<35f || route.Length-route.stations[i]<35f || InHelixPassage(a,25f)) continue;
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
            if (hasGlass) part.GetComponent<MeshRenderer>().sharedMaterial=glassDeck;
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
                        if(slots[i].name.StartsWith("Phoenix GT"))
                        {
                            foreach(var color in new[]{new Color(.19f,.32f,.48f),new Color(.63f,.68f,.71f),
                                new Color(.22f,.24f,.27f),new Color(.67f,.33f,.21f)})
                            {
                                var paint=new Material(finish) { enableInstancing=true };
                                paint.SetColor("_BaseColor",color);
                                paint.SetColor("_Color",color);
                                paint.SetColor("_EmissionColor",Color.black);
                                bodyFinishes.Add(paint);
                                trafficPaint.Add(paint);
                            }
                        }
                    }
                    slots[i]=finish;
                }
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
                var path = left.route.mergedLanes[left.slot] != 0 ? routes[0] : left.route;
                int index = path.stations.BinarySearch(left.route.distances[left.slot]);
                if (index < 0) index = ~index - 1;
                var respawn = path.points[Mathf.Clamp(index, 0, path.points.Count - 1)];
                if (Time.time - left.since < 45f || (viewer.position - respawn).sqrMagnitude < 120f * 120f ||
                    left.car && (viewer.position - left.car.transform.position).sqrMagnitude < 120f * 120f) continue;
                if (left.car) Destroy(left.car.gameObject);
                left.route.speeds[left.slot] = 0f;
                left.route.removed.Remove(left.slot);
                leftCars.RemoveAt(i);
            }
        }

        MeridianTrafficCar MakeCar(Vector3 point, Quaternion rotation,bool owned)
        {
            if (!carModel) return null;
            var root=new GameObject(owned ? "Personal expressway car" : "Expressway traffic car");
            root.transform.SetParent(transform,false);
            root.transform.SetPositionAndRotation(point,rotation);
            var visual=Instantiate(carModel,root.transform,false);
            visual.transform.localScale=carOffset.lossyScale;
            visual.transform.localPosition=carOffset.GetColumn(3);
            var box=root.AddComponent<BoxCollider>();
            box.center=new Vector3(0,.65f,0);
            box.size=new Vector3(1.95f,1.3f,4.5f);
            root.AddComponent<Rigidbody>();
            void Seat(string label,float x)
            {
                var anchor=new GameObject(label).transform;
                anchor.SetParent(root.transform,false);
                anchor.localPosition=new Vector3(x,.34f-VehicleSeatPose.CarSeatDrop,-.25f);
                anchor.localScale=Vector3.one*.91f;
            }
            Seat("CyberSoldier driver seat",-.43f);
            Seat("Companion front passenger seat",.43f);
            var car=root.AddComponent<MeridianTrafficCar>();
            car.ExpresswayVehicle=true;
            car.ExpresswayOwned=owned;
            return car;
        }

        void Update()
        {
            if (!session || !session.Player || !viewer || Time.timeScale<=0f) return;
            ClearLeftCars();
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
                personalCar.transform.SetPositionAndRotation(location,rotation);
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

        void Detach(HighwayVehicle vehicle, bool collision)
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
            var car=MakeCar(vehicle.body.position,vehicle.heading,false);
            if (!car) return;
            if (vehicle.driver) car.AssignHighwayDriver(vehicle.driver);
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
            else car.TryExpresswayEntry(session.Player);
        }

        void TrackVehicle(Route route,int slot,Vector3 point,Quaternion heading,float speed,int type)
        {
            var vehicle=nearby.Find(v=>v.route==route && v.slot==slot);
            if (vehicle==null)
            {
                if (nearby.Count>=18 && (point-viewer.position).sqrMagnitude>144f) return;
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
                    Detach(vehicle,true);
                };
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
            if (!vehicle.driver && slot%3!=0 && (point-viewer.position).sqrMagnitude<28f*28f)
            {
                if (!roster) roster=FindAnyObjectByType<MarsUmaStreaming>();
                if (roster && !vehicle.seat)
                {
                    vehicle.seat=new GameObject("Driver position").transform;
                    vehicle.seat.SetParent(vehicle.body,false);
                    vehicle.seat.localPosition=new Vector3(-.43f,.34f-VehicleSeatPose.CarSeatDrop,-.25f);
                    vehicle.seat.localScale=Vector3.one*.91f;
                    vehicle.driver=roster.BoardDriver(vehicle.seat,CityStreet.District(point));
                }
            }
            if (vehicle.driver)
            {
                vehicle.driver.SeatDriver(MeridianTrafficCar.HighwayPose(vehicle.seat),seatSolver);
            }
            if (!viewer.gameObject.activeInHierarchy || (viewer.position-point).sqrMagnitude>25f) return;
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
            for (int type=0; type<fleet.Length; type++)
            {
                var shell = new Geometry();
                float length = type==0 ? 9f : type==1 || type==3 ? 7f : 5f;
                float height = type==0 || type==1 ? 2.8f : 2.1f;
                var paint = colors[type];
                if (type==0 || type==2)
                {
                    shell.CoachBody(type==0 ? 11.6f : 6.7f,type==0 ? 3.15f : 2.67f,paint,type==0);
                    fleet[type]=shell.Finish(type==0 ? "Meridian electric bus" : "911 ambulance");
                    meshes.Add(fleet[type]);
                    continue;
                }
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
                            type==0 ? Asphalt : Steel);
                    if (type==2 || type==4)
                        shell.Box(new(side*.51f,2.55f,length*.5f-.84f),new(.89f,.16f,.34f),
                            side==1 ? Color.red : new Color(.13f,.57f,1f));
                    if (type==2)
                    {
                        shell.Box(new(side*1.15f,1.24f,0),new(.04f,.6f,.19f),Color.red);
                        shell.Box(new(side*1.15f,1.24f,0),new(.04f,.19f,.6f),Color.red);
                    }
                }
                shell.Box(new(0,height-.15f,-.75f),new(2.2f,.25f,length-1.7f),paint);
                fleet[type] = shell.Finish(new[]{"Transit bus","Cargo hauler","Ambulance","Military transport","Patrol craft"}[type]);
                meshes.Add(fleet[type]);
            }
        }

        bool ClearTurn(Route route,int slot,float station)
        {
            if (route.closed || route.lanes!=1 || route.mergedLanes[slot]!=0) return false;
            for(int j=0;j<route.distances.Length;j++)
            {
                if (j==slot || route.removed.Contains(j) || route.mergedLanes[j]!=0) continue;
                if (Mathf.Abs(route.distances[j]-station)<36f) return false;
            }
            return true;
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
            foreach (var route in routes)
            {
                if (route.distances==null) continue;
                for (int i=0;i<route.distances.Length;i++)
                {
                    if (route.removed.Contains(i)) continue;
                    int lane=i%(route.lanes*2);
                    int direction=lane<route.lanes ? 1 : -1;
                    if (route.turnaround[i]<0f) direction=-direction;
                    var path = route;
                    if (route.mergedLanes[i]!=0)
                    {
                        path=routes[0];
                        direction=route.mergedLanes[i];
                        lane=direction>0 ? 2 : 5;
                    }
                    float distance=route.distances[i];
                    int index=path.stations.BinarySearch(distance);
                    if (index<0) index=~index-1;
                    index=Mathf.Clamp(index,0,path.points.Count-2);
                    Vector3 a=path.points[index], b=path.points[index+1];
                    float t=Mathf.InverseLerp(path.stations[index],path.stations[index+1],distance);
                    Vector3 forward=(b-a).normalized;
                    float lateral=direction*(lane%path.lanes+.5f)*3.65f;
                    Vector3 point=Vector3.Lerp(a,b,t);
                    bool flying=index>=path.flightStart && index<path.flightEnd;
                    if (flying) FlightPose(route,distance,ref point,ref forward);
                    Vector3 side = flying ? Vector3.Cross(Vector3.up,forward).normalized :
                        Vector3.Lerp(path.Side(index),path.Side(index+1),t).normalized;
                    point+=side*lateral;
                    if (airCombat && (point-position).sqrMagnitude>displayRange*displayRange) continue;
                    int type=FleetType(route,i);
                    float halfLength=HalfLength(type);
                    float clearance=float.PositiveInfinity;
                    float speed=path.feeder ? 13f : type>=0 ? 17f : 23f-lane%path.lanes*2f;
                    if (flying)
                    {
                        float remaining=direction>0 ? route.stations[route.flightEnd]-distance :
                            distance-route.stations[route.flightStart];
                        speed=Mathf.Lerp(6f,13f,Mathf.InverseLerp(0f,24f,remaining));
                    }
                    bool raid=MarsInvasion.RaidTrafficAt(point);
                    if (raid && !flying && i%4==1 && route.turnaround[i]==0f &&
                        distance>18f && distance<path.Length-18f &&
                        Vector3.Dot(forward*direction,point-new Vector3(1050f,point.y,-72f))<0f &&
                        ClearTurn(route,i,distance))
                        route.turnaround[i]=.001f;
                    if (route.turnaround[i]>0f)
                    {
                        float angle=route.turnaround[i]*Mathf.PI;
                        point+=side*(lateral*(Mathf.Cos(angle)-1f))+forward*(direction*1.825f*Mathf.Sin(angle));
                        forward=Quaternion.AngleAxis(-angle*Mathf.Rad2Deg,Vector3.up)*forward;
                        route.turnaround[i]+=Time.deltaTime*.45f;
                        if (route.turnaround[i]>=1f) route.turnaround[i]=-1f;
                        route.speeds[i]=0f;
                        speed=0f;
                    }
                    if (raid && type!=3 && type!=4)
                    {
                        speed=i%5==0 || route.turnaround[i]>0f ? 0f : 8f;
                        if (type<0 && i%5!=0) point+=side*(.48f*Mathf.Sin(distance*.08f));
                    }
                    if (controlledBay && direction==1 && path.closed)
                        speed=FollowDistance(point,forward*direction,controlledBay,speed,13f);
                    int laneStride=route.lanes*2;
                    for (int j=route.lanes==1 ? 0 : i%laneStride;j<route.distances.Length;j+=route.lanes==1 ? 1 : laneStride)
                    {
                        if (i==j || route.removed.Contains(j) || route.mergedLanes[j]!=route.mergedLanes[i]) continue;
                        if (route.lanes==1 && route.mergedLanes[i]==0 && route.turnaround[j]<=0f &&
                            ((j%2==0) != (route.turnaround[j]<0f)) != (direction>0)) continue;
                        float delta=direction*(route.distances[j]-distance);
                        if (path.closed && delta<0f) delta+=path.Length;
                        if (delta>0f) clearance=Mathf.Min(clearance,delta-halfLength-HalfLength(FleetType(route,j)));
                    }
                    if (path.closed && lane%3==2)
                    {
                        foreach (var branch in routes)
                        {
                            if (branch.closed || branch.distances==null) continue;
                            for(int j=0;j<branch.distances.Length;j++)
                            {
                                if (branch.mergedLanes[j]!=direction || branch.removed.Contains(j) ||
                                    branch==route && j==i) continue;
                                float delta=direction*(branch.distances[j]-distance);
                                if (delta<0f) delta+=path.Length;
                                clearance=Mathf.Min(clearance,delta-halfLength-2.3f);
                            }
                        }
                    }
                    speed=Mathf.Min(speed,Mathf.Max(0f,(clearance-5f)*.85f));
                    var driver=OpeningRider ? OpeningRider : viewer;
                    var tracked=nearby.Find(v=>v.route==route && v.slot==i);
                    if (tracked!=null && tracked.stolen && Time.time<=nextTheft-83f)
                        speed=0f;
                    if (tracked!=null && tracked.type<0 && viewer.gameObject.activeInHierarchy &&
                        (viewer.position-point).sqrMagnitude<36f && !tracked.stolen)
                        speed=0f;
                    speed=FollowDistance(point,forward*direction,driver,speed);
                    speed=FollowDistance(point,forward*direction,ally,speed);
                    var driven=MeridianTrafficCar.ActiveStolenVehicle;
                    if (driven)
                        speed=FollowDistance(point+forward*direction*halfLength,forward*direction,driven,speed,2.7f);
                    speed=FollowDistance(point,forward*direction,FAHHoverbike.PlayerRide?.transform,speed);
                    if (!flying && !OpeningRider && (position-point).sqrMagnitude<95f*95f &&
                        Physics.Raycast(point+Vector3.up*.68f+forward*direction*(halfLength+.25f),forward*direction,
                            out var obstacle,24f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                        obstacle.collider.GetComponentInParent<VehicleIntegrity>())
                        speed=Mathf.Min(speed,Mathf.Max(0f,(obstacle.distance-3f)*1.2f));
                    speed=Mathf.MoveTowards(route.speeds[i],speed,Time.deltaTime*(speed<route.speeds[i] ? 24f : 9f));
                    var gap=driver.position-point;
                    var heading=Quaternion.LookRotation(forward*direction,Vector3.Cross(forward,side));
                    float travel=Mathf.Min(speed*Time.deltaTime,Mathf.Max(0f,clearance-1.5f));
                    if (!flying && !OpeningRider && travel>0f && (position-point).sqrMagnitude<65f*65f)
                        travel=LimitTravel(point,heading,halfLength,travel,tracked);
                    speed=Time.deltaTime>0f ? travel/Time.deltaTime : 0f;
                    route.speeds[i]=speed;
                    if (route.mergedLanes[i]!=0)
                        heading=Quaternion.Slerp(route.mergeHeading[i],heading,
                            Mathf.SmoothStep(0f,1f,(Time.time-route.mergeTime[i])/.85f));
                    if (!flying && !OpeningRider && !airCombat && (position-point).sqrMagnitude<42f*42f)
                    {
                        TrackVehicle(route,i,point,heading,speed,type);
                        if (raid && type<0 && i%5==0 && !route.removed.Contains(i))
                        {
                            var victim=nearby.Find(v=>v.route==route && v.slot==i);
                            if (victim!=null) Detach(victim,true);
                        }
                        if (route.removed.Contains(i)) continue;
                    }
                    float next=distance+direction*travel;
                    if (path.closed)
                    {
                        route.distances[i]=Mathf.Repeat(next,path.Length);
                        if (route.mergedLanes[i]!=0 && Time.time-route.mergeTime[i]>32f &&
                            (position-point).sqrMagnitude>350f*350f)
                            RestartFeeder(route,i,position);
                    }
                    else if (next>=0f && next<=path.Length) route.distances[i]=next;
                    else Merge(route,i,direction,(position-point).sqrMagnitude>310f*310f,heading);
                    if ((position-point).sqrMagnitude>displayRange*displayRange ||
                        (eye && !GeometryUtility.TestPlanesAABB(frustum,new Bounds(point,Vector3.one*10f))) ||
                        (OpeningRider && gap.sqrMagnitude<25f)) continue;
                    if (type==4 && nearby.Exists(v=>v.route==route && v.slot==i && v.seat)) continue;
                    if (!flying && (position-point).sqrMagnitude < 85f*85f)
                    {
                        // Follow the deck pitch and clear the raised lane markings.
                        contacts[contactCount++] = Matrix4x4.TRS(point+heading*Vector3.up*.055f,heading,
                            new Vector3(type<0 ? 1.24f : 1.52f,1f,halfLength*1.14f));
                        if (contactCount==contacts.Length) DrawContacts();
                    }
                    if (type>=0)
                    {
                        fleetTypes[fleetCount]=type;
                        fleetMatrices[fleetCount++]=Matrix4x4.TRS(point,heading,Vector3.one);
                        if (fleetCount==fleetMatrices.Length) DrawTraffic();
                        continue;
                    }
                    float scale = .94f+(i%4)*.035f;
                    carColors[visible]=(i/3+i%5)%4;
                    traffic[visible++]=Matrix4x4.TRS(point,heading,
                        new Vector3(1f,scale,scale));
                    if (flying)
                    {
                        float extent=Mathf.Min(distance-route.stations[route.flightStart],
                            route.stations[route.flightEnd]-distance);
                        float lift=Mathf.SmoothStep(0f,1f,extent/8f);
                        thrusters[airborne++]=traffic[visible-1]*Matrix4x4.Scale(new Vector3(1f,lift,1f));
                    }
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

        // A feeder can send another vehicle only when both the departure and the
        // previous arrival are outside the visible area and the entry lane is clear.
        static void RestartFeeder(Route route,int slot,Vector3 viewerPosition)
        {
            bool forward=slot%(route.lanes*2)<route.lanes;
            float start=forward ? 0f : route.Length;
            var entrance=route.points[forward ? 0 : route.points.Count-1];
            if ((entrance-viewerPosition).sqrMagnitude<350f*350f) return;
            for(int j=0;j<route.distances.Length;j++)
            {
                if (route.removed.Contains(j) || route.mergedLanes[j]!=0) continue;
                if (Mathf.Abs(route.distances[j]-start)<27f) return;
            }
            route.turnaround[slot]=0f;
            route.mergedLanes[slot]=0;
            route.distances[slot]=start;
            route.speeds[slot]=0f;
        }

        void Merge(Route route,int slot,int direction,bool offscreen,Quaternion heading)
        {
            int join=direction>0 ? route.endJoin : route.startJoin;
            route.speeds[slot]=0f;
            if (join<0)
            {
                if (offscreen) RestartFeeder(route,slot,Camera.main ? Camera.main.transform.position : viewer.position);
                return;
            }
            var ring=routes[0];
            var end=direction>0 ? route.points[route.points.Count-1] : route.points[0];
            int turn=Vector3.Dot(end-ring.points[join],ring.Side(join))>0f ? 1 : -1;
            float station=ring.stations[join];
            foreach (var other in routes)
            {
                if (other.distances==null) continue;
                for (int j=0;j<other.distances.Length;j++)
                {
                    if (other.removed.Contains(j)) continue;
                    bool onLane=other.closed ? j%6==(turn>0 ? 2 : 5) : other.mergedLanes[j]==turn;
                    float separation=Mathf.Abs(other.distances[j]-station);
                    if (onLane && Mathf.Min(separation,ring.Length-separation)<16f) return;
                }
            }
            route.mergedLanes[slot]=turn;
            route.distances[slot]=station;
            route.mergeTime[slot]=Time.time;
            route.mergeHeading[slot]=heading;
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
            if (airborne>0)
                Graphics.DrawMeshInstanced(thrustMesh,0,thrustMaterial,thrusters,airborne,null,
                    ShadowCastingMode.Off,false);
            airborne=0;
            visible=0;
        }

        void OnDestroy()
        {
            foreach (var wall in openedWalls) if (wall) wall.enabled=true;
            foreach(var pair in mountainMeshes)
                if (pair.Key && meshes.Contains(pair.Key.sharedMesh))
                    pair.Key.GetComponent<MeshFilter>().sharedMesh=pair.Key.sharedMesh=pair.Value;
            foreach(var collider in surveyColliders) if (collider) Destroy(collider);
            foreach (var mesh in meshes) Destroy(mesh);
            foreach (var material in trafficPaint) Destroy(material);
            if (thrustMaterial) Destroy(thrustMaterial);
            if (glassDeck) Destroy(glassDeck);
            if (contactMaterial) Destroy(contactMaterial);
        }
    }
}
