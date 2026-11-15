using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FarAwayHome.EditorTools
{
    internal enum SurfaceFinish { TitaniumArmor, CompositeRoad, AntiSlipFloor, BrushedDoor, AutomotiveFinish, WovenTextile, ClubGraphite }

    internal static class CinematicSurfaceMaps
    {
        internal const string Root = "Assets/FAHMaterialPilot";
        const string Maps = Root + "/Maps";

        // All samples are original, periodic procedural artwork authored in metres at application.
        struct Pixel
        {
            public float tint, metal, smooth, height, cavity;
            public Pixel(float tint, float metal, float smooth, float height, float cavity)
            {
                this.tint = tint; this.metal = metal; this.smooth = smooth;
                this.height = height; this.cavity = cavity;
            }
        }

        internal static bool UsesSourceMaps(SurfaceFinish finish) =>
            finish == SurfaceFinish.AutomotiveFinish || finish == SurfaceFinish.WovenTextile;

        internal static Vector2 RepeatMetres(SurfaceFinish finish)
        {
            switch (finish)
            {
                case SurfaceFinish.TitaniumArmor: return new Vector2(4.2f, 2.4f);
                case SurfaceFinish.CompositeRoad: return new Vector2(2.8f, 3.4f);
                case SurfaceFinish.AntiSlipFloor: return new Vector2(2.15f, 2.15f);
                case SurfaceFinish.BrushedDoor: return new Vector2(1.47f, 2.35f);
                case SurfaceFinish.ClubGraphite: return new Vector2(3.25f, 2.9f);
                default: return Vector2.one;
            }
        }

        static int Resolution(SurfaceFinish finish) =>
            finish == SurfaceFinish.TitaniumArmor || finish == SurfaceFinish.CompositeRoad ||
            finish == SurfaceFinish.AntiSlipFloor ? 2048 : 1024;

        static readonly Color32[] Palette = {
            new Color32(152,173,189,255), new Color32(53,59,64,255), new Color32(92,104,110,255),
            new Color32(137,151,166,255), new Color32(128,128,128,255), new Color32(128,128,128,255),
            new Color32(62,63,78,255)
        };

        internal static Material Make(SurfaceFinish finish, Material original, Vector2 uvScale)
        {
            EnsureFolder("Assets", "FAHMaterialPilot");
            EnsureFolder(Root, "Maps");
            string stem = Maps + "/" + finish;
            bool detail = UsesSourceMaps(finish);
            if (detail && (!original.HasProperty("_DetailNormalMap") || original.GetTexture("_DetailNormalMap")))
                throw new InvalidOperationException("The source has an incompatible or occupied detail-normal slot.");
            if (!File.Exists(stem + "_Normal.png") ||
                !detail && (!File.Exists(stem + "_Base.png") || !File.Exists(stem + "_MAHS.png")))
                Bake(finish, stem);

            var material = new Material(original);
            try
            {
                var normal = Import(stem + "_Normal.png", true, false, Resolution(finish));
                if (detail)
                {
                    bool cloth = finish == SurfaceFinish.WovenTextile;
                    material.SetTexture("_DetailNormalMap", normal);
                    material.SetTextureScale("_DetailAlbedoMap", Vector2.one * (cloth ? 9f : 11f));
                    material.SetFloat("_DetailNormalMapScale", cloth ? .62f : .23f);
                    material.EnableKeyword("_DETAIL_MULX2");
                    if (!cloth) material.SetFloat("_Smoothness", original.GetFloat("_Smoothness") * .98f);
                }
                else
                {
                    material.SetTexture("_BaseMap", Import(stem + "_Base.png", false, true, Resolution(finish)));
                    material.SetTexture("_BumpMap", normal);
                    var packed = Import(stem + "_MAHS.png", false, false, Resolution(finish));
                    material.SetTexture("_MetallicGlossMap", packed);
                    material.SetTexture("_OcclusionMap", packed);
                    material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_WorkflowMode", 1f);
                    material.DisableKeyword("_SPECULAR_SETUP");
                    material.SetFloat("_Metallic", 1f);
                    material.SetFloat("_Smoothness", 1f);
                    material.SetFloat("_SmoothnessTextureChannel", 0f);
                    material.SetFloat("_BumpScale", finish == SurfaceFinish.CompositeRoad ? .64f : .88f);
                    material.SetFloat("_OcclusionStrength", .78f);
                    material.SetTextureScale("_BaseMap", uvScale);
                    material.SetTextureOffset("_BaseMap", Vector2.zero);
                    material.EnableKeyword("_NORMALMAP");
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                    material.EnableKeyword("_OCCLUSIONMAP");
                    material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                }
                return material;
            }
            catch { UnityEngine.Object.DestroyImmediate(material); throw; }
        }

        static void Bake(SurfaceFinish finish, string stem)
        {
            int size = Resolution(finish);
            var normal = new Color32[size * size];
            bool detailedOnly = UsesSourceMaps(finish);
            var albedo = detailedOnly ? null : new Color32[normal.Length];
            var packed = detailedOnly ? null : new Color32[normal.Length];
            var height = new float[normal.Length];
            var palette = Palette[(int)finish];

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                Pixel pixel = Evaluate(finish, u, v);
                int i = y * size + x;
                height[i] = pixel.height;
                if (detailedOnly) continue;
                albedo[i] = new Color32(Byte(palette.r * pixel.tint), Byte(palette.g * pixel.tint),
                    Byte(palette.b * pixel.tint), 255);
                // URP Lit reads metallic from R, AO from G, and smoothness from A. B retains useful height data.
                packed[i] = new Color32(Unit(pixel.metal), Unit(1f - pixel.cavity), Unit(pixel.height), Unit(pixel.smooth));
            }

            float aspect = RepeatMetres(finish).y / RepeatMetres(finish).x;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = height[y * size + ((x-1)&(size-1))] - height[y * size + ((x+1)&(size-1))];
                float dy = height[((y-1)&(size-1)) * size+x] - height[((y+1)&(size-1)) * size+x];
                Vector3 n = new Vector3(dx * aspect * 2.1f, dy * 2.1f, 1f).normalized;
                normal[y * size + x] = new Color32(Unit(n.x*.5f+.5f),Unit(n.y*.5f+.5f),Unit(n.z*.5f+.5f),255);
            }
            Save(stem + "_Normal.png", size, normal);
            if (!detailedOnly)
            {
                Save(stem + "_Base.png", size, albedo);
                Save(stem + "_MAHS.png", size, packed);
            }
        }

        static Pixel Evaluate(SurfaceFinish finish, float u, float v)
        {
            if (finish == SurfaceFinish.WovenTextile)
            {
                float x = u * 24f, y = v * 24f;
                float warp = Mathf.Sin(x * Mathf.PI * 2f), weft = Mathf.Sin(y * Mathf.PI * 2f);
                float over = (Mathf.FloorToInt(x) + Mathf.FloorToInt(y)) % 2 == 0 ? .78f : .22f;
                float weave = Mathf.Lerp(warp, weft, over * Mathf.Clamp01(1f - warp * warp));
                return new Pixel(1,0,.32f,.52f + weave*.23f,0);
            }
            if (finish == SurfaceFinish.AutomotiveFinish)
            {
                float finishMicrosurface = Noise(u,v,96,96,29)*.030f + Noise(u,v,37,42,71)*.018f;
                return new Pixel(1,0,.83f,.5f + finishMicrosurface,0);
            }

            float broad = Noise(u,v,5,7,31)-.5f;
            float grain = Noise(u,v,16,312,57)-.5f;
            float salt = Noise(u,v,281,257,73)-.5f;
            float scratchLine = Noise(u,v,8,207,91);
            float scratch = Smooth(.72f,.94f,scratchLine) * Smooth(.44f,.77f,Noise(u,v,29,10,27));
            float abrasion = Noise(u,v,17,21,63);
            switch (finish)
            {
                case SurfaceFinish.CompositeRoad:
                {
                    float aggregate = Noise(u,v,148,121,82);
                    float pores = Smooth(.65f,.88f,aggregate);
                    float join = Smooth(.0018f,.009f,Edge(v*2f));
                    float wear = Smooth(.25f,.8f,Noise(u,v,6,2,69));
                    return new Pixel((.76f+broad*.13f+aggregate*.31f+wear*.07f)*Mathf.Lerp(.77f,1f,join),
                        0f,.19f + wear*.18f - pores*.041f,
                        .44f+pores*.14f+salt*.065f+join*.17f,
                        (1f-join)*.16f + (1f-aggregate)*.09f);
                }
                case SurfaceFinish.AntiSlipFloor:
                {
                    float seam = Mathf.Min(Edge(u*2f),Edge(v*2f));
                    float slab = Smooth(.007f,.028f,seam);
                    float diamond = Mathf.Abs(Mathf.Repeat((u+v)*18f,1f)-.5f)+
                        Mathf.Abs(Mathf.Repeat((u-v)*18f,1f)-.5f);
                    float traction = (1f-Smooth(.21f,.46f,diamond))*slab;
                    return new Pixel((.86f+traction*.12f+broad*.16f+salt*.045f)*Mathf.Lerp(.52f,1f,slab),
                        Mathf.Lerp(.01f,.14f,slab), .26f + (1f-traction)*.18f + abrasion*.07f,
                        .24f+slab*.31f+traction*.14f+grain*.025f,
                        (1f-slab)*.33f);
                }
                case SurfaceFinish.BrushedDoor:
                {
                    float verticalGrain = Noise(u,v,362,13,69)-.5f;
                    float frame = Smooth(.015f,.034f,Mathf.Min(Edge(u),Edge(v)));
                    float pull = (1f-Smooth(.004f,.021f,Edge((u-.12f)*2f))) * Smooth(.05f,.12f,Edge(v));
                    return new Pixel((.91f+verticalGrain*.16f+broad*.12f+scratch*.065f)*Mathf.Lerp(.48f,1f,frame),
                        .34f+frame*.56f, .49f+frame*.15f+verticalGrain*.13f-scratch*.19f,
                        .28f+frame*.43f-pull*.13f+verticalGrain*.056f-scratch*.039f,
                        (1f-frame)*.26f+pull*.12f);
                }
                case SurfaceFinish.ClubGraphite:
                {
                    float row = Smooth(.008f,.036f,Edge(v*2f));
                    float bay = Smooth(.012f,.04f,Edge(u*3f));
                    float ribs = Smooth(.28f,.45f,Edge(u*54f)) * row * bay;
                    return new Pixel((.80f+ribs*.18f+broad*.21f+grain*.09f)*Mathf.Lerp(.48f,1f,row*bay),
                        .11f+bay*.34f, .41f+ribs*.23f-scratch*.12f,
                        .29f+row*bay*.37f+ribs*.07f+grain*.018f,
                        (1f-row*bay)*.31f);
                }
                default:
                {
                    int band = Mathf.FloorToInt(v*2f);
                    float x = Mathf.Repeat(u*2f + band*.39f,1f), y = Mathf.Repeat(v*2f,1f);
                    float distance = Mathf.Min(Edge(x),Edge(y));
                    float bevel = Smooth(.008f,.032f,distance);
                    float die = 1f-Smooth(.018f,.043f,distance);
                    float boltDistance = new Vector2(Edge(x)-.066f,Edge(y)-.085f).magnitude;
                    float bolt = (1f-Smooth(.008f,.016f,boltDistance))*bevel;
                    return new Pixel((.93f+grain*.16f+broad*.19f+die*.16f+bolt*.18f+scratch*.13f)*Mathf.Lerp(.39f,1f,bevel),
                        Mathf.Lerp(.26f,.91f,bevel), .44f+bevel*.13f+grain*.15f-scratch*.20f+die*.09f,
                        .28f+bevel*.40f+bolt*.12f+grain*.051f-scratch*.045f,
                        (1f-bevel)*.39f);
                }
            }
        }

        static float Edge(float value) => Mathf.Abs(Mathf.Repeat(value+.5f,1f)-.5f);
        static float Smooth(float low,float high,float x) => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(low,high,x));
        static byte Unit(float x) => Byte(x*255f);
        static byte Byte(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x),0,255);

        static float Noise(float u,float v,int nx,int ny,int seed)
        {
            float x = u*nx, y = v*ny;
            int ix = (int)x, iy = (int)y;
            float dx = x-ix, dy = y-iy;
            dx = dx*dx*(3f-2f*dx); dy = dy*dy*(3f-2f*dy);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(ix,iy,seed),Hash((ix+1)%nx,iy,seed),dx),
                Mathf.Lerp(Hash(ix,(iy+1)%ny,seed),Hash((ix+1)%nx,(iy+1)%ny,seed),dx),dy);
        }

        static float Hash(int x,int y,int seed)
        {
            unchecked
            {
                uint value = (uint)(x*374761393+y*668265263+seed*1442695041);
                value = (value^(value>>13))*1274126177u;
                return ((value^(value>>16))&65535u)/65535f;
            }
        }

        static void Save(string path,int size,Color32[] pixels)
        {
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static Texture2D Import(string path,bool normal,bool srgb,int resolution)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter))
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType!=type || importer.sRGBTexture!=srgb || !importer.mipmapEnabled ||
                importer.maxTextureSize!=resolution || importer.anisoLevel!=8 ||
                importer.textureCompression!=TextureImporterCompression.CompressedHQ)
            {
                importer.textureType=type;
                importer.sRGBTexture=srgb;
                importer.mipmapEnabled=true;
                importer.maxTextureSize=resolution;
                importer.wrapMode=TextureWrapMode.Repeat;
                importer.filterMode=FilterMode.Trilinear;
                importer.anisoLevel=8;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureFolder(string parent,string child)
        {
            if (!AssetDatabase.IsValidFolder(parent+"/"+child)) AssetDatabase.CreateFolder(parent,child);
        }
    }
}
