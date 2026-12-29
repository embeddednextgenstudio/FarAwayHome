using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Keep the original seats, cameras, vehicle hull and suspension. Trim has no colliders.
    internal sealed class HelixRoverFinish : MonoBehaviour
    {
        readonly List<Mesh> meshes=new();
        readonly List<Material> materials=new();
        readonly List<CombineInstance> pieces=new();
        Mesh cube;

        void Panel(Vector3 point,Vector3 size,Quaternion? rotation=null)
        {
            pieces.Add(new CombineInstance {mesh=cube,transform=Matrix4x4.TRS(point,
                rotation ?? Quaternion.identity,size)});
        }

        void Batch(string label,Material finish,Transform parent)
        {
            var mesh=new Mesh{name=label};
            mesh.CombineMeshes(pieces.ToArray());
            mesh.UploadMeshData(true);
            pieces.Clear();
            meshes.Add(mesh);
            var part=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.GetComponent<MeshFilter>().sharedMesh=mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial=finish;
        }

        Material Finish(string label,Color color,float metal,float smooth)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=label,color=color};
            material.SetFloat("_Metallic",metal);
            material.SetFloat("_Smoothness",smooth);
            materials.Add(material);
            return material;
        }

        void Start()
        {
            cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (!cube) return;
            var paint=Finish("Helix · enamel",new Color(.17f,.37f,.33f),.44f,.42f);
            var graphite=Finish("Helix · graphite",new Color(.065f,.085f,.095f),.63f,.3f);
            var metal=Finish("Helix · brushed aluminum",new Color(.53f,.59f,.57f),.72f,.42f);
            var rubber=Finish("Helix · tire tread",new Color(.038f,.04f,.045f),0,.14f);
            var signal=Finish("Helix · amber marker",new Color(.95f,.48f,.1f),.1f,.4f);
            signal.EnableKeyword("_EMISSION");
            signal.SetColor("_EmissionColor",new Color(1.7f,.58f,.07f));
            var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast && cast.SteelNormal)
            {
                paint.SetTexture("_BumpMap",cast.SteelNormal);
                paint.EnableKeyword("_NORMALMAP");
                paint.SetFloat("_BumpScale",.34f);
            }
            foreach(int side in new[]{-1,1})
            {
                Panel(new Vector3(side*1.72f,.51f,0),new Vector3(.21f,.19f,5.22f));
                Panel(new Vector3(side*1.58f,.65f,.16f),new Vector3(.14f,.22f,3.35f));
                Panel(new Vector3(side*1.5f,1.08f,-2.07f),new Vector3(.13f,.46f,1.2f));
                foreach(float z in new[]{-1.9f,0,1.9f})
                {
                    Panel(new Vector3(side*1.91f,.23f,z),new Vector3(.59f,.11f,1.01f));
                    foreach(int edge in new[]{-1,1})
                        Panel(new Vector3(side*1.91f,.096f,z+edge*.51f),new Vector3(.59f,.1f,.44f),Quaternion.Euler(-edge*39,0,0));
                }
            }
            Panel(new Vector3(0,.69f,2.24f),new Vector3(3.21f,.21f,1.13f),Quaternion.Euler(9,0,0));
            Batch("Enamel bodywork and wheel arches",paint,transform);
            Panel(new Vector3(0,.18f,2.81f),new Vector3(3.61f,.24f,.22f));
            Panel(new Vector3(0,.18f,-2.81f),new Vector3(3.61f,.24f,.22f));
            Panel(new Vector3(0,.44f,2.77f),new Vector3(2.42f,.29f,.08f));
            for(int i=0;i<13;i++)
                Panel(new Vector3(-1.11f+i*.185f,.45f,2.824f),new Vector3(.095f,.23f,.045f),Quaternion.Euler(0,0,13));
            foreach(int side in new[]{-1,1})
            {
                Panel(new Vector3(side*1.64f,.02f,.95f),new Vector3(.23f,.14f,.77f));
                Panel(new Vector3(side*1.64f,.02f,-.95f),new Vector3(.23f,.14f,.77f));
                Panel(new Vector3(side*1.38f,2.13f,-.12f),new Vector3(.09f,.12f,2.98f));
                Panel(new Vector3(side*1.55f,.81f,-2.35f),new Vector3(.12f,.62f,.34f));
            }
            Batch("Bumpers, cooling grille and roof rails",graphite,transform);
            for(int i=0;i<4;i++)
                Panel(new Vector3(0,2.16f,-1.23f+i*.78f),new Vector3(2.79f,.065f,.1f));
            foreach(int side in new[]{-1,1})
            {
                Panel(new Vector3(side*1.49f,.31f,2.93f),new Vector3(.19f,.32f,.11f));
                Panel(new Vector3(side*1.49f,.31f,-2.93f),new Vector3(.19f,.32f,.11f));
                Panel(new Vector3(side*1.65f,.78f,-.45f),new Vector3(.09f,.09f,.37f));
            }
            Batch("Cargo hardware and recovery points",metal,transform);
            foreach(int side in new[]{-1,1})
            {
                Panel(new Vector3(side*1.42f,.62f,2.78f),new Vector3(.51f,.065f,.05f));
                Panel(new Vector3(side*1.34f,.78f,-2.77f),new Vector3(.38f,.085f,.06f));
                Panel(new Vector3(side*1.84f,.52f,-1.78f),new Vector3(.035f,.055f,.31f));
            }
            Batch("Running lights",signal,transform);
            foreach(var tire in GetComponent<MarsTwoSeatRover>().Wheels)
            {
                if (!tire) continue;
                for(int i=0;i<28;i++)
                {
                    var angle=Quaternion.Euler(0,i*360f/28f,0);
                    Panel(angle*Vector3.forward*.505f,new Vector3(.072f,1.03f,.032f),angle);
                }
                Batch("All-terrain tread",rubber,tire);
            }
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes) if(mesh) Destroy(mesh);
            foreach(var material in materials) if(material) Destroy(material);
        }
    }
}
