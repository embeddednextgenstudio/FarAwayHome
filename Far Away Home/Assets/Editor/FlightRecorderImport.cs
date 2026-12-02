using System.Linq;
using System.IO;
using System.IO.Compression;
using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class FlightRecorderImport
{

    const string StartupImportKey = "FarAwayHome.MissionPropsPrepared";

    static FlightRecorderImport()
    {
        if (SessionState.GetBool(StartupImportKey, false)) return;
        // Preparing missing assets refreshes the database and may reload editor scripts.
        SessionState.SetBool(StartupImportKey, true);
        EditorApplication.delayCall += Prepare;
    }
    [MenuItem("Far Away Home/Prepare Flight Recorder")]
    static void Prepare()
    {
        PrepareModel("Assets/Flight recorder", "Assets/Resources/WorldAdditions/flight-recorder.prefab");
        PrepareModel("Assets/Scifi Computer", "Assets/Resources/WorldAdditions/scifi-computer.prefab");
        PrepareModel("Assets/Drop Pod/Drop down Pod", "Assets/Resources/WorldAdditions/drop-pod-closed.prefab");
        PrepareModel("Assets/Drop Pod/Opened Drop Pod", "Assets/Resources/WorldAdditions/drop-pod-open.prefab");
    }
    [MenuItem("Far Away Home/Prepare Drop Pods")]
    static void PreparePods()
    {
        PrepareModel("Assets/Drop Pod/Drop down Pod", "Assets/Resources/WorldAdditions/drop-pod-closed.prefab");
        PrepareModel("Assets/Drop Pod/Opened Drop Pod", "Assets/Resources/WorldAdditions/drop-pod-open.prefab");
    }
    [MenuItem("Far Away Home/Rebuild All Mission Props")]
    static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Prepare();
    }

    static void ExtractArchives(string source)
    {
        foreach (var zip in Directory.GetFiles(source, "*.zip", SearchOption.AllDirectories))
        {
            string target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(zip), Path.GetFileNameWithoutExtension(zip)));
            string prefix = target + Path.DirectorySeparatorChar;
            using (var archive = ZipFile.OpenRead(zip))
            {
                foreach (var entry in archive.Entries)
                {
                    string output = Path.GetFullPath(Path.Combine(target, entry.FullName));
                    if (!output.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Unsafe archive entry: " + entry.FullName);
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(output); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    if (!File.Exists(output)) entry.ExtractToFile(output);
                }
            }
        }
    }

    static void PrepareModel(string Source, string Destination)
    {
        if (!AssetDatabase.IsValidFolder(Source)) { Debug.LogWarning("Flight recorder source folder missing: " + Source); return; }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Destination))
        {
            if (Destination.EndsWith("drop-pod-open.prefab")) RepairOpenPodMaterial(Source, Destination);
        if (Destination.EndsWith("drop-pod-closed.prefab")) RepairClosedPodMaterial(Source, Destination);
        if (Destination.EndsWith("flight-recorder.prefab") || Destination.EndsWith("scifi-computer.prefab")) RepairMissionMaterials(Source, Destination);
            return;
        }
        try { ExtractArchives(Source); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); }
        catch (Exception ex) { Debug.LogError("Cannot extract mission assets from " + Source + ": " + ex); return; }
        var files = Directory.GetFiles(Source, "*", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/')).Where(p => !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).ToArray();
        var paths = files.Where(p => new[] { ".glb", ".gltf", ".fbx", ".obj", ".blend", ".dae", ".prefab" }
            .Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) != null)
            .OrderBy(p => p).ToArray();
        if (paths.Length > 1)
        {
            var preferred = paths.Where(p => Path.GetExtension(p).Equals(".glb", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (preferred.Length == 1) paths = preferred;
        }
        if (paths.Length != 1)
        {
            Debug.LogError("Asset preparation failed for " + Source + ": found " + paths.Length +
                " usable GameObjects. Candidates: " + string.Join(", ", paths) +
                ". Source files: " + string.Join(", ", files));
            return;
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
        if (!model) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/WorldAdditions")) AssetDatabase.CreateFolder("Assets/Resources","WorldAdditions");
        var instance = PrefabUtility.IsPartOfPrefabAsset(model) ? (GameObject)PrefabUtility.InstantiatePrefab(model) : UnityEngine.Object.Instantiate(model);
        if (!instance) { Debug.LogError("Could not instantiate " + paths[0]); return; }
        try {
            var saved = PrefabUtility.SaveAsPrefabAsset(instance, Destination);
            if (saved) Debug.Log("Prepared " + Destination + " from " + paths[0]);
            else Debug.LogError("Prefab save failed: " + Destination);
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
        if (Destination.EndsWith("drop-pod-open.prefab")) RepairOpenPodMaterial(Source, Destination);
        if (Destination.EndsWith("drop-pod-closed.prefab")) RepairClosedPodMaterial(Source, Destination);
        if (Destination.EndsWith("flight-recorder.prefab") || Destination.EndsWith("scifi-computer.prefab")) RepairMissionMaterials(Source, Destination);
    }
    static void RepairOpenPodMaterial(string source, string destination)
    {
        var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        string FindTexture(string name) => files.FirstOrDefault(p => Path.GetFileName(p).Equals(name, StringComparison.OrdinalIgnoreCase))?.Replace('\\', '/');
        var colorPath = FindTexture("materials_astro_drop_pod_pod_02out.jpg");
        var normalPath = FindTexture("materials_astro_drop_pod_pod_02_nout.jpg");
        if (colorPath == null) { Debug.LogWarning("Opened pod base texture not found"); return; }
        var color = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!color || !shader) { Debug.LogError("Opened pod texture or URP shader unavailable"); return; }
        const string materialPath = "Assets/Resources/WorldAdditions/drop-pod-open.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
        material.SetTexture("_BaseMap", color);
        material.SetColor("_BaseColor", Color.white);
        if (normalPath != null)
        {
            var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
        }
        EditorUtility.SetDirty(material);
        var root = PrefabUtility.LoadPrefabContents(destination);
        try
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] && slots[i].name.StartsWith("Pod_02", StringComparison.OrdinalIgnoreCase)) slots[i] = material;
                renderer.sharedMaterials = slots;
            }
            PrefabUtility.SaveAsPrefabAsset(root, destination);
            AssetDatabase.SaveAssets();
            Debug.Log("Repaired opened pod material: " + destination);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static void RepairClosedPodMaterial(string source, string destination)
    {
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(destination)) return;
        var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        string Find(string suffix) => files.FirstOrDefault(p => Path.GetFileName(p).Equals("spaceship02_default_" + suffix + ".png", StringComparison.OrdinalIgnoreCase))?.Replace('\\', '/');
        Texture2D Load(string suffix, bool normal = false)
        {
            var path = Find(suffix);
            if (path == null) return null;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (normal && imp != null && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        var color = Load("BaseColor");
        var normal = Load("Normal", true);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!color || !shader) { Debug.LogWarning("Closed pod color or shader missing"); return; }
        const string matPath = "Assets/Resources/WorldAdditions/drop-pod-closed.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", color);
        mat.SetColor("_BaseColor", Color.white);
        if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
        var metalPath = Find("Metallic");
        var roughPath = Find("Roughness");
        if (metalPath != null && roughPath != null)
        {
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D packed = null;
            try
            {
                if (ImageConversion.LoadImage(metal, File.ReadAllBytes(metalPath)) && ImageConversion.LoadImage(rough, File.ReadAllBytes(roughPath)))
                {
                    packed = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false, true);
                    var pixels = metal.GetPixels();
                    for (int y = 0; y < metal.height; y++)
                    for (int x = 0; x < metal.width; x++)
                    {
                        int i = y * metal.width + x;
                        pixels[i].a = 1f - rough.GetPixelBilinear((x + .5f) / metal.width, (y + .5f) / metal.height).r;
                    }
                    packed.SetPixels(pixels); packed.Apply();
                    const string path = "Assets/Resources/WorldAdditions/drop-pod-closed-metallic.png";
                    File.WriteAllBytes(path, packed.EncodeToPNG());
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp != null && (imp.sRGBTexture || imp.alphaSource != TextureImporterAlphaSource.FromInput))
                    { imp.sRGBTexture = false; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.SaveAndReimport(); }
                    mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(metal); UnityEngine.Object.DestroyImmediate(rough); if (packed) UnityEngine.Object.DestroyImmediate(packed); }
        }
        EditorUtility.SetDirty(mat);
        var root = PrefabUtility.LoadPrefabContents(destination);
        try
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots.Length == 1 || (slots[i] && slots[i].name.IndexOf("default", StringComparison.OrdinalIgnoreCase) >= 0)) slots[i] = mat;
                renderer.sharedMaterials = slots;
            }
            PrefabUtility.SaveAsPrefabAsset(root, destination);
            AssetDatabase.SaveAssets();
            Debug.Log("Repaired descending pod material: " + destination);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static void RepairMissionMaterials(string source, string destination)
    {
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(destination)) return;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) return;
        var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
            .Where(p => new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Select(p => p.Replace('\\', '/')).ToArray();
        string Key(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).Replace("4k", "");
        var bases = files.Where(p => Path.GetFileNameWithoutExtension(p).EndsWith("_BaseColor", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (bases.Length == 0) return;
        var root = PrefabUtility.LoadPrefabContents(destination);
        try
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!slots[i]) continue;
                    string key = Key(slots[i].name);
                    var matches = bases.Where(p => {
                        string k = Key(Path.GetFileNameWithoutExtension(p).Replace("_BaseColor", ""));
                        return key == k || (key.Length >= 4 && (k.Contains(key) || key.Contains(k)));
                    }).ToArray();
                    if (matches.Length != 1 && destination.EndsWith("flight-recorder.prefab"))
                    {
                        string meshKey = Key(renderer.name);
                        var groups = new[] { "bottomhemisphere", "upperhemisphere", "centraldetails", "bolt", "disk", "ground" };
                        string group = groups.FirstOrDefault(g => key.Contains(g)) ?? groups.FirstOrDefault(g => meshKey.Contains(g));
                        if (group != null) matches = bases.Where(p => Key(Path.GetFileNameWithoutExtension(p)).StartsWith(group)).ToArray();
                    }
                    if (matches.Length > 1)
                    {
                        var exact = matches.Where(p => Key(Path.GetFileNameWithoutExtension(p).Replace("_BaseColor", "")) == key).ToArray();
                        if (exact.Length == 1) matches = exact;
                        else if (matches.Select(p => Path.GetFileName(p)).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
                            matches = new[] { matches.OrderBy(p => p.Contains("/textures/") ? 0 : 1).ThenBy(p => p).First() };
                    }
                    if (matches.Length != 1) { Debug.LogWarning("Mission material unmatched: " + slots[i].name + " on " + renderer.name); continue; }
                    string basePath = matches[0];
                    string stem = Path.GetFileNameWithoutExtension(basePath);
                    stem = stem.Substring(0, stem.Length - "_BaseColor".Length);
                    string Find(string suffix) => files.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(stem + "_" + suffix, StringComparison.OrdinalIgnoreCase));
                    string path = "Assets/Resources/WorldAdditions/" + Path.GetFileNameWithoutExtension(destination) + "-" + Key(stem) + ".mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                    mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
                    mat.SetColor("_BaseColor", Color.white);
                    string normal = Find("Normal");
                    if (normal != null)
                    {
                        var imp = AssetImporter.GetAtPath(normal) as TextureImporter;
                        if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
                        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal)); mat.EnableKeyword("_NORMALMAP");
                    }
                    string metal = Find("Metallic"), rough = Find("Roughness");
                    if (metal != null && rough != null)
                    {
                        var m = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                        var q = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                        Texture2D packed = null;
                        try
                        {
                            if (ImageConversion.LoadImage(m, File.ReadAllBytes(metal)) && ImageConversion.LoadImage(q, File.ReadAllBytes(rough)))
                            {
                                packed = new Texture2D(m.width,m.height,TextureFormat.RGBA32,false,true);
                                var pixels = m.GetPixels();
                                for(int y=0;y<m.height;y++) for(int x=0;x<m.width;x++) pixels[y*m.width+x].a=1f-q.GetPixelBilinear((x+.5f)/m.width,(y+.5f)/m.height).r;
                                packed.SetPixels(pixels); packed.Apply();
                                string packedPath = Path.ChangeExtension(path, ".png");
                                File.WriteAllBytes(packedPath,packed.EncodeToPNG());
                                AssetDatabase.ImportAsset(packedPath,ImportAssetOptions.ForceSynchronousImport);
                                var imp=AssetImporter.GetAtPath(packedPath) as TextureImporter;
                                if(imp != null && (imp.sRGBTexture || imp.alphaSource != TextureImporterAlphaSource.FromInput)) { imp.sRGBTexture=false; imp.alphaSource=TextureImporterAlphaSource.FromInput; imp.SaveAndReimport(); }
                                mat.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath)); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Metallic",1); mat.SetFloat("_Smoothness",1);
                            }
                        }
                        finally { UnityEngine.Object.DestroyImmediate(m); UnityEngine.Object.DestroyImmediate(q); if(packed) UnityEngine.Object.DestroyImmediate(packed); }
                    }
                    EditorUtility.SetDirty(mat); slots[i]=mat;
                    Debug.Log("Mission material mapped: " + renderer.name + " -> " + stem);
                }
                renderer.sharedMaterials=slots;
            }
            PrefabUtility.SaveAsPrefabAsset(root,destination); AssetDatabase.SaveAssets();
            Debug.Log("Prepared mission materials: " + destination);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
