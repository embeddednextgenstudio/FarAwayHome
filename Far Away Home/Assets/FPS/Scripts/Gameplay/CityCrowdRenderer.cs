using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    // One shared mesh and a few instanced draws replace distant UMA rigs and their unique atlases.
    internal sealed class CityCrowdRenderer : IDisposable
    {
        static readonly Color[] Coats =
        {
            new(.14f,.32f,.38f),new(.38f,.23f,.19f),new(.24f,.28f,.39f),new(.27f,.33f,.23f)
        };
        const int MaxPerDraw = 256;
        readonly List<Matrix4x4>[] groups = new List<Matrix4x4>[Coats.Length];
        readonly Matrix4x4[] upload = new Matrix4x4[MaxPerDraw];
        readonly Material[] materials = new Material[Coats.Length];
        readonly Mesh[] silhouettes=new Mesh[Coats.Length];
        Bounds bounds;
        bool empty;
        Camera[] cameras=new Camera[8];
        readonly Plane[] frustum=new Plane[6];
        Camera view;

        internal CityCrowdRenderer()
        {
            var shader=Resources.Load<Shader>("CityCrowdCel");
            if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader||!SystemInfo.supportsInstancing)return;

            for(int i=0;i<materials.Length;i++)
            {
                silhouettes[i]=MakeSilhouette(i);
                groups[i]=new List<Matrix4x4>(160);
                materials[i]=new Material(shader){name="City crowd fabric",color=Coats[i],enableInstancing=true};
            }
        }

        internal int CollectViews(int layer)
        {
            if(!silhouettes[0])return 0;
            int count=Camera.allCamerasCount;
            if(cameras.Length<count)cameras=new Camera[Mathf.NextPowerOfTwo(count)];
            count=Camera.GetAllCameras(cameras);
            int write=0;
            for(int i=0;i<count;i++)
            {
                var camera=cameras[i];
                if(camera&&camera.cameraType==CameraType.Game&&(camera.cullingMask&(1<<layer))!=0)
                    cameras[write++]=camera;
            }
            System.Array.Clear(cameras,write,cameras.Length-write);
            return write;
        }

        internal void BeginView(int cameraIndex)
        {
            view=cameras[cameraIndex];
            GeometryUtility.CalculateFrustumPlanes(view,frustum);
            empty=true;
            foreach(var list in groups)list.Clear();
        }

        internal void Add(int id, Vector3 position, Quaternion rotation)
        {
            if(!silhouettes[0]||!Visible(position+Vector3.up*.92f))return;
            float scale=.89f+(id%13)*.014f;
            groups[id%groups.Length].Add(Matrix4x4.TRS(position,rotation,Vector3.one*scale));
            if(empty){bounds=new Bounds(position,Vector3.one*3);empty=false;}
            else
            {
                bounds.Encapsulate(position);
                bounds.Encapsulate(position+Vector3.up*2f);
            }
        }

        bool Visible(Vector3 point)
        {
            foreach(var plane in frustum)
                if(plane.GetDistanceToPoint(point)<-1.15f)return false;
            return true;
        }

        internal void Draw(int layer)
        {
            if(!silhouettes[0]||empty)return;
            var volume=bounds;
            volume.Expand(3f);
            for(int i=0;i<materials.Length;i++)
            {
                var list=groups[i];
                var settings=new RenderParams(materials[i])
                {
                    worldBounds=volume,layer=layer,camera=view,shadowCastingMode=ShadowCastingMode.Off,
                    receiveShadows=false,lightProbeUsage=LightProbeUsage.Off
                };
                for(int start=0;start<list.Count;start+=MaxPerDraw)
                {
                    int count=Mathf.Min(MaxPerDraw,list.Count-start);
                    list.CopyTo(start,upload,0,count);
                    Graphics.RenderMeshInstanced(settings,silhouettes[i],0,upload,count);
                }
            }
        }

        static Mesh MakeSilhouette(int style)
        {
            var vertices=new List<Vector3>();
            var normals=new List<Vector3>();
            var shades=new List<Color32>();
            var motion=new List<Vector2>();
            var faces=new List<int>();

            // Elliptical cross sections keep limbs, jackets and hair rounded with very few vertices.
            void Piece(Color32 color,Vector2 swing,int sides,params Vector4[] profile)
            {
                int start=vertices.Count;
                for(int ring=0;ring<profile.Length;ring++)
                {
                    Vector4 v=profile[ring];
                    for(int side=0;side<sides;side++)
                    {
                        float angle=side*Mathf.PI*2/sides;
                        float x=Mathf.Cos(angle),z=Mathf.Sin(angle);
                        vertices.Add(new Vector3(v.x+x*v.z,v.y,z*v.w));
                        float rise=ring==0?-.75f:ring==profile.Length-1?.75f:0f;
                        normals.Add(new Vector3(x,rise,z).normalized);
                        shades.Add(color);motion.Add(swing);
                        if(ring==0)continue;
                        int top=start+ring*sides+side;
                        int next=start+ring*sides+(side+1)%sides;
                        int low=top-sides,lowNext=next-sides;
                        faces.Add(low);faces.Add(top);faces.Add(next);
                        faces.Add(low);faces.Add(next);faces.Add(lowNext);
                    }
                }
                int end=start+(profile.Length-1)*sides;
                for(int side=1;side<sides-1;side++)
                {
                    faces.Add(start);faces.Add(start+side);faces.Add(start+side+1);
                    faces.Add(end);faces.Add(end+side+1);faces.Add(end+side);
                }
            }
            float broad=style==0?1.07f:style==3?.90f:1f;
            Color32 coat=new(0,0,0,255), seam=new(43,60,65,255), collar=new(71,95,100,255);
            Color32 trousers=style switch
            {
                1=>new Color32(50,59,78,255),2=>new Color32(48,52,57,255),
                3=>new Color32(77,67,54,255),_=>new Color32(57,66,75,255)
            };
            Color32 skin=style switch
            {
                1=>new Color32(146,99,75,255),2=>new Color32(194,148,113,255),
                3=>new Color32(108,72,61,255),_=>new Color32(174,121,93,255)
            };
            Color32 hair=style switch
            {
                1=>new Color32(39,27,27,255),2=>new Color32(102,72,47,255),
                3=>new Color32(25,25,30,255),_=>new Color32(47,35,32,255)
            };
            Color32 shoes=new(30,34,44,255);
            Piece(coat,default,10,new(0,.98f,.17f*broad,.106f),new(0,1.02f,.187f*broad,.122f),
                new(0,1.14f,.172f*broad,.119f),new(0,1.36f,.228f*broad,.145f),
                new(0,1.49f,.216f*broad,.117f),new(0,1.54f,.086f,.086f));
            Piece(seam,default,10,new(0,.992f,.171f*broad,.111f),new(0,1.012f,.188f*broad,.126f),
                new(0,1.038f,.187f*broad,.125f));
            Piece(collar,default,8,new(0,1.48f,.103f,.097f),new(0,1.54f,.086f,.082f),new(0,1.57f,.075f,.075f));
            Piece(skin,default,10,new(0,1.53f,.045f,.052f),new(0,1.60f,.075f,.077f),
                new(0,1.674f,.104f,.093f),new(0,1.756f,.100f,.095f),new(0,1.811f,.061f,.058f));
            Piece(hair,default,10,new(0,style==3?1.65f:1.735f,.101f,.092f),new(0,1.79f,.105f,.096f),
                new(0,1.83f,.088f,.081f),new(0,1.855f,.036f,.035f));

            for(int side=-1;side<=1;side+=2)
            {
                float hip=side*.103f*broad;
                Vector2 leg=new(side,.98f),arm=new(-side,1.46f);
                Piece(trousers,leg,8,new(hip,.136f,.049f,.054f),new(hip,.34f,.057f,.059f),
                    new(hip,.57f,.063f,.067f),new(hip,.80f,.088f,.086f),new(hip,1.028f,.092f,.102f));
                Piece(shoes,leg,8,new(hip,.026f,.064f,.111f),new(hip,.071f,.067f,.118f),
                    new(hip,.133f,.057f,.088f),new(hip,.171f,.048f,.057f));
                Piece(coat,arm,8,new(side*.265f*broad,1.003f,.047f,.049f),
                    new(side*.277f*broad,1.115f,.056f,.058f),new(side*.260f*broad,1.30f,.062f,.066f),
                    new(side*.212f*broad,1.47f,.081f,.077f),new(side*.195f*broad,1.515f,.031f,.037f));
                Piece(skin,arm,8,new(side*.265f*broad,.867f,.021f,.032f),new(side*.267f*broad,.922f,.038f,.044f),
                    new(side*.265f*broad,1.018f,.042f,.043f));
            }
            var mesh=new Mesh{name="Shared colony pedestrian "+style};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(shades);mesh.SetUVs(0,motion);
            mesh.SetTriangles(faces,0);mesh.RecalculateBounds();
            var bounds=mesh.bounds;bounds.Expand(.22f);mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            foreach(var material in materials)if(material)UnityEngine.Object.Destroy(material);
            foreach(var mesh in silhouettes)if(mesh)UnityEngine.Object.Destroy(mesh);
        }
    }
}
