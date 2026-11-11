#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Repeat-safe visual redesign of the existing six-wheel Mars rover.
/// No changes to rover movement, colliders, cameras, seats or companion scripts.
/// </summary>
public static class FarAwayHomeCyberRoverStyler
{
    const string RootName = "FAH Mars Exploration Rover";
    const string DetailName = "FAH Cyber Rover Styling";
    const string Folder = "Assets/FarAwayHomeGenerated/CyberRover";

    [MenuItem("Tools/Far Away Home/World/Upgrade Rover - Cyber Explorer Styling")]
    static void Style()
    {
        GameObject rover = GameObject.Find(RootName);
        if (rover == null)
        {
            EditorUtility.DisplayDialog("Cyber Explorer Rover","Create the Mars rover first.","OK");
            return;
        }
        EnsureFolder();
        Material armor = MakeMaterial("Titanium Silver",new Color(.68f,.77f,.83f),.82f,.73f,false);
        Material graphite = MakeMaterial("Midnight Graphite",new Color(.065f,.085f,.11f),.6f,.56f,false);
        Material charcoal = MakeMaterial("Ceramic Black",new Color(.11f,.13f,.16f),.12f,.42f,false);
        Material accent = MakeMaterial("Electric Cyan",new Color(.015f,.73f,.94f),.12f,.65f,true);
        Material copper = MakeMaterial("Mars Copper",new Color(.83f,.32f,.14f),.72f,.6f,false);
        Material rubber = MakeMaterial("Tire Rubber",new Color(.075f,.078f,.086f),0f,.24f,false);

        // Reassign only the main structural meshes. Keep CGAxis textures on
        // the dedicated accent panels, and preserve glass / emissive displays.
        foreach (MeshRenderer renderer in rover.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.transform.parent != rover.transform) continue;
            string name = renderer.gameObject.name;
            Material target = null;
            if (name == "Armored chassis") target=graphite;
            else if (name == "Rear cargo module") target=armor;
            else if (name.StartsWith("Suspension arm")) target=graphite;
            else if (name.StartsWith("Wheel ")) target=rubber;
            if (target == null) continue;
            Undo.RecordObject(renderer,"Cyber Explorer materials");
            renderer.sharedMaterial=target;
            EditorUtility.SetDirty(renderer);
        }

        Transform previous = rover.transform.Find(DetailName);
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
        GameObject details = new GameObject(DetailName);
        Undo.RegisterCreatedObjectUndo(details,"Cyber Explorer details");
        details.transform.SetParent(rover.transform,false);
        Transform parent=details.transform;

        // Low-profile, angular body cladding with offset seams.
        Box(parent,"Front armored nose",new Vector3(0f,.71f,2.27f),
            new Vector3(3.35f,.28f,1.12f),armor,new Vector3(12f,0f,0f));
        Box(parent,"Hood graphite inset",new Vector3(0f,.872f,2.12f),
            new Vector3(2.86f,.035f,.88f),graphite,new Vector3(12f,0f,0f));
        for(int side=-1;side<=1;side+=2)
        {
            float x=side*1.75f;
            Box(parent,"Angular side armor "+side,new Vector3(x,.36f,-.05f),
                new Vector3(.14f,.48f,4.78f),armor,Vector3.zero);
            Box(parent,"Lower side skirt "+side,new Vector3(side*1.84f,-.02f,-.05f),
                new Vector3(.10f,.18f,4.8f),graphite,Vector3.zero);
            Box(parent,"Cyan side light bar "+side,new Vector3(side*1.837f,.53f,.25f),
                new Vector3(.035f,.045f,2.95f),accent,Vector3.zero);
            Box(parent,"Rear diagonal shoulder "+side,new Vector3(side*1.52f,1.13f,-1.8f),
                new Vector3(.23f,.42f,1.4f),armor,new Vector3(-18f,0f,0f));
            Box(parent,"Door lower titanium panel "+side,new Vector3(side*1.61f,.84f,.18f),
                new Vector3(.06f,.35f,2.8f),armor,Vector3.zero);
            Box(parent,"Door inset graphic "+side,new Vector3(side*1.656f,.81f,.12f),
                new Vector3(.018f,.10f,1.95f),graphite,Vector3.zero);
            Box(parent,"Orange access handle "+side,new Vector3(side*1.67f,.99f,-.78f),
                new Vector3(.04f,.075f,.28f),copper,Vector3.zero);
            for (int i=0;i<3;i++)
            {
                float z=-1.9f+i*1.9f;
                Box(parent,"Wheel arch brow "+side+" "+i,new Vector3(side*1.86f,.14f,z),
                    new Vector3(.18f,.11f,1.24f),graphite,Vector3.zero);
                Box(parent,"Suspension shock "+side+" "+i,new Vector3(side*1.69f,-.29f,z),
                    new Vector3(.12f,.34f,.12f),copper,new Vector3(0f,0f,side*18f));
            }
        }
        // Sloped windshield surround without covering the transparent glass.
        Box(parent,"Windshield top visor",new Vector3(0f,2.12f,1.81f),
            new Vector3(3.16f,.14f,.35f),graphite,new Vector3(8f,0f,0f));
        Box(parent,"Roof titanium spine",new Vector3(0f,2.18f,.08f),
            new Vector3(.34f,.10f,3.28f),armor,Vector3.zero);
        for(int side=-1;side<=1;side+=2)
        {
            Box(parent,"Roof side fin "+side,new Vector3(side*1.4f,2.16f,.05f),
                new Vector3(.13f,.13f,3.26f),armor,Vector3.zero);
            Box(parent,"Roof cyan trim "+side,new Vector3(side*1.48f,2.19f,.06f),
                new Vector3(.025f,.035f,2.7f),accent,Vector3.zero);
        }
        Box(parent,"Front full-width LED signature",new Vector3(0f,.72f,2.84f),
            new Vector3(2.92f,.065f,.075f),accent,Vector3.zero);
        Box(parent,"Front black fascia",new Vector3(0f,.34f,2.83f),
            new Vector3(2.9f,.23f,.085f),graphite,Vector3.zero);
        Box(parent,"Rear tail light bar",new Vector3(0f,.74f,-2.77f),
            new Vector3(3.05f,.07f,.085f),copper,Vector3.zero);
        Box(parent,"Rear cargo top plate",new Vector3(0f,1.31f,-2.01f),
            new Vector3(2.8f,.08f,1.44f),armor,Vector3.zero);
        for(int i=-2;i<=2;i++)
            Box(parent,"Rear cargo armor rib "+i,new Vector3(i*.49f,1.37f,-2.0f),
                new Vector3(.055f,.055f,1.23f),graphite,Vector3.zero);

        // Real geometric wheel details parented to wheel transforms so they
        // rotate with the tire instead of hovering in the scene.
        var roverController=rover.GetComponent<FarAwayHome.Gameplay.MarsTwoSeatRover>();
        if (roverController!=null && roverController.Wheels!=null)
        {
            int wheelIndex=0;
            foreach (Transform wheel in roverController.Wheels)
            {
                if (wheel==null) continue;
                wheelIndex++;
                GameObject wheelDetail=new GameObject("Cyber wheel details "+wheelIndex);
                Undo.RegisterCreatedObjectUndo(wheelDetail,"Cyber wheel detail");
                wheelDetail.transform.SetParent(wheel,false);
                // Wheel primitive is a cylinder whose axis is local Y.
                // Attach discs just outside its two end caps.
                for(int side=-1;side<=1;side+=2)
                {
                    float cap=side*.55f;
                    Cylinder(wheelDetail.transform,"Hub plate",new Vector3(0f,cap,0f),
                        new Vector3(.56f,.06f,.56f),graphite);
                    Cylinder(wheelDetail.transform,"Hub center",new Vector3(0f,cap+side*.07f,0f),
                        new Vector3(.24f,.055f,.24f),copper);
                    for(int spoke=0;spoke<6;spoke++)
                    {
                        float angle=spoke*Mathf.PI/3f;
                        Box(wheelDetail.transform,"Six spoke rim",new Vector3(Mathf.Cos(angle)*.34f,cap+side*.11f,Mathf.Sin(angle)*.34f),
                            new Vector3(.09f,.055f,.23f),armor,new Vector3(0f,-spoke*60f,0f));
                    }
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(rover.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject=rover;
        EditorUtility.DisplayDialog("Cyber Explorer Rover",
            "Cybertruck-inspired armor, silver/graphite/cyan palette, lighting accents, roof trim and wheel details added. Existing seats, windows, physics, cameras and companion remain unchanged. Save the scene.","OK");
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated","CyberRover");
    }

    static Material MakeMaterial(string name,Color color,float metallic,float smoothness,bool glow)
    {
        string path=Folder+"/"+name+".mat";
        Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null)
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null) shader=Shader.Find("Standard");
            mat=new Material(shader);
            mat.name=name;
            AssetDatabase.CreateAsset(mat,path);
        }
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
        else mat.color=color;
        if(mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",metallic);
        if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",smoothness);
        if(glow)
        {
            Color emission=color*3.0f;
            if(mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor",emission);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Box(Transform parent,string name,Vector3 position,Vector3 scale,
        Material material,Vector3 euler)
    {
        GameObject obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj,"Cyber Explorer part");
        obj.name=name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        obj.transform.localEulerAngles=euler;
        obj.transform.localScale=scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial=material;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }

    static GameObject Cylinder(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
    {
        GameObject obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(obj,"Cyber Explorer wheel hub");
        obj.name=name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        obj.transform.localScale=scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial=material;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }
}
#endif
