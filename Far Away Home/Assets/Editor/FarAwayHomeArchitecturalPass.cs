#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Non-destructive architecture polish: structural columns and sci-fi panel materials.</summary>
public static class FarAwayHomeArchitecturalPass
{
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string SupportsRoot = "FAH Structural Platform Supports";
    const string TerrainRoot = "FAH Mars Planetary Surroundings";

    [MenuItem("Tools/Far Away Home/World/Add Pillars Under Selected Platforms")]
    static void AddPillars()
    {
        GameObject marsRoot = GameObject.Find(TerrainRoot);
        MeshCollider terrain = marsRoot != null ? marsRoot.GetComponentInChildren<MeshCollider>() : null;
        if (terrain == null || terrain.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Platform pillars", "Generate the Mars terrain first and ensure its MeshCollider is enabled.", "OK");
            return;
        }
        Transform[] selected = Selection.transforms;
        if (selected.Length == 0)
        {
            EditorUtility.DisplayDialog("Platform pillars", "Select platform floor meshes or building parents in the Hierarchy.", "OK");
            return;
        }
        GameObject root = GameObject.Find(SupportsRoot);
        if (root == null)
        {
            root = new GameObject(SupportsRoot);
            Undo.RegisterCreatedObjectUndo(root, "Create structural supports");
        }
        Material structural = Material("FAH Support Alloy", new Color(.25f,.31f,.38f), null);
        Material accent = Material("FAH Support Accent", new Color(.03f,.69f,.85f), null);
        int made = 0, skipped = 0;
        List<string> diagnostics = new List<string>();
        HashSet<Transform> seen = new HashSet<Transform>();
        foreach (Transform selectedObject in selected)
        {
            if (selectedObject == null || selectedObject == root.transform ||
                selectedObject == marsRoot.transform || selectedObject.IsChildOf(root.transform) ||
                selectedObject.IsChildOf(marsRoot.transform)) continue;
            // A selected building parent can contain many walls; prefer its widest thin floor.
            Renderer source = FindFloorRenderer(selectedObject);
            if (source == null)
            {
                skipped++;
                diagnostics.Add(selectedObject.name + ": no suitable horizontal floor renderer");
                continue;
            }
            Transform floor = source.transform;
            if (!seen.Add(floor)) continue;
            Bounds b = source.bounds;
            string name = "Supports for " + floor.name + " [" + floor.GetEntityId() + "]";
            if (root.transform.Find(name) != null || root.transform.Find("Supports for " + floor.name) != null)
            {
                skipped++;
                diagnostics.Add(floor.name + ": supports already exist");
                continue;
            }
            GameObject group = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(group, "Create support group");
            group.transform.SetParent(root.transform, true);
            float insetX = Mathf.Min(5f, b.extents.x * .55f);
            float insetZ = Mathf.Min(5f, b.extents.z * .55f);
            Vector3[] offsets = {
                new Vector3(-insetX,0,-insetZ), new Vector3(insetX,0,-insetZ),
                new Vector3(-insetX,0,insetZ), new Vector3(insetX,0,insetZ)
            };
            int groupCount = 0;
            foreach (Vector3 offset in offsets)
            {
                Vector3 top = new Vector3(b.center.x + offset.x, b.min.y + .2f, b.center.z + offset.z);
                RaycastHit hit;
                // Ray from above the terrain collider, not from an arbitrary fixed height.
                float rayStart = Mathf.Max(top.y, terrain.bounds.max.y) + 10f;
                if (!terrain.Raycast(new Ray(new Vector3(top.x, rayStart, top.z), Vector3.down),
                    out hit, rayStart - terrain.bounds.min.y + 20f)) continue;
                float height = top.y - hit.point.y;
                if (height < .5f || height > 600f) continue;
                Vector3 center = new Vector3(top.x, hit.point.y + height * .5f, top.z);
                MakeBox(group.transform, "Load-bearing column", center, new Vector3(2.6f,height,2.6f), structural);
                MakeBox(group.transform, "Column foundation", new Vector3(top.x,hit.point.y + .4f,top.z),new Vector3(4f,.8f,4f),structural);
                MakeBox(group.transform, "Column capital", new Vector3(top.x,top.y - .3f,top.z),new Vector3(3.8f,.6f,3.8f),structural);
                MakeBox(group.transform, "Illuminated vertical strip", center + new Vector3(0,0,1.34f),
                    new Vector3(.22f,Mathf.Max(.2f,height - 1f),.07f),accent);
                made++;
                groupCount++;
            }
            if (groupCount == 0)
            {
                Undo.DestroyObjectImmediate(group);
                skipped++;
                diagnostics.Add(floor.name + ": no terrain beneath floor, or floor is at/below terrain");
            }
        }
        if (made > 0) EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        string details = diagnostics.Count == 0 ? "" : "\\n\\nSkipped:\\n" + string.Join("\\n", diagnostics.ToArray());
        string message = "Created " + made + " columns; skipped " + skipped +
            " platforms. Inspect the generated columns in Scene view and save." + details;
        Debug.Log("[FAH Platform Supports] " + message.Replace("\\n", "\n"));
        EditorUtility.DisplayDialog("Platform supports", message.Replace("\\n", "\n"), "OK");
    }

    static Renderer FindFloorRenderer(Transform selected)
    {
        Renderer best = null;
        float bestArea = 0f;
        foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = renderer.bounds;
            if (b.size.x < 4f || b.size.z < 4f || b.size.y > 4f) continue;
            string name = renderer.gameObject.name.ToLowerInvariant();
            float score = b.size.x * b.size.z;
            if (name.Contains("floor") || name.Contains("platform") || name.Contains("deck") ||
                name.Contains("plane") || name.Contains("foundation")) score *= 4f;
            if (score <= bestArea) continue;
            best = renderer;
            bestArea = score;
        }
        return best;
    }

    [MenuItem("Tools/Far Away Home/World/Apply Sci-Fi Panels To Generated Walls")]
    static void WallPass()
    {
        string[] generatedRoots = {
            "FAH Giant Spaceship - Generated", "FAH Mission 01 - Research Station"
        };
        List<Renderer> targets = new List<Renderer>();
        foreach (string name in generatedRoots)
        {
            GameObject root = GameObject.Find(name);
            if (root == null) continue;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = renderer.gameObject.name.ToLowerInvariant();
                if (n.Contains("wall") || n.Contains("hull") || n.Contains("bulkhead") ||
                    n.Contains("corridor") || n.Contains("passage left") || n.Contains("passage right"))
                    targets.Add(renderer);
            }
        }
        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog("Sci-fi wall panels", "No generated spaceship/station walls found. This pass intentionally avoids modifying imported assets and unrelated scene objects.", "OK");
            return;
        }
        Texture2D texture = PanelTexture();
        Material panel = Material("FAH Sci-Fi Wall Panels", Color.white, texture);
        int changed = 0;
        foreach (Renderer renderer in targets)
        {
            // Preserve multi-material meshes and existing custom art. Only primitive single-material walls are changed.
            if (!(renderer is MeshRenderer) || renderer.sharedMaterials.Length != 1) continue;
            Undo.RecordObject(renderer, "Apply sci-fi wall panel material");
            renderer.sharedMaterial = panel;
            EditorUtility.SetDirty(renderer);
            changed++;
        }
        EditorSceneManager.MarkSceneDirty(targets[0].gameObject.scene);
        EditorUtility.DisplayDialog("Sci-fi walls", "Applied tiled panel texture to " + changed + " generated wall renderers. Existing imported/custom materials and non-wall objects were left untouched. Save the scene.", "OK");
    }

    static void MakeBox(Transform parent,string name,Vector3 position,Vector3 scale,Material mat)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(box, "Create structural support");
        box.name = name;
        box.transform.SetParent(parent,true);
        box.transform.position = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material Material(string name, Color color, Texture2D texture)
    {
        EnsureFolder();
        string path = Folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader);
        mat.name = name;
        mat.color = color;
        if (texture != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap",texture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex",texture);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static Texture2D PanelTexture()
    {
        EnsureFolder();
        string path = Folder + "/FAH_SciFi_Wall_Panels.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        const int size = 512;
        Texture2D tex = new Texture2D(size,size,TextureFormat.RGB24,false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int px = x % 128, py = y % 128;
            bool seam = px < 4 || py < 4 || px > 123 || py > 123;
            bool inner = px < 10 || py < 10 || px > 117 || py > 117;
            bool groove = (px > 24 && px < 28 && py > 18 && py < 110) ||
                          (px > 100 && px < 104 && py > 18 && py < 110);
            bool lamp = py > 44 && py < 85 && ((px > 31 && px < 38) || (px > 90 && px < 97));
            float grain = Mathf.PerlinNoise(x*.09f,y*.09f)*.075f;
            Color c = new Color(.46f + grain,.50f + grain,.54f + grain);
            if (inner) c = new Color(.25f,.29f,.33f);
            if (seam) c = new Color(.10f,.13f,.17f);
            if (groove) c = new Color(.13f,.19f,.23f);
            if (lamp) c = new Color(.48f,.92f,1f);
            tex.SetPixel(x,y,c);
        }
        tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
    }
}
#endif
