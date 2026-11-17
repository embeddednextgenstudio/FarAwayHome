using System;
using System.IO;
using System.Linq;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class NaomiLocalImport
{
    const string Folder = "Assets/FarAwayHomeGenerated/Naomi";
    const string Models = "Assets/FPS/Animations/CompanionDesigner/Imported Models/";
    const string Options = "Assets/FPS/Resources/CompanionDesigner/Imported Options.asset";
    const string HairData = "C:/Users/peywa/AppData/Local/Temp/FAH-Naomi-Afro-mesh.bin";

    public static void Install()
    {
        var options = AssetDatabase.LoadAssetAtPath<HomeCompanionImports>(Options);
        var rose = options.Characters.Single(x => x.Label == "Rosey");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "Naomi");
        var hairColors = new[]
        {
            HairMaterial("Espresso",new Color(.13f,.082f,.060f)),
            HairMaterial("Honey",new Color(.56f,.38f,.16f)),
            HairMaterial("Auburn",new Color(.40f,.16f,.091f)),
            HairMaterial("Black",new Color(.076f,.064f,.062f)),
            HairMaterial("Chestnut",new Color(.27f,.15f,.083f))
        };

        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(rose.Model));
        try
        {
            root.name = "Naomi";
            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = skins.Single(x => x.name == "Rosey Body");
            var lashes = skins.Single(x => x.name == "Rosey Eyelashes");
            var previousHair = skins.Single(x => x.name == rose.Hair);
            var animator = root.GetComponent<Animator>();
            if (!animator || !animator.isHuman) throw new InvalidOperationException("Missing humanoid avatar");
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (!head) throw new InvalidOperationException("Could not find the head bone");

            body.sharedMesh = FaceMesh(body, "Naomi Body");
            lashes.sharedMesh = FaceMesh(lashes, "Naomi Eyelashes");
            body.sharedMaterials = body.sharedMaterials.Select(SkinMaterial).ToArray();
            previousHair.enabled = false;
            previousHair.sharedMesh = null;
            PrefabUtility.RecordPrefabInstancePropertyModifications(previousHair);

            var hair = new GameObject("Naomi Afro", typeof(SkinnedMeshRenderer)).GetComponent<SkinnedMeshRenderer>();
            hair.transform.SetParent(body.transform, false);
            hair.sharedMesh = HairMesh(hair.transform, head);
            hair.rootBone = head;
            hair.bones = new[] { head };
            hair.sharedMaterial = hairColors[0];
            hair.localBounds = hair.sharedMesh.bounds;

            var saved = PrefabUtility.SaveAsPrefabAsset(root, Models + "Naomi.prefab", out bool ok);
            if (!ok || !saved) throw new InvalidOperationException("Could not save Naomi prefab");
            var entry = new HomeCompanionImports.Character
            {
                Label = "Naomi", Model = saved, Hair = hair.name, Top = rose.Top, Bottom = rose.Bottom,
                HairColors = hairColors, Tops = rose.Tops, Bottoms = rose.Bottoms
            };
            int index = Array.FindIndex(options.Characters, item => item.Label == "Naomi");
            if (index < 0) options.Characters = options.Characters.Append(entry).ToArray();
            else options.Characters[index] = entry;
            EditorUtility.SetDirty(options);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Verify();
    }

    public static void Verify()
    {
        var options = AssetDatabase.LoadAssetAtPath<HomeCompanionImports>(Options);
        var entry = options.Characters.Last();
        if (entry.Label != "Naomi" || options.Characters[options.Characters.Length - 2].Label != "Rosey")
            throw new InvalidOperationException("Companion roster order is incorrect");
        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(entry.Model));
        try
        {
            var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var hair = renderers.Single(item => item.name == entry.Hair);
            var body = renderers.Single(item => item.name == "Rosey Body");
            if (!entry.Top.AllowedRenderer(renderers) || !entry.Bottom.AllowedRenderer(renderers) ||
                hair.bones.Length != 1 || body.sharedMesh.name != "Naomi Body" ||
                body.sharedMaterials.Count(mat => mat.name.StartsWith("Naomi ")) < 7 ||
                !root.GetComponent<Animator>().isHuman)
                throw new InvalidOperationException("Naomi is missing referenced companion assets");
            var baked = new Mesh();
            hair.BakeMesh(baked);
            if (baked.vertexCount != 39337) throw new InvalidOperationException("Unexpected baked hair geometry");
            Object.DestroyImmediate(baked);
            Debug.Log("NAOMI VERIFIED: appended preset, humanoid rig, outfit renderers, skin palette and skinned afro.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static bool AllowedRenderer(this string name, SkinnedMeshRenderer[] skins) =>
        skins.Any(item => item.name == name);

    static Material HairMaterial(string label, Color color)
    {
        var asset = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color, name = "Naomi Hair " + label };
        asset.SetFloat("_Smoothness", .24f);
        return Save(asset);
    }

    static Material SkinMaterial(Material original)
    {
        if (!original) return original;
        string[] prefixes = { "Body-", "Face-", "Ears-", "Legs-", "Arms-", "Lips-", "EyeSocket-", "GP_Torso" };
        if (!prefixes.Any(prefix => original.name.StartsWith(prefix))) return original;
        var mat = new Material(original) { name = "Naomi " + original.name };
        mat.color *= original.name.StartsWith("Lips-") ? new Color(.53f, .26f, .22f) : new Color(.45f, .24f, .145f);
        return Save(mat);
    }

    static Mesh HairMesh(Transform renderer, Transform head)
    {
        using var data = new BinaryReader(File.OpenRead(HairData));
        var vertices = new Vector3[data.ReadInt32()];
        var triangles = new int[data.ReadInt32()];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle()) * .01f;
        for (int i = 0; i < triangles.Length; i++) triangles[i] = data.ReadInt32();
        var mesh = new Mesh { name = "Naomi Afro Mesh", vertices = vertices, triangles = triangles };
        mesh.bindposes = new[] { head.worldToLocalMatrix * renderer.localToWorldMatrix };
        mesh.boneWeights = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, vertices.Length).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return Save(mesh);
    }

    static Mesh FaceMesh(SkinnedMeshRenderer renderer, string name)
    {
        var mesh = Object.Instantiate(renderer.sharedMesh);
        mesh.name = name;
        var vertices = mesh.vertices;
        var materials = renderer.sharedMaterials;
        var protectedVertices = new System.Collections.Generic.HashSet<int>();
        string[] ocular = { "Pupils", "EyeMoisture", "Cornea", "Irises", "Sclera" };
        for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            if (ocular.Any(prefix => materials[sub].name.StartsWith(prefix))) protectedVertices.UnionWith(mesh.GetIndices(sub));
        for (int i = 0; i < vertices.Length; i++)
        {
            if (protectedVertices.Contains(i)) continue;
            Vector3 revised = vertices[i] * 100f;
            Vector3 basis = revised;
            for (int j = 0; j < 3; j++) basis = revised - FaceDelta(basis, false);
            vertices[i] = (basis + FaceDelta(basis, true)) * .01f;
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        return Save(mesh);
    }

    static float Bell(float x) => Mathf.Exp(-x*x);
    static Vector3 FaceDelta(Vector3 p, bool naomi)
    {
        float x=p.x,y=p.y,z=p.z,a=Mathf.Abs(x);
        float strength=Mathf.Clamp01((-y-.045f)/.035f)*Mathf.Clamp01((z-1.56f)/.027f);
        if (strength==0) return Vector3.zero;
        float nose=Bell(a/.018f)*Bell((z-1.649f)/.015f),bridge=Bell(a/.016f)*Bell((z-1.671f)/.021f);
        float eyes=Bell((a-.037f)/.019f)*Bell((z-1.678f)/.013f),jaw=Bell((a-.049f)/.026f)*Bell((z-1.604f)/.025f);
        float chin=Bell(x/.028f)*Bell((z-1.597f)/.015f),corner=Mathf.Clamp((a-.034f)/.018f,-1f,1f);
        return strength*(naomi
            ? new Vector3(-x*(-.24f*nose-.12f*bridge+.025f*jaw),.0028f*nose+.0007f*bridge-.0008f*chin,.0005f*nose+eyes*(.0006f+.0015f*corner)-.001f*chin)
            : new Vector3(-x*(.19f*nose+.16f*bridge+.085f*jaw),.0044f*nose+.0013f*bridge+.0015f*chin,.0015f*nose+eyes*(.001f+.0012f*corner)-.0022f*chin));
    }

    static T Save<T>(T asset) where T : Object
    {
        string path = Folder + "/" + asset.name + (asset is Material ? ".mat" : ".asset");
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(asset, existing);
            Object.DestroyImmediate(asset);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
}
