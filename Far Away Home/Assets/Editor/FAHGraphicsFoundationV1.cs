#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Opt-in URP graphics foundation. Creates shared PBR materials and local lighting aids.
/// Does not alter render pipeline assets, scenes, meshes, or existing materials globally.
/// </summary>
public sealed class FAHGraphicsFoundationV1 : EditorWindow
{
    enum Surface { BrushedTitanium, DarkAlloy, Concrete, RoadAsphalt, TintedGlass, NeonCyan, NeonMagenta }
    const string Folder = "Assets/FAHGraphicsFoundation";
    const string Materials = Folder + "/Materials";
    Transform target;
    Surface surface;
    Texture2D albedo, normal, metallicSmoothness, occlusion;
    float metallic = .65f;
    float smoothness = .5f;
    bool includeChildren = true;
    bool addReflectionProbe = true;
    bool addFillLights;
    float probeSize = 18f;
    float lightIntensity = 1.3f;
    static readonly string[] Names = { "BrushedTitanium", "DarkAlloy", "Concrete", "RoadAsphalt", "TintedGlass", "NeonCyan", "NeonMagenta" };
    static readonly Color[] Colors = {
        new Color(.35f,.46f,.57f), new Color(.055f,.085f,.13f),
        new Color(.23f,.26f,.31f), new Color(.075f,.085f,.1f),
        new Color(.09f,.27f,.4f), new Color(.015f,.8f,1f), new Color(1f,.055f,.65f)
    };
    static readonly float[] Metals = { .85f,.8f,.08f,.03f,.1f,.1f,.1f };
    static readonly float[] Smooth = { .68f,.48f,.25f,.2f,.78f,.65f,.65f };

    [MenuItem("Tools/Far Away Home/World/Visuals/Graphics Foundation V1")]
    static void Open() => GetWindow<FAHGraphicsFoundationV1>("Graphics Foundation");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Create reusable URP PBR materials, optionally apply one to selected renderers, and install local reflection/fill-light aids. No global changes. Start with one test building.", MessageType.Info);
        if(GUILayout.Button("1. Create / Update Shared Material Library")) CreateLibrary();
        EditorGUILayout.Space();
        target=(Transform)EditorGUILayout.ObjectField("Target building or object",target,typeof(Transform),true);
        if(GUILayout.Button("Use Selected Object") && Selection.activeTransform) target=Selection.activeTransform;
        surface=(Surface)EditorGUILayout.EnumPopup("Surface preset",surface);
        includeChildren=EditorGUILayout.Toggle("Include child renderers",includeChildren);
        EditorGUILayout.HelpBox("Applying a surface changes material references on target renderers (Undo supported). Use only on selected architecture; it does not modify other objects sharing old materials.",MessageType.None);
        if(GUILayout.Button("2. Apply Preset To Target")) ApplySurface();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Optional PBR Texture Inputs",EditorStyles.boldLabel);
        albedo=(Texture2D)EditorGUILayout.ObjectField("Base color map",albedo,typeof(Texture2D),false);
        normal=(Texture2D)EditorGUILayout.ObjectField("Normal map",normal,typeof(Texture2D),false);
        metallicSmoothness=(Texture2D)EditorGUILayout.ObjectField("Metallic + smoothness map",metallicSmoothness,typeof(Texture2D),false);
        occlusion=(Texture2D)EditorGUILayout.ObjectField("Occlusion map",occlusion,typeof(Texture2D),false);
        metallic=EditorGUILayout.Slider("Metallic multiplier",metallic,0f,1f);
        smoothness=EditorGUILayout.Slider("Smoothness multiplier",smoothness,0f,1f);
        if(GUILayout.Button("3. Create Custom Textured Material")) CreateCustom();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Local Lighting",EditorStyles.boldLabel);
        addReflectionProbe=EditorGUILayout.Toggle("Add reflection probe",addReflectionProbe);
        addFillLights=EditorGUILayout.Toggle("Add two soft fill lights",addFillLights);
        probeSize=EditorGUILayout.Slider("Probe coverage (metres)",probeSize,6f,70f);
        lightIntensity=EditorGUILayout.Slider("Fill light intensity",lightIntensity,.1f,3f);
        if(GUILayout.Button("4. Add / Refresh Local Lighting")) AddLighting();
        EditorGUILayout.HelpBox("Reflection probes are Baked mode by default: bake lighting/reflections in Unity after placement. Optional fill lights are real-time and can impact performance. No post-processing or render-pipeline settings are overwritten.",MessageType.Info);
    }

    static bool EnsureFolders()
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FAHGraphicsFoundation");
        if(!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder(Folder,"Materials");
        if(!Shader.Find("Universal Render Pipeline/Lit"))
        {
            EditorUtility.DisplayDialog("URP Lit shader unavailable","This tool requires a project with the Universal Render Pipeline/Lit shader. No assets were modified.","OK");
            return false;
        }
        return true;
    }

    static Material MakeMaterial(string name,Color color,float metal,float gloss,bool emissive)
    {
        string path=Materials+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m)
        {
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name };
            AssetDatabase.CreateAsset(m,path);
        }
        Undo.RecordObject(m,"Update graphics foundation material");
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Metallic",metal);
        m.SetFloat("_Smoothness",gloss);
        if(emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",color*2.5f);
            m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    void CreateLibrary()
    {
        if(!EnsureFolders()) return;
        for(int i=0;i<Names.Length;i++)
            MakeMaterial("FAH_"+Names[i],Colors[i],Metals[i],Smooth[i],i>=5);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Graphics] Shared URP material library ready in "+Materials);
    }

    void ApplySurface()
    {
        if(!target || !target.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Choose a scene target","Select a building or mesh in the active scene.","OK");
            return;
        }
        if(!EnsureFolders()) return;
        int index=(int)surface;
        var mat=MakeMaterial("FAH_"+Names[index],Colors[index],Metals[index],Smooth[index],index>=5);
        var renderers=includeChildren?target.GetComponentsInChildren<MeshRenderer>(true):
            target.GetComponents<MeshRenderer>();
        int count=0;
        foreach(var r in renderers)
        {
            // Only standard mesh renderers; skip particles, decals and skinned characters.
            if(!r) continue;
            Undo.RecordObject(r,"Apply FAH graphics material");
            var slots=r.sharedMaterials;
            for(int i=0;i<slots.Length;i++) slots[i]=mat;
            r.sharedMaterials=slots;
            EditorUtility.SetDirty(r);
            count++;
        }
        if(count>0) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Graphics] Applied "+surface+" to "+count+" mesh renderers. Undo can restore original assignments.",target);
    }

    void CreateCustom()
    {
        if(!EnsureFolders()) return;
        string path=AssetDatabase.GenerateUniqueAssetPath(Materials+"/FAH_CustomPBR.mat");
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name="FAH_CustomPBR" };
        mat.SetFloat("_Metallic",metallic);
        mat.SetFloat("_Smoothness",smoothness);
        if(albedo) mat.SetTexture("_BaseMap",albedo);
        if(normal)
        {
            mat.SetTexture("_BumpMap",normal);
            mat.EnableKeyword("_NORMALMAP");
            var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
            if(importer && importer.textureType!=TextureImporterType.NormalMap)
                Debug.LogWarning("[FAH Graphics] Normal map texture should be imported as Texture Type: Normal map.");
        }
        if(metallicSmoothness)
        {
            mat.SetTexture("_MetallicGlossMap",metallicSmoothness);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if(occlusion) mat.SetTexture("_OcclusionMap",occlusion);
        AssetDatabase.CreateAsset(mat,path);
        AssetDatabase.SaveAssets();
        Selection.activeObject=mat;
        Debug.Log("[FAH Graphics] Created custom PBR material: "+path+". Assign it to your desired meshes.");
    }

    void AddLighting()
    {
        if(!target || !target.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Choose a building","Select a building root first.","OK");
            return;
        }
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        const string groupName="FAH_Graphics_LocalLighting";
        var old=target.Find(groupName);
        if(old) Undo.DestroyObjectImmediate(old.gameObject);
        var group=new GameObject(groupName);
        Undo.RegisterCreatedObjectUndo(group,"Create local graphics lighting");
        group.transform.SetParent(target,false);
        group.transform.localPosition=Vector3.zero;
        if(addReflectionProbe)
        {
            var probe=new GameObject("Baked Reflection Probe");
            Undo.RegisterCreatedObjectUndo(probe,"Create reflection probe");
            probe.transform.SetParent(group.transform,false);
            probe.transform.localPosition=new Vector3(0,probeSize*.25f,0);
            var component=Undo.AddComponent<ReflectionProbe>(probe);
            component.mode=UnityEngine.Rendering.ReflectionProbeMode.Baked;
            component.size=Vector3.one*probeSize;
            component.intensity=1f;
        }
        if(addFillLights)
        {
            for(int i=0;i<2;i++)
            {
                var obj=new GameObject(i==0?"Cyan Fill":"Warm Fill");
                Undo.RegisterCreatedObjectUndo(obj,"Create sci-fi fill light");
                obj.transform.SetParent(group.transform,false);
                obj.transform.localPosition=new Vector3(i==0?-4f:4f,3f,0);
                var light=Undo.AddComponent<Light>(obj);
                light.type=LightType.Point;
                light.range=9f;
                light.intensity=lightIntensity;
                light.color=i==0?new Color(.2f,.7f,1f):new Color(1f,.4f,.2f);
                light.shadows=LightShadows.None;
            }
        }
        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        Selection.activeGameObject=group;
        Debug.Log("[FAH Graphics] Local lighting installed. Bake reflection probe via Unity lighting workflow. No scene save performed.",target);
    }
}
#endif
