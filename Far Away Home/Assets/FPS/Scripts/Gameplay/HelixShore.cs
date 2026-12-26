using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class HelixShore : MonoBehaviour
    {
        readonly ShoreDecoration decoration = new ShoreDecoration();

        void Start()
        {
            var lake = GetComponentInParent<LakeWaves>();
            var beach = transform.Find("Sloping sand beach")?.GetComponent<MeshCollider>();
            if (lake && beach) decoration.Build(lake, beach);
        }

        void LateUpdate() => decoration.Swim(Time.time);
        void OnDestroy() => decoration.Dispose();
    }

    internal sealed class ShoreDecoration
    {
        readonly List<Object> assets = new List<Object>();
        readonly List<Transform> fish = new List<Transform>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();
        readonly System.Random random = new System.Random(1882);
        LakeWaves lake;
        MeshCollider beach, basin;
        Transform parent;
        Material originalBasin;
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        public void Build(LakeWaves waves, MeshCollider sand)
        {
            lake = waves;
            beach = sand;
            basin = lake.transform.Find("Martian lake shore and basin")?.GetComponent<MeshCollider>();
            var mesa = GameObject.Find("Mesa");
            var shader = Resources.Load<Shader>("HelixShore");
            if (!basin || !mesa || !shader || !shader.isSupported) return;
            var cliff = mesa.GetComponent<MeshRenderer>().sharedMaterial;
            if (!cliff || !cliff.HasProperty("_DetailAlbedoMap")) return;
            var grain = cliff.GetTexture("_DetailAlbedoMap");
            if (!grain) return;

            parent = new GameObject("Helix shoreline").transform;
            parent.SetParent(beach.transform.parent, false);
            var ground = new Material(shader);
            assets.Add(ground);
            ground.SetTexture("_Grain", grain);
            beach.GetComponent<MeshRenderer>().sharedMaterial = ground;
            originalBasin = basin.GetComponent<MeshRenderer>().sharedMaterial;
            basin.GetComponent<MeshRenderer>().sharedMaterial = ground;
            var stone = new Material(ground);
            assets.Add(stone);
            stone.SetFloat("_Rock", 1);

            AddSpur(mesa, cliff, "Southern sandstone spur", new Vector3(40,-13,-198), 12);
            AddSpur(mesa, cliff, "Northern sandstone spur", new Vector3(116,-13,189), -22);
            ExtendBasin(ground);

            for (int i = 0; i < 146; i++)
            {
                float angle = Range(-3,3);
                float radius = Range(1.14f,1.51f);
                Vector3 center = ShorePoint(angle,radius);
                if (center.x < -90 && Mathf.Abs(center.z) < 70) continue;
                float size = Range(.55f,4.6f);
                if (Ground(center,out var hit))
                    Rock(hit, size, 12);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 offset = new Vector3(Range(-1,1),0,Range(-1,1))*size*1.7f;
                    if (Ground(center+offset,out hit)) Rock(hit,Range(.12f,.62f),7);
                }
            }
            Batch("Canyon talus",stone);
            for (int i = 0; i < 220; i++)
            {
                Vector3 center = ShorePoint(Range(-3.14f,3.14f),Range(.97f,1.18f));
                if (Mathf.Abs(center.z)<9 && center.x<0) continue;
                for (int k = 0; k < 9; k++)
                {
                    Vector3 offset = new Vector3(Range(-1,1),0,Range(-1,1));
                    if (Ground(center+offset,out var hit)) Rock(hit,Range(.023f,.16f),6);
                }
                if (i%3==0 && Ground(center,out var star)) Star(star);
            }
            for (int i = 0; i < 28; i++)
            {
                var point = new Vector3(Range(-119,-102),0,Range(-43,-12));
                if (Ground(point,out var hit)) Star(hit);
            }
            Batch("Pebbles and sea stars",stone);
            foreach (float z in new[]{-14f,-35f,16f})
                if (Ground(new Vector3(-112,0,z),out var hit)) Rope(hit);
            Batch("Coiled mooring lines",stone);
            CreateFish();
            Swim(Time.time);
        }

        void AddSpur(GameObject mesa, Material cliff, string label, Vector3 position, float yaw)
        {
            var ridge = new GameObject(label);
            ridge.transform.SetParent(parent, false);
            ridge.transform.localPosition = position;
            ridge.transform.localRotation = Quaternion.Euler(0,yaw,0);
            ridge.transform.localScale = new Vector3(.43f,.39f,.39f);
            ridge.AddComponent<MeshFilter>().sharedMesh = mesa.GetComponent<MeshFilter>().sharedMesh;
            ridge.AddComponent<MeshRenderer>().sharedMaterial = cliff;
        }

        void ExtendBasin(Material ground)
        {
            // The plateau ends at local x = -30 and the basin at z = +/-126.
            // Match the basin rim, then rise into the sandstone on each side.
            var plateau = GameObject.Find("East Meridional Plateau")?.GetComponent<MeshCollider>();
            const int columns = 132;
            const int rows = 116;
            for (int side = -1; side <= 1; side += 2)
            {
                int start = vertices.Count;
                for (int row = 0; row <= rows; row++)
                {
                    float distance = row * 3f - 51f;
                    float z = side * (126f + distance);
                    for (int column = 0; column <= columns; column++)
                    {
                        float x = -33f + column * 3f;
                        float slope = Mathf.SmoothStep(0,1,distance/56f);
                        float relief = Mathf.PerlinNoise(x*.024f,z*.022f)*13f;
                        float height = -6.1f + slope*(9f + relief);
                        if (distance < 0 && column <= 16)
                        {
                            var down = new Ray(lake.transform.TransformPoint(new Vector3(x,50,z)),Vector3.down);
                            if (basin.Raycast(down,out var bed,100))
                                height = bed.point.y - lake.transform.position.y - .06f;
                        }
                        if (plateau && column < 16)
                        {
                            var ray = new Ray(lake.transform.TransformPoint(new Vector3(-30.1f,230,z)),Vector3.down);
                            if (plateau.Raycast(ray,out var edge,300))
                            {
                                float rim = edge.point.y - lake.transform.position.y;
                                height = Mathf.Lerp(rim-.08f,height,Mathf.SmoothStep(0,1,column/15f));
                            }
                        }
                        vertices.Add(new Vector3(x,height,z));
                        colors.Add(Color.white);
                        if (row == 0 || column == 0 || (distance <= 0 && column > 16)) continue;
                        int a = start + (row-1)*(columns+1) + column-1;
                        int b = a+1;
                        int c = a+columns+1;
                        int d = c+1;
                        triangles.Add(a);
                        triangles.Add(side>0 ? c : b);
                        triangles.Add(side>0 ? b : c);
                        triangles.Add(d);
                        triangles.Add(side>0 ? b : c);
                        triangles.Add(side>0 ? c : b);
                    }
                }
            }
            Batch("Canyon floor",ground);
            var floor = parent.GetChild(parent.childCount-1);
            floor.gameObject.AddComponent<MeshCollider>().sharedMesh = floor.GetComponent<MeshFilter>().sharedMesh;
        }

        Vector3 ShorePoint(float angle,float radius) =>
            new Vector3(Mathf.Cos(angle)*lake.Radius.x,0,Mathf.Sin(angle)*lake.Radius.y)*radius;

        bool Ground(Vector3 local,out RaycastHit hit)
        {
            var ray = new Ray(lake.transform.TransformPoint(local)+Vector3.up*10,Vector3.down);
            bool found = basin.Raycast(ray,out hit,18);
            if (beach.Raycast(ray,out var sand,18) && (!found || sand.distance< hit.distance))
            {
                hit = sand;
                found = true;
            }
            return found && hit.point.y>lake.transform.position.y-.04f;
        }

        void Ring(Vector3 center,Vector3 axis,Vector3 side,float radius,int count,Color color,bool join,float roughness=0)
        {
            int start = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                float angle = i*Mathf.PI*2/count;
                Vector3 direction = axis*Mathf.Cos(angle)+side*Mathf.Sin(angle);
                vertices.Add(center+direction*radius*(1+Range(-roughness,roughness)));
                colors.Add(color);
                if (!join) continue;
                int a = start+i, b = start+(i+1)%count;
                triangles.Add(a-count);
                triangles.Add(b-count);
                triangles.Add(a);
                triangles.Add(a);
                triangles.Add(b-count);
                triangles.Add(b);
            }
        }

        void Rock(RaycastHit hit,float size,int sides)
        {
            var center = parent.InverseTransformPoint(hit.point);
            var axis = Quaternion.Euler(0,Range(0,360),0)*Vector3.right;
            var side = Vector3.Cross(Vector3.up,axis)*Range(.6f,1.25f);
            float height = size*Range(.47f,1.38f);
            var color = Color.Lerp(new Color(.15f,.085f,.06f),new Color(.49f,.265f,.14f),Range(0,1));
            for (int j = 0; j<5; j++)
            {
                float y = j*.33f-.29f;
                float width = j==4 ? 0 : j==0 ? .7f : 1f-j*.12f;
                Ring(center+Vector3.up*(height*y),axis,side,size*width,sides,color,j>0,.18f);
            }
        }

        void Star(RaycastHit hit)
        {
            Vector3 center = parent.InverseTransformPoint(hit.point);
            float size = Range(.12f,.24f);
            float rotation = Range(0,360);
            Color color = Color.Lerp(new Color(.75f,.15f,.035f),new Color(.98f,.54f,.18f),Range(0,1));
            for (int i = 0; i<5; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(rotation+72*i,hit.normal)*Vector3.ProjectOnPlane(Vector3.right,hit.normal).normalized;
                Vector3 side = Vector3.Cross(direction,hit.normal);
                for (int j = 0; j<5; j++)
                {
                    float t = j*.25f;
                    Vector3 point = center+direction*(size*t)+side*(size*.08f*Mathf.Sin(t*3));
                    Ring(point,hit.normal,side,size*(.21f-.21f*t),8,color,j>0,.1f);
                }
            }
        }

        void Rope(RaycastHit hit)
        {
            Vector3 center = parent.InverseTransformPoint(hit.point);
            for (int i = 0; i<=298; i++)
            {
                float angle = i*.12f;
                float radius = .22f+.009f*angle;
                Vector3 radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 point = center+radial*radius;
                if (i>240)
                {
                    float tail = (i-240)*.055f;
                    Vector3 tangent = new Vector3(-Mathf.Sin(28.8f),0,Mathf.Cos(28.8f));
                    radial = new Vector3(Mathf.Cos(28.8f),0,Mathf.Sin(28.8f));
                    point = center+radial*(.4792f+.18f*Mathf.Sin(tail*2))+tangent*tail;
                }
                if (Ground(point,out var surface)) point = parent.InverseTransformPoint(surface.point);
                Color fiber = new Color(.54f,.31f,.12f)*(.86f+.14f*Mathf.Cos(i*2.4f));
                Ring(point+Vector3.up*.016f,Vector3.up,radial,.027f,8,fiber,i>0,.06f);
            }
        }

        void Batch(string label,Material material)
        {
            var mesh = new UnityEngine.Mesh { name = label, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            assets.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            var group = new GameObject(label);
            group.transform.SetParent(parent,false);
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        void CreateFish()
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            assets.Add(material);
            material.SetColor("_BaseColor",new Color(.72f,.81f,.77f));
            material.SetFloat("_Smoothness",.68f);
            material.SetFloat("_Metallic",.32f);
            float[] widths = { .022f,.005f,.011f,.023f,.027f,.024f,.017f,0f };
            for (int j=0;j<8;j++)
            {
                float z = -.12f+j*.034f;
                float width = widths[j];
                Ring(Vector3.forward*z,Vector3.right*(j==0?.14f:.52f),Vector3.up,width,8,Color.white,j>0);
            }
            Batch("Silverside",material);
            var first = parent.GetChild(parent.childCount-1);
            first.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i=0;i<96;i++)
            {
                var body = i==0 ? first : Object.Instantiate(first,parent);
                body.localScale = Vector3.one*Range(.66f,1.18f);
                fish.Add(body);
            }
        }

        public void Swim(float time)
        {
            for (int i=0;i<fish.Count;i++)
            {
                int school = i/12;
                float phase = school*.7854f+time*.015f;
                float angle = phase+.023f*Mathf.Sin(i*2.4f)+.008f*Mathf.Sin(time+i);
                float radius = .84f+.015f*Mathf.Sin(i*1.7f)+.009f*Mathf.Sin(time*.7f+i);
                Vector3 point = lake.transform.TransformPoint(ShorePoint(angle,radius));
                point.y = lake.HeightAt(point)-.36f-.07f*Mathf.Sin(i+time);
                var heading = new Vector3(-lake.Radius.x*Mathf.Sin(angle),0,lake.Radius.y*Mathf.Cos(angle));
                fish[i].SetPositionAndRotation(point,Quaternion.LookRotation(heading)*Quaternion.Euler(0,8*Mathf.Sin(time*8+i),0));
            }
        }

        public void Dispose()
        {
            if (basin && originalBasin) basin.GetComponent<MeshRenderer>().sharedMaterial = originalBasin;
            if (parent) Object.Destroy(parent.gameObject);
            foreach (var asset in assets) if (asset) Object.Destroy(asset);
        }
    }
}
