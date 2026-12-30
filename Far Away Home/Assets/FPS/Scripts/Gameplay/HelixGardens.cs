using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Each garden is batched once. Only the nearby pollinators need per-frame work.
    internal sealed class HelixGardens : MonoBehaviour
    {
        readonly List<Vector3> vertices = new();
        readonly List<Color> colors = new();
        readonly List<int> triangles = new();
        readonly List<Material> materials = new();
        readonly List<Mesh> meshes = new();
        readonly List<Butterfly> butterflies = new();
        readonly System.Random random = new(2230);
        Material foliage, stone, copper;
        Transform observer;

        struct Butterfly
        {
            public Transform body, left, right;
            public Vector3 home;
            public float offset;
        }

        float Range(float low,float high) => Mathf.Lerp(low,high,(float)random.NextDouble());

        Material Paint(string label,Color color)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=label,color=color };
            material.SetFloat("_Smoothness",.32f);
            materials.Add(material);
            return material;
        }

        void Prepare()
        {
            foliage=new Material(Resources.Load<Shader>("AtlantisValley")) {name="Helix · pollinator gardens"};
            materials.Add(foliage);
            stone=Paint("Helix · pale basalt",new Color(.31f,.36f,.32f));
            copper=Paint("Helix · weathered copper",new Color(.53f,.29f,.13f));
            copper.SetFloat("_Metallic",.58f);
            var player=FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
            if (player) observer=player.transform;
        }

        internal void PlantCommons()
        {
            Prepare();
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<4;i++)
                    Bed(new Vector3(side*3.35f,.17f,-6.2f+i*2.35f),1.25f,1.65f,48,i);
                Fly(new Vector3(side*3.2f,.9f,-4.5f),side);
                Fly(new Vector3(side*4.6f,1.1f,.5f),side+4);
            }
            Finish("Helix Commons · wildflower banks");
        }

        internal void PlantExchange()
        {
            Prepare();
            foreach(var surface in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!surface.sharedMaterial || !surface.sharedMaterial.name.StartsWith("Carbon Asphalt") ||
                    surface.name=="Sign board") continue;
                for(var path=surface.transform;path!=transform;path=path.parent)
                    if(!path.gameObject.activeSelf) path.gameObject.SetActive(true);
                if (!surface.TryGetComponent<CinderRoadSurface>(out _)) surface.gameObject.AddComponent<CinderRoadSurface>();
                surface.enabled=true;
                if (surface.TryGetComponent<Collider>(out var road)) road.enabled=true;
            }
            var signShader=Resources.Load<Shader>("FAHDepthSign");
            var inks=new Dictionary<Texture,Material>();
            foreach(var text in GetComponentsInChildren<TextMesh>(true))
            {
                var renderer=text.GetComponent<MeshRenderer>();
                if (!renderer || !signShader || !renderer.sharedMaterial || !renderer.sharedMaterial.mainTexture) continue;
                var atlas=renderer.sharedMaterial.mainTexture;
                if (!inks.TryGetValue(atlas,out var ink))
                {
                    ink=new Material(signShader){name="Helix · architectural lettering",mainTexture=atlas};
                    inks.Add(atlas,ink);
                    materials.Add(ink);
                }
                renderer.sharedMaterial=ink;
                var heading=text.transform.parent.name;
                float width=heading=="Rooftop billboard" ? 7.25f :
                    heading=="Cinder Exchange street directory" ? 3.8f : heading.StartsWith("Floor") ? 1.25f : 5.2f;
                text.characterSize=Mathf.Min(text.characterSize*.26f,width/Mathf.Max(1f,text.text.Length*5.2f));
                text.color=new Color(.89f,.97f,.9f);
            }
            foreach(var facade in new[]{"Aster Relay House","Brineworks Clinic"})
            {
                var building=transform.Find(facade);
                if (!building) continue;
                var origin=building.localPosition;
                for(int side=-1;side<=1;side+=2)
                {
                    var center=origin+new Vector3(-6.36f,.03f,-side*4.25f);
                    Planter(center,.82f,1.65f);
                    Bed(center+Vector3.up*.39f,.65f,1.46f,34,side+1);
                    var ledge=origin+new Vector3(-5.78f,7.04f,-side*3.76f);
                    Planter(ledge,.76f,2.1f);
                    Bed(ledge+Vector3.up*.39f,.58f,1.93f,30,side+2);
                    for(int i=0;i<9;i++)
                    {
                        var root=ledge+new Vector3(-.5f,.34f,Range(-.85f,.85f));
                        int links=random.Next(7,22);
                        for(int j=0;j<links;j++)
                        {
                            var p=root+new Vector3(-.08f,-.095f*j,.075f*Mathf.Sin(j*.63f+i));
                            Leaf(p,new Vector3(-.055f,-.13f,j%2==0?.14f:-.14f),.09f,new Color(.16f,.43f,.12f));
                        }
                    }
                }
                Fly(origin+new Vector3(-6.65f,1f,-4.2f),origin.z);
                Fly(origin+new Vector3(-6.7f,.85f,4.2f),origin.z+2);
            }
            Finish("Cinder Exchange · living terraces");
        }

        void Planter(Vector3 at,float width,float depth)
        {
            void Panel(string label,Vector3 position,Vector3 scale,Material material)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name=label;
                part.transform.SetParent(transform,false);
                part.transform.localPosition=position;
                part.transform.localScale=scale;
                part.GetComponent<MeshRenderer>().sharedMaterial=material;
                part.GetComponent<Collider>().enabled=false;
            }
            Panel("Irrigation trough",at+Vector3.up*.17f,new Vector3(width,.34f,depth),stone);
            Panel("Copper drip rail",at+Vector3.up*.33f,new Vector3(width+.04f,.05f,depth+.04f),copper);
            Panel("Planting soil",at+Vector3.up*.365f,new Vector3(width-.08f,.04f,depth-.08f),stone);
        }

        void Bed(Vector3 center,float width,float depth,int count,int palette)
        {
            var petals=new[]{new Color(1f,.24f,.45f),new Color(.98f,.7f,.13f),new Color(.63f,.36f,1f),new Color(.98f,.94f,.83f)};
            for(int i=0;i<count;i++)
            {
                var start=center+new Vector3(Range(-width*.5f,width*.5f),0,Range(-depth*.5f,depth*.5f));
                float height=Range(.18f,.48f);
                for(int blade=0;blade<5;blade++)
                {
                    float angle=Range(0,Mathf.PI*2);
                    var direction=new Vector3(Mathf.Sin(angle)*.18f,height*Range(.6f,1.2f),Mathf.Cos(angle)*.18f);
                    Leaf(start,direction,Range(.022f,.062f),Color.Lerp(new Color(.07f,.25f,.08f),
                        new Color(.36f,.67f,.14f),Range(0,1)));
                }
                if (i%2!=0) continue;
                var tip=start+new Vector3(Range(-.09f,.09f),height+.11f,Range(-.1f,.1f));
                Leaf(start,tip-start,.009f,new Color(.2f,.39f,.1f));
                var tint=petals[(palette+i/12)%petals.Length];
                for(int petal=0;petal<7;petal++)
                {
                    float angle=petal*Mathf.PI*2/7;
                    var axis=new Vector3(Mathf.Cos(angle),Range(.1f,.45f),Mathf.Sin(angle));
                    Leaf(tip,axis*.085f,.036f,tint);
                }
                Leaf(tip,Vector3.up*.036f+Vector3.forward*.03f,.025f,new Color(1,.54f,.06f));
            }
        }

        void Leaf(Vector3 root,Vector3 axis,float width,Color color)
        {
            var lateral=Vector3.Cross(axis,Vector3.up).normalized*width;
            if (lateral.sqrMagnitude<.000001f) lateral=Vector3.right*width;
            var middle=root+axis*.48f+Vector3.up*.016f;
            int n=vertices.Count;
            vertices.Add(root);
            vertices.Add(middle-lateral);
            vertices.Add(middle+Vector3.up*.012f);
            vertices.Add(middle+lateral);
            vertices.Add(root+axis);
            colors.Add(color*.58f);
            colors.Add(color);
            colors.Add(color*1.14f);
            colors.Add(color);
            colors.Add(color*1.08f);
            for(int i=n;i<n+5;i++) { var c=colors[i];c.a=1;colors[i]=c; }
            triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+1,n+4,n+2,n+2,n+4,n+3});
        }

        void Finish(string label)
        {
            var mesh=new Mesh{name=label};
            meshes.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            var group=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            group.transform.SetParent(transform,false);
            group.GetComponent<MeshFilter>().sharedMesh=mesh;
            group.GetComponent<MeshRenderer>().sharedMaterial=foliage;
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
        }

        void Fly(Vector3 home,float offset)
        {
            var body=new GameObject("Helix swallowtail").transform;
            body.SetParent(transform,false);
            body.localPosition=home;
            var color=offset>0 ? new Color(.14f,.68f,.9f) : new Color(.95f,.48f,.1f);
            Transform Wing(int side)
            {
                var wing=new GameObject("Wing",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                wing.SetParent(body,false);
                var mesh=new Mesh{name="Swallowtail wing"};
                meshes.Add(mesh);
                mesh.vertices=new[]{Vector3.zero,new Vector3(side*.065f,0,.076f),new Vector3(side*.127f,0,.067f),
                    new Vector3(side*.102f,0,.005f),new Vector3(side*.072f,0,-.045f),new Vector3(side*.056f,0,-.079f),
                    new Vector3(side*.034f,0,-.043f),new Vector3(side*.056f,0,.01f)};
                var edge=new Color(.04f,.035f,.055f);
                mesh.colors=new[]{edge,color,edge,edge,color,edge,edge,color};
                mesh.triangles=new[]{0,1,7,1,2,7,2,3,7,3,4,7,4,5,6,6,7,4,6,0,7};
                mesh.RecalculateNormals();
                wing.GetComponent<MeshFilter>().sharedMesh=mesh;
                wing.GetComponent<MeshRenderer>().sharedMaterial=foliage;
                return wing;
            }
            butterflies.Add(new Butterfly{body=body,left=Wing(-1),right=Wing(1),home=home,offset=offset});
        }

        void Update()
        {
            foreach(var butterfly in butterflies)
            {
                bool nearby=!observer || (observer.position-butterfly.body.position).sqrMagnitude<45f*45f;
                if (butterfly.body.gameObject.activeSelf!=nearby) butterfly.body.gameObject.SetActive(nearby);
                if (!nearby) continue;
                var t=Time.time*.85f+butterfly.offset;
                var path=new Vector3(.7f*Mathf.Sin(t),.27f*Mathf.Sin(2.4f*t)+.18f*Mathf.Sin(t*.61f),.66f*Mathf.Cos(t*1.2f));
                butterfly.body.localPosition=butterfly.home+path;
                butterfly.body.localRotation=Quaternion.LookRotation(new Vector3(Mathf.Cos(t),.25f*Mathf.Cos(2.4f*t),-Mathf.Sin(t*1.2f)));
                float lift=32f+42f*Mathf.Sin(t*41f);
                butterfly.left.localRotation=Quaternion.Euler(0,0,-lift);
                butterfly.right.localRotation=Quaternion.Euler(0,0,lift);
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            foreach (var material in materials) if (material) Destroy(material);
        }
    }
}
