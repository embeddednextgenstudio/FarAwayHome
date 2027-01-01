using System.Collections;
using System.Collections.Generic;
using FarAwayHome.World;
using UnityEngine;
using UnityEngine.Rendering;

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
        Vector3 helixPassage;
        bool hasHelixPassage;
        internal Transform OpeningRider;
        Material surface;
        MeshFilter highRise;
        Material[] highRiseMaterials;
        readonly List<CarPart> parts = new();
        readonly List<Material> trafficPaint = new();
        readonly List<Material> bodyFinishes = new();
        readonly int[] carColors = new int[512];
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
            root.AddComponent<FAHMegaHighway>().viewer = session.Player.transform;
        }

        sealed class Route
        {
            internal readonly List<Vector3> points = new();
            internal readonly List<float> stations = new();
            internal int lanes;
            internal bool feeder, closed;
            internal readonly List<Vector3> junctions = new();
            internal float[] distances;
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
            yield return null;
            var ring=BuildRing();
            yield return ClearRing(ring);
            OpenReturnCrossing(ring);
            BuildConnections(ring);
            BuildTowerPassage(ring);
            foreach (var route in routes)
            {
                route.distances = new float[Mathf.FloorToInt(route.Length/39f)*route.lanes*2];
                for (int i=0;i<route.distances.Length;i++) route.distances[i]=route.Length*i/route.distances.Length;
                for (int start=0; start<route.points.Count-1; start+=32)
                {
                    BuildSpan(route,start,Mathf.Min(start+32,route.points.Count-1));
                    yield return null;
                }
            }
            Sign(0, .04f, 1, "GLASS MERIDIAN", "STRAIGHT AHEAD");
            Sign(0, .092f, 1, "ATLANTIS", "NORTH EXIT");
            Sign(0, .068f, -1, "AURORA CITY", "SOUTH EXIT");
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

        bool GroundHeight(Vector3 p,Vector3 side,float width,out float height)
        {
            height = 0f;
            var rotation=Quaternion.LookRotation(Vector3.Cross(side,Vector3.up));
            var origin=new Vector3(p.x,320f,p.z);
            if (!Physics.BoxCast(origin,new Vector3(width,.2f,3.8f),Vector3.down,
                out var hit,rotation,330f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                hit.collider.attachedRigidbody || hit.collider.bounds.size.y>=290f) return false;
            height=hit.point.y;
            return true;
        }

        void OpenReturnCrossing(Route ring)
        {
            var valley=GameObject.Find("Atlantis ridge road");
            if (!valley) return;
            foreach(var wall in valley.GetComponentsInChildren<BoxCollider>())
            {
                if (wall.name!="North boundary" || !wall.enabled) continue;
                var bounds=wall.bounds;
                for(int i=1;i<ring.points.Count;i++)
                {
                    var a=ring.points[i-1];
                    var b=ring.points[i];
                    if ((a.z-bounds.center.z)*(b.z-bounds.center.z)>0f || a.z==b.z) continue;
                    var middle=Vector3.Lerp(a,b,Mathf.InverseLerp(a.z,b.z,bounds.center.z));
                    if (!bounds.Contains(middle)) continue;
                    float halfWidth=17f/Mathf.Max(.3f,Mathf.Abs((b-a).normalized.z));
                    float left=middle.x-halfWidth, right=middle.x+halfWidth;
                    float bottom=middle.y-4f, top=middle.y+12f;
                    void Section(float x0,float x1,float y0,float y1)
                    {
                        if(x1<=x0 || y1<=y0) return;
                        var section=new GameObject("Expressway boundary").transform;
                        section.SetParent(transform,false);
                        section.gameObject.layer=wall.gameObject.layer;
                        section.position=new Vector3((x0+x1)*.5f,(y0+y1)*.5f,bounds.center.z);
                        section.gameObject.AddComponent<BoxCollider>().size=new Vector3(x1-x0,y1-y0,bounds.size.z);
                    }
                    Section(bounds.min.x,left,bounds.min.y,bounds.max.y);
                    Section(right,bounds.max.x,bounds.min.y,bounds.max.y);
                    Section(left,right,bounds.min.y,bottom);
                    Section(left,right,top,bounds.max.y);
                    wall.enabled=false;
                    break;
                }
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

        void BuildConnections(Route ring)
        {
            // Street links are two-way. The ridge tunnel stays open beneath the expressway.
            Road(1,true,new(168,-11.9f,-72),new(210,-10,-72),new(260,-5,-84),
                new(308,4,-125),new(380,15,-155),new(471,29,-160),
                new(564,44,-143),new(646,56,-115),Junction(ring,704,-72,8));
            Road(1,true,new(-57,-11.3f,-218),new(-24,-10,-218),new(55,0,-225),
                new(145,10,-200),new(212,21,-155),new(270,33,-115),new(340,45,-89),
                Junction(ring,428,-72,8));
            Road(1,true,new(948,-5.8f,-72),new(906,-4,-72),new(860,2,-86),
                new(818,11,-128),new(790,20,-202),new(741,32,-244),
                new(649,46,-236),new(569,58,-181),new(542,67,-122),Junction(ring,491,-72,8));
            Road(1,true,new(1130,-5.95f,252),new(1130,2,208),new(1090,14,168),
                new(1010,27,118),new(926,40,65),new(856,53,4),Junction(ring,790,-72,-8));
            Road(2,false,Junction(ring,688,-72,-8),new(738,65,-51),new(796,75,3),
                new(859,83,59),new(944,85,91),new(1040,80,74),new(1085,72,12),
                Junction(ring,1140,-72,-8));
            Road(1,true,Junction(ring,747,-72,8),new(781,68,-102),new(828,76,-139),
                new(897,78,-140),new(954,68,-106),Junction(ring,1005,-72,8));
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
            var a=route.points[first];
            var b=route.points[last];
            var travel=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            var startHeading=Vector3.Cross(route.Side(first),Vector3.up);
            var endHeading=Vector3.Cross(route.Side(last),Vector3.up);
            if (travel.sqrMagnitude<.5f) travel=startHeading;
            forward=Vector3.Slerp(startHeading,travel,Mathf.SmoothStep(0f,1f,t*3f));
            forward=Vector3.Slerp(forward,endHeading,Mathf.SmoothStep(0f,1f,t*3f-2f));
            float approach=Mathf.SmoothStep(0f,1f,t);
            point=Vector3.Lerp(a,b,approach);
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
                tunnel.Box(center+new Vector3(0,3.6f,side*12.7f),new(length,9f,.6f),Concrete);
                tunnel.Box(center+new Vector3(0,5.8f,side*12.3f),new(length,.21f,.2f),Amber);
                var wall=gameObject.AddComponent<BoxCollider>();
                wall.center=wing;
                wall.size=new(length,166f,28f);
            }
            var roof=center+Vector3.up*9.5f;
            tunnel.Box(roof,new(length,3f,26f),Concrete);
            var ceiling=gameObject.AddComponent<BoxCollider>();
            ceiling.center=roof;
            ceiling.size=new(length,3f,26f);
            tunnel.Box(center+Vector3.up*54f,new(length,86f,26f),Steel,true);
            for (int x=-24;x<=24;x+=6)
            {
                tunnel.Box(center+new Vector3(x,7.8f,0),new(.43f,.4f,25f),Steel);
                tunnel.Box(center+new Vector3(x,7.56f,0),new(.14f,.08f,20f),White);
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
                if (tint == Asphalt)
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
                deck.Face(A(-half,0),B(-half,0),B(half,0),A(half,0),Asphalt);
                trim.Face(A(half,-1.2f),B(half,-1.2f),B(-half,-1.2f),A(-half,-1.2f),Steel);
                Strip(-.09f,.09f,.025f,Amber);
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
                    Strip(line-.07f,line+.07f,.025f,White);
                if (i%9==0 && !route.feeder && route.stations[i]>25f && route.Length-route.stations[i]>25f &&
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
                            Strip(offset-.065f,offset+.065f,.025f,White);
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
                    if (!Physics.Raycast(top,Vector3.down,out var hit,100f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        hit.distance<3f || hit.collider.attachedRigidbody || hit.transform.IsChildOf(transform)) continue;
                    trim.Box(top-Vector3.up*hit.distance*.5f,new(2.2f,hit.distance,2.2f),Concrete);
                    trim.Box(top-Vector3.up*.45f,new(3.8f,.9f,3.8f),Steel);
                }
            }
            if (!deck.HasFaces) return;
            var part=Surface("Expressway · deck",deck);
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
                        if(slots[i].name=="Phoenix GT")
                        {
                            foreach(var color in new[]{new Color(.19f,.32f,.48f),new Color(.63f,.68f,.71f),
                                new Color(.22f,.24f,.27f),new Color(.67f,.33f,.21f)})
                            {
                                var paint=new Material(finish) { enableInstancing=true };
                                paint.SetColor("_BaseColor",color);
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

        void LateUpdate()
        {
            if (!viewer || parts.Count==0 || !SystemInfo.supportsInstancing) return;
            visible=0;
            var eye=Camera.main;
            var position=eye ? eye.transform.position : viewer.position;
            if (eye) GeometryUtility.CalculateFrustumPlanes(eye,frustum);
            foreach (var route in routes)
            {
                if (route.distances==null) continue;
                for (int i=0;i<route.distances.Length;i++)
                {
                    int lane=i%(route.lanes*2);
                    int direction=lane<route.lanes ? 1 : -1;
                    float distance=route.distances[i];
                    int index=route.stations.BinarySearch(distance);
                    if (index<0) index=~index-1;
                    index=Mathf.Min(index,route.points.Count-2);
                    Vector3 a=route.points[index], b=route.points[index+1];
                    float t=Mathf.InverseLerp(route.stations[index],route.stations[index+1],distance);
                    Vector3 forward=(b-a).normalized;
                    float lateral=direction*(lane%route.lanes+.5f)*3.65f;
                    Vector3 point=Vector3.Lerp(a,b,t);
                    bool flying=index>=route.flightStart && index<route.flightEnd;
                    if (flying) FlightPose(route,distance,ref point,ref forward);
                    Vector3 side = flying ? Vector3.Cross(Vector3.up,forward).normalized :
                        Vector3.Lerp(route.Side(index),route.Side(index+1),t).normalized;
                    point+=side*lateral;
                    float speed=route.feeder ? 13f : 20f+lane%route.lanes*2f;
                    if (flying)
                    {
                        float remaining=direction>0 ? route.stations[route.flightEnd]-distance :
                            distance-route.stations[route.flightStart];
                        speed=Mathf.Lerp(6f,13f,Mathf.InverseLerp(0f,24f,remaining));
                    }
                    var gap=(OpeningRider ? OpeningRider.position : viewer.position)-point;
                    float ahead=Vector3.Dot(gap,forward)*direction;
                    if (ahead>0f && ahead<22f && (gap-forward*direction*ahead).sqrMagnitude<9f)
                        speed*=Mathf.InverseLerp(6f,22f,ahead);
                    route.distances[i]=Mathf.Repeat(distance+direction*speed*Time.deltaTime,route.Length);
                    if ((position-point).sqrMagnitude>290f*290f ||
                        (!route.closed && (distance<7f || route.Length-distance<7f)) ||
                        (eye && !GeometryUtility.TestPlanesAABB(frustum,new Bounds(point,Vector3.one*6f))) ||
                        gap.sqrMagnitude<(OpeningRider ? 100f : 20f)) continue;
                    float scale = .94f+(i%4)*.035f;
                    carColors[visible]=(i/3+i%5)%4;
                    traffic[visible++]=Matrix4x4.TRS(point,Quaternion.LookRotation(forward*direction),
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
        }

        void DrawTraffic()
        {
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
                                null,ShadowCastingMode.Off,false);
                        }
                        for(int i=0;i<visible;i++) partMatrices[i]=traffic[i]*part.offset;
                        continue;
                    }
                    Graphics.DrawMeshInstanced(part.mesh,slot,finish,partMatrices,visible,null,
                        ShadowCastingMode.Off,false);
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
            foreach (var mesh in meshes) Destroy(mesh);
            foreach (var material in trafficPaint) Destroy(material);
            if (thrustMaterial) Destroy(thrustMaterial);
        }
    }
}
