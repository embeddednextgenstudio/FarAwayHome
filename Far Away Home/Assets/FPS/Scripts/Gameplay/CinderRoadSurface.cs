using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Opts a paved collider into the rover's local ground sampling.
    [DisallowMultipleComponent]
    public sealed class CinderRoadSurface : MonoBehaviour
    {
        Mesh soffit;
        static Texture2D grit;
        static readonly System.Collections.Generic.Dictionary<Material,Material> pavement=new();
        static int users;
        bool detailed;

        static Texture2D Aggregate()
        {
            const int size=512;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Asphalt aggregate and worn tar",anisoLevel=8,wrapMode=TextureWrapMode.Repeat};
            var pixels=new Color32[size*size];
            var random=new System.Random(2230);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                // Wrap the noise field across both tile boundaries.
                float u=x/(float)size,v=y/(float)size;
                float n=Mathf.Lerp(
                    Mathf.Lerp(Mathf.PerlinNoise(u*8,v*8),Mathf.PerlinNoise(u*8-8,v*8),u),
                    Mathf.Lerp(Mathf.PerlinNoise(u*8,v*8-8),Mathf.PerlinNoise(u*8-8,v*8-8),u),v);
                float fleck=(float)random.NextDouble();
                float value=.49f+(n-.5f)*.49f+(fleck-.5f)*.25f;
                pixels[y*size+x]=new Color(value+.06f*n,value,value-.045f*n);
            }
            for(int i=0;i<7200;i++)
            {
                int x=random.Next(size),y=random.Next(size);
                float radius=.65f+1.9f*(float)random.NextDouble();
                float tone=random.Next(3)==0?.81f:.21f;
                for(int j=-2;j<=2;j++)
                for(int k=-2;k<=2;k++)
                    if(k*k+1.6f*j*j<radius*radius)
                        pixels[((y+j+size)%size)*size+(x+k+size)%size]=new Color(tone+.025f,tone,tone-.028f);
            }
            map.SetPixels32(pixels);map.Apply(true,true);
            return map;
        }

        void Start()
        {
            DetailSurface();
            BuildSoffit();
        }

        void DetailSurface()
        {
            var surface=GetComponent<MeshRenderer>();
            if(!surface || !surface.sharedMaterial || !surface.sharedMaterial.HasProperty("_DetailAlbedoMap")) return;
            var source=surface.sharedMaterial;
            if(!pavement.TryGetValue(source,out var variant))
            {
                if(!grit) grit=Aggregate();
                variant=new Material(source){name=source.name+" · aggregate"};
                variant.SetTexture("_DetailAlbedoMap",grit);
                var span=surface.bounds.size;
                variant.SetTextureScale("_DetailAlbedoMap",new Vector2(Mathf.Max(1f,span.x/6f),Mathf.Max(1f,span.z/6f)));
                if (!source.GetTexture("_BaseMap"))
                {
                    variant.SetTexture("_BaseMap",grit);
                    variant.SetTextureScale("_BaseMap",new Vector2(4f,4f));
                    variant.SetColor("_BaseColor",new Color(.44f,.47f,.49f));
                    variant.SetFloat("_Smoothness",.27f);
                }
                variant.DisableKeyword("_DETAIL_SCALED");
                variant.EnableKeyword("_DETAIL_MULX2");
                variant.SetFloat("_BumpScale",1.14f);
                pavement.Add(source,variant);
            }
            surface.sharedMaterial=variant;
            detailed=true;
            users++;
        }
        void BuildSoffit()
        {
            if(!TryGetComponent<MeshFilter>(out var filter) || !TryGetComponent<MeshCollider>(out _)) return;
            var top=filter.sharedMesh;
            if(!top || !top.isReadable) return;
            var v=top.vertices;
            var triangles=top.triangles;
            var points=new System.Collections.Generic.List<Vector3>();
            var uv=new System.Collections.Generic.List<Vector2>();
            var indices=new System.Collections.Generic.List<int>();
            var edges=new System.Collections.Generic.HashSet<(Vector3,Vector3)>();
            foreach(int i in triangles)
            {
                var a=v[i];
                points.Add(a+Vector3.down*.34f);
                uv.Add(new Vector2(a.x,a.z)*.35f);
                indices.Add(indices.Count);
            }
            indices.Reverse();
            for(int i=0;i<triangles.Length;i++)
            {
                var a=v[triangles[i]];
                var b=v[triangles[i%3==2?i-2:i+1]];
                if(!edges.Remove((b,a))) edges.Add((a,b));
            }
            foreach(var (a,b) in edges)
            {
                int n=points.Count;
                points.AddRange(new[]{b,a,a+Vector3.down*.34f,b+Vector3.down*.34f});
                uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
                indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            soffit=new Mesh{name="Viaduct soffit and edge beams"};
            if (points.Count>65535) soffit.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            soffit.SetVertices(points);soffit.SetUVs(0,uv);soffit.SetTriangles(indices,0);
            soffit.RecalculateNormals();soffit.RecalculateTangents();
            var underside=new GameObject(soffit.name);
            underside.transform.SetParent(transform,false);
            underside.AddComponent<MeshFilter>().sharedMesh=soffit;
            underside.AddComponent<MeshRenderer>().sharedMaterial=GetComponent<MeshRenderer>().sharedMaterial;
        }
        void OnDestroy()
        {
            if(soffit) Destroy(soffit);
            if(!detailed || --users>0) return;
            foreach(var material in pavement.Values) Destroy(material);
            pavement.Clear();
            if(grit) Destroy(grit);
        }
    }
}
