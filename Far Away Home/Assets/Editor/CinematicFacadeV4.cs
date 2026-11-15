using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public static class CinematicFacadeV4
    {
        const string Folder = "Assets/FAHGraphicsV4";
        const string Pilot = "FAH V4 - West Wall";
        const string PrefabPath = Folder + "/WestWall.prefab";
        const int Size = 1024;
        const int Mask = Size - 1;

        enum Surface { Titanium, Armor, Graphite, Glass, Cyan, Road, Floor }

        [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V4/Build Player Home Pilot")]
        public static void BuildPilot()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Main_Scene.unity" || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Main_Scene in Edit Mode.");

            var wall = GameObject.Find("FAH_ReadyMade_PlayerHome/Level 1/West Wall");
            if (wall == null || !wall.TryGetComponent<MeshRenderer>(out var renderer))
                throw new InvalidOperationException("The solid player-home west wall is missing.");

            Material[] library = BuildLibrary();
            Bounds bounds = renderer.bounds;
            var parent = wall.transform.parent;
            GameObject existing = null;
            foreach (Transform child in parent)
            {
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject) == PrefabPath)
                    existing = child.gameObject;
            }
            if (existing != null) Undo.DestroyObjectImmediate(existing);
            CreatePrefabInstance(parent, bounds, library);
            foreach (Transform child in wall.transform)
            {
                if (child.name != "FAH_V2_VisualFacade" && child.name != "FAH_V2_Facade" &&
                    child.name != "FAH_V3_DetailedFacade") continue;
                Undo.RecordObject(child.gameObject, "Hide superseded wall facade");
                child.gameObject.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = null;
            FramePilot();
        }

        [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V4/Frame Player Home Pilot")]
        public static void FramePilot()
        {
            var facade = GameObject.Find(Pilot);
            var view = SceneView.lastActiveSceneView;
            if (view == null || facade == null) return;
            view.orthographic = false;
            view.LookAtDirect(facade.transform.position, Quaternion.LookRotation(new Vector3(1f, -.07f, -.19f)), 6.0f);
            view.Repaint();
        }

        static void CreatePrefabInstance(Transform parent, Bounds bounds, Material[] library)
        {
            var mesh = BuildFacade(bounds.size.z, bounds.size.y);
            string meshPath = Folder + "/WestWall.asset";
            var stored = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (stored == null)
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
                stored = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, stored);
                EditorUtility.SetDirty(stored);
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            var model = new GameObject(Pilot);
            model.AddComponent<MeshFilter>().sharedMesh = stored;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { library[2], library[0], library[1], library[4] };
            renderer.shadowCastingMode = ShadowCastingMode.On;
            AddFill(model.transform, bounds.size.z);
            AddReflection(model.transform, bounds.size.z, bounds.size.y);
            var prefab = PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);
            UnityEngine.Object.DestroyImmediate(model);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(instance, "Add V4 exterior facade");
            instance.name = Pilot;
            instance.transform.SetPositionAndRotation(
                new Vector3(bounds.min.x - .02f, bounds.center.y, bounds.center.z),
                Quaternion.LookRotation(Vector3.left, Vector3.up));
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            AssetDatabase.SaveAssets();
        }

        static void AddFill(Transform parent, float width)
        {
            var fixture = new GameObject("Cool Exterior Fill");
            fixture.transform.SetParent(parent, false);
            fixture.transform.localPosition = new Vector3(-width * .24f, 4.8f, 6.5f);
            fixture.transform.localRotation = Quaternion.LookRotation(-fixture.transform.localPosition);
            var fill = fixture.AddComponent<Light>();
            fill.type = LightType.Spot;
            fill.color = new Color(.52f, .72f, 1f);
            fill.intensity = 65f;
            fill.range = 16f;
            fill.spotAngle = 81f;
            fill.innerSpotAngle = 61f;
            fill.shadows = LightShadows.None;
        }

        static void AddReflection(Transform parent, float width, float height)
        {
            const string path = Folder + "/CoolExteriorReflection.asset";
            var environment = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (environment == null)
            {
                const int edge = 64;
                environment = new Cubemap(edge, TextureFormat.RGBAHalf, true) { name = "CoolExteriorReflection" };
                var pixels = new Color[edge * edge];
                var keyDirection = new Vector3(-.75f, .50f, .43f).normalized;
                var rimDirection = new Vector3(.70f, .40f, .54f).normalized;
                for (int face = 0; face < 6; face++)
                {
                    for (int y = 0; y < edge; y++)
                    for (int x = 0; x < edge; x++)
                    {
                        float u = 2f * (x + .5f) / edge - 1f, v = 2f * (y + .5f) / edge - 1f;
                        Vector3 direction = FaceDirection((CubemapFace)face, u, v).normalized;
                        Color sky = Color.Lerp(new Color(.075f, .057f, .068f), new Color(.26f, .34f, .47f),
                            Mathf.SmoothStep(0f, 1f, (direction.y + .30f) * .92f));
                        float key = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(direction, keyDirection)), 8f);
                        float rim = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(direction, rimDirection)), 11f);
                        pixels[y * edge + x] = sky + new Color(.64f, .83f, 1f) * key * .78f +
                            new Color(.48f, .25f, .62f) * rim * .32f;
                    }
                    environment.SetPixels(pixels, (CubemapFace)face);
                }
                environment.Apply(true);
                AssetDatabase.CreateAsset(environment, path);
            }

            var probeObject = new GameObject("Local Exterior Reflection");
            probeObject.transform.SetParent(parent, false);
            probeObject.transform.localPosition = Vector3.forward * 1.4f;
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = environment;
            // ReflectionProbe bounds are world-aligned even when the facade is rotated.
            probe.size = new Vector3(3.25f, height + .7f, width + 1f);
            probe.blendDistance = .15f;
            probe.intensity = .9f;
            probe.importance = 2;
        }

        static Vector3 FaceDirection(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1, v, -u);
                case CubemapFace.NegativeX: return new Vector3(-1, v, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1, -v);
                case CubemapFace.NegativeY: return new Vector3(u, -1, v);
                case CubemapFace.PositiveZ: return new Vector3(u, v, 1);
                default: return new Vector3(-u, v, -1);
            }
        }

        [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V4/Regenerate Procedural Maps")]
        public static void RegenerateMaps()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "FAHGraphicsV4");
            foreach (Surface kind in Enum.GetValues(typeof(Surface))) WriteMaps(kind, Folder + "/" + kind);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildLibrary();
            AssetDatabase.SaveAssets();
        }

        static Material[] BuildLibrary()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "FAHGraphicsV4");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit is required.");
            var kinds = (Surface[])Enum.GetValues(typeof(Surface));
            var materials = new Material[kinds.Length];
            foreach (var kind in kinds)
            {
                string stem = Folder + "/" + kind;
                if (!File.Exists(stem + "_Base.png")) WriteMaps(kind, stem);
                var material = AssetDatabase.LoadAssetAtPath<Material>(stem + ".mat");
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, stem + ".mat");
                }
                material.SetTexture("_BaseMap", Import(stem + "_Base.png", false, true));
                material.SetTexture("_BumpMap", Import(stem + "_Normal.png", true, false));
                material.SetTexture("_MetallicGlossMap", Import(stem + "_MetalSmooth.png", false, false));
                material.SetTexture("_OcclusionMap", Import(stem + "_AO.png", false, false));
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_BumpScale", kind == Surface.Glass ? .25f : .8f);
                material.SetFloat("_OcclusionStrength", .75f);
                if (kind == Surface.Cyan)
                {
                    material.SetTexture("_EmissionMap", Import(stem + "_Emission.png", false, true));
                    material.SetColor("_EmissionColor", new Color(.10f, .85f, 1f) * 2.2f);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                EditorUtility.SetDirty(material);
                materials[(int)kind] = material;
            }
            return materials;
        }

        static Texture2D Import(string path, bool normal, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
            }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != srgb ||
                importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != 8)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = Size;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void WriteMaps(Surface kind, string stem)
        {
            var albedo = new Color32[Size * Size];
            var metal = new Color32[albedo.Length];
            var ao = new Color32[albedo.Length];
            var height = new float[albedo.Length];
            var normals = new Color32[albedo.Length];
            var emission = kind == Surface.Cyan ? new Color32[albedo.Length] : null;
            var colors = new[] { new Color32(164, 184, 199, 255), new Color32(123, 151, 176, 255),
                new Color32(45, 56, 67, 255), new Color32(27, 48, 69, 255), new Color32(54, 149, 167, 255),
                new Color32(47, 52, 57, 255), new Color32(91, 101, 109, 255) };
            float[] metals = { .83f, .76f, .48f, .10f, .18f, .05f, .61f };
            float[] smoothness = { .58f, .49f, .36f, .90f, .60f, .22f, .38f };
            int variant = (int)kind;
            Color32 color = colors[variant];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float broad = Noise(x, y, 64, 64, variant);
                float fine = Hash(x, y, variant) - .5f;
                float grain = Noise(x, y, 128, 2, variant + 9) - .5f;
                int panelX = (x + (y / 256 % 2) * 113) & 511;
                int panelY = y & 255;
                float seam = Mathf.SmoothStep(0, 1, Mathf.Min(Edge(panelX, 512), Edge(panelY, 256)) / 9f);
                float rail = Mathf.SmoothStep(0, 1, Edge(y, 64) / 5f);
                float scratch = Hash(y / 2, 0, variant + 2) > .971f
                    ? Mathf.SmoothStep(.55f, .82f, Noise(x, y, 64, 16, 71)) : 0;
                float detail = 1, wear = 0, relief = 0;
                switch (kind)
                {
                    case Surface.Titanium: wear = grain * .13f + scratch * .07f; relief = grain * .19f - scratch * .13f; break;
                    case Surface.Armor: detail = seam; wear = grain * .11f; relief = seam * 1.8f; break;
                    case Surface.Graphite: detail = Mathf.Lerp(.58f, 1f, rail); relief = rail * .62f + grain * .12f; break;
                    case Surface.Glass: wear = broad * .06f; relief = fine * .014f; break;
                    case Surface.Cyan: detail = Mathf.Lerp(.76f, 1f, rail); relief = rail * .14f; break;
                    case Surface.Road: detail = Mathf.Lerp(.79f, 1f, seam); wear = fine * .28f; relief = fine * .32f + seam * .17f; break;
                    case Surface.Floor:
                        float stud = Mathf.Clamp01(1f - (Mathf.Abs((x & 31) - 16) + Mathf.Abs((y & 31) - 16)) / 10f);
                        detail = Mathf.Lerp(.72f, 1f, seam); wear = stud * .14f; relief = stud * .55f + seam * .48f; break;
                }
                float tint = (.94f + broad * .10f + fine * .04f + wear) * Mathf.Lerp(.45f, 1f, detail);
                albedo[i] = new Color32(Channel(color.r * tint), Channel(color.g * tint), Channel(color.b * tint), 255);
                metal[i] = new Color32(Unit(metals[variant] * detail), 0, 0,
                    Unit(smoothness[variant] + grain * .17f - scratch * .16f - (1f - detail) * .20f));
                byte cavity = Unit(Mathf.Lerp(.58f, 1f, detail));
                ao[i] = new Color32(cavity, cavity, cavity, 255);
                height[i] = relief + fine * (kind == Surface.Glass ? .01f : .054f);
                if (emission != null)
                {
                    byte light = Unit((.76f + broad * .24f) * detail);
                    emission[i] = new Color32(light, light, light, 255);
                }
            }
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = height[y * Size + ((x - 1) & Mask)] - height[y * Size + ((x + 1) & Mask)];
                float dy = height[((y - 1) & Mask) * Size + x] - height[((y + 1) & Mask) * Size + x];
                Vector3 n = new Vector3(dx, dy, 1f).normalized;
                normals[y * Size + x] = new Color32(Unit(n.x * .5f + .5f), Unit(n.y * .5f + .5f), Unit(n.z * .5f + .5f), 255);
            }
            Write(stem + "_Base.png", albedo);
            Write(stem + "_Normal.png", normals);
            Write(stem + "_MetalSmooth.png", metal);
            Write(stem + "_AO.png", ao);
            if (emission != null) Write(stem + "_Emission.png", emission);
        }

        static int Edge(int x, int span) => Mathf.Min(x, span - x);
        static byte Channel(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
        static byte Unit(float v) => Channel(v * 255f);

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 65535u) / 65535f;
            }
        }

        static float Noise(int x, int y, int sx, int sy, int seed)
        {
            var u = (x % sx) / (float)sx;
            var v = (y % sy) / (float)sy;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            int i = x / sx, j = y / sy;
            int nextI = (i + 1) % (Size / sx), nextJ = (j + 1) % (Size / sy);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j, seed), Hash(nextI, j, seed), u),
                Mathf.Lerp(Hash(i, nextJ, seed), Hash(nextI, nextJ, seed), u), v);
        }

        static void Write(string path, Color32[] pixels)
        {
            var map = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                map.SetPixels32(pixels);
                map.Apply();
                File.WriteAllBytes(path, map.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        static Mesh BuildFacade(float width, float height)
        {
            var geometry = new FacadeMesh();
            float left = -width * .5f + .09f, bottom = -height * .5f + .10f;
            width -= .18f;
            height -= .20f;
            geometry.Plate(left, bottom, width, height, .015f, .035f, .045f, 0);
            float[] columns = { .19f, .26f, .14f, .24f, .17f };
            float cursor = left;
            for (int i = 0; i < columns.Length; i++)
            {
                float bay = columns[i] * width;
                float x = cursor + .035f, w = bay - .070f;
                float split = height * (i % 2 == 0 ? .43f : .60f);
                geometry.Plate(x, bottom + .10f, w, split - .15f, .055f, .11f, .12f, i == 2 ? 2 : 1);
                geometry.Plate(x, bottom + split + .044f, w, height - split - .15f, .055f, .14f, .12f, i == 1 || i == 4 ? 2 : 1);
                if (i == 0 || i == 3)
                {
                    float ventWidth = w * .61f, ventX = x + w * .19f, ventY = bottom + split + .32f;
                    geometry.Plate(ventX, ventY, ventWidth, .42f, .14f, .19f, .055f, 0);
                    for (int slat = 0; slat < 4; slat++)
                        geometry.Plate(ventX + .08f, ventY + .06f + slat * .082f, ventWidth - .16f, .035f, .19f, .223f, .011f, 2);
                }
                if (i != 2)
                {
                    float channelX = x + w * .13f, channelY = bottom + split - .035f;
                    geometry.Plate(channelX, channelY, w * .74f, .075f, .037f, .074f, .018f, 0);
                    geometry.Plate(channelX + .043f, channelY + .027f, w * .74f - .086f, .021f, .074f, .081f, .007f, 3);
                }
                for (int end = 0; end < 2; end++)
                {
                    float boltX = end == 0 ? x + .15f : x + w - .20f;
                    geometry.Plate(boltX, bottom + .23f, .05f, .05f, .11f, .13f, .014f, 0);
                    geometry.Plate(boltX, bottom + height - .24f, .05f, .05f, .14f, .16f, .014f, 0);
                }
                cursor += bay;
            }
            return geometry.Finish();
        }

        sealed class FacadeMesh
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] indices = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            public void Plate(float x, float y, float w, float h, float back, float front, float cut, int material)
            {
                Vector2[] outline = {
                    new Vector2(x + cut, y), new Vector2(x + w - cut, y),
                    new Vector2(x + w, y + cut), new Vector2(x + w, y + h - cut),
                    new Vector2(x + w - cut, y + h), new Vector2(x + cut, y + h),
                    new Vector2(x, y + h - cut), new Vector2(x, y + cut)
                };
                var center = new Vector2(x + w / 2f, y + h / 2f);
                float inset = Mathf.Min(cut * .42f, (front - back) * .48f);
                int start = vertices.Count;
                foreach (var p in outline) Add(Vector2.MoveTowards(p, center, inset), front);
                for (int i = 1; i < outline.Length - 1; i++)
                    indices[material].AddRange(new[] { start, start + i, start + i + 1 });
                for (int i = 0; i < outline.Length; i++)
                {
                    int next = (i + 1) % outline.Length;
                    var a = outline[i];
                    var b = outline[next];
                    Quad(a, back, b, back, b, front - inset, a, front - inset, material);
                    Quad(a, front - inset, b, front - inset, Vector2.MoveTowards(b, center, inset), front,
                        Vector2.MoveTowards(a, center, inset), front, material);
                }
            }

            void Quad(Vector2 a, float za, Vector2 b, float zb, Vector2 c, float zc, Vector2 d, float zd, int material)
            {
                int start = vertices.Count;
                float length = Vector2.Distance(a, b) * .72f;
                Add(a, za); Add(b, zb); Add(c, zc); Add(d, zd);
                uv[start] = Vector2.zero;
                uv[start + 1] = new Vector2(length, 0);
                uv[start + 2] = new Vector2(length, Mathf.Max(.002f, zc - zb) * .72f);
                uv[start + 3] = new Vector2(0, Mathf.Max(.002f, zd - za) * .72f);
                indices[material].AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            void Add(Vector2 v, float depth)
            {
                vertices.Add(new Vector3(v.x, v.y, depth));
                uv.Add(v * .72f);
            }

            public Mesh Finish()
            {
                var mesh = new Mesh { name = "WestWall", subMeshCount = indices.Length };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
