#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates a self-contained, removable two-story habitat prototype in Main_Scene.</summary>
public static class FAHPlayableHabitatInstaller
{
    const string RootName = "FAH PLAYABLE HABITAT - Prototype";
    const string Folder = "Assets/FPS/PlayableHabitat";
    static Material armor, wall, floor, trim, glow, glass, dark, skin, suit;

    [MenuItem("Tools/Far Away Home/World/Create Playable Habitat With NPCs")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Stop Play Mode","Stop Play Mode before generating the habitat.","OK"); return; }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Main_Scene")
        { EditorUtility.DisplayDialog("Main_Scene only","Open Main_Scene first.","OK"); return; }
        foreach (var existing in scene.GetRootGameObjects())
        {
            if (existing.name != RootName) continue;
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Habitat already exists",
                "Select the existing habitat to move or edit it. No duplicate was created.","OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Create playable habitat?",
            "Adds one removable two-story prototype with automatic entrance, interior partitions, stairs, lights and three decorative NPCs. " +
            "Place it on clear ground before testing. No FPS player objects will be changed.","Create","Cancel")) return;

        Materials();
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Create playable habitat");
        var view = SceneView.lastActiveSceneView;
        root.transform.position = view ? view.pivot : Vector3.zero;
        root.transform.rotation = Quaternion.identity;

        // 18 x 20m exterior, front entrance faces local -Z.
        Part(root.transform,"Ground floor",new Vector3(0,-.22f,0),new Vector3(18,.44f,20),floor,true);
        // Second floor is split around an open stairwell on the right side.
        Part(root.transform,"Upper floor left",new Vector3(-2.5f,3.55f,0),new Vector3(13,.3f,20),floor,true);
        Part(root.transform,"Upper floor right rear",new Vector3(7f,3.55f,8f),new Vector3(4,.3f,4),floor,true);
        Part(root.transform,"Upper floor right front",new Vector3(7f,3.55f,-8f),new Vector3(4,.3f,4),floor,true);
        Part(root.transform,"Roof",new Vector3(0,7.25f,0),new Vector3(18,.35f,20),armor,true);

        for (int level=0; level<2; level++)
        {
            float y=level*3.65f+1.75f;
            Part(root.transform,"West exterior "+level,new Vector3(-9,y,0),new Vector3(.3f,3.5f,20),wall,true);
            Part(root.transform,"East exterior "+level,new Vector3(9,y,0),new Vector3(.3f,3.5f,20),wall,true);
            Part(root.transform,"Rear exterior "+level,new Vector3(0,y,10),new Vector3(18,3.5f,.3f),wall,true);
            if (level==0)
            {
                Part(root.transform,"Front left wall",new Vector3(-5.3f,y,-10),new Vector3(7.4f,3.5f,.3f),wall,true);
                Part(root.transform,"Front right wall",new Vector3(5.3f,y,-10),new Vector3(7.4f,3.5f,.3f),wall,true);
                Part(root.transform,"Entrance header",new Vector3(0,3.05f,-10),new Vector3(3.2f,.9f,.35f),armor,true);
            }
            else Part(root.transform,"Upper front wall",new Vector3(0,y,-10),new Vector3(18,3.5f,.3f),wall,true);
            // Broad illuminated strips for readable interiors.
            Part(root.transform,"West window "+level,new Vector3(-8.82f,y+.6f,-4),new Vector3(.05f,.6f,4),glow,false);
            Part(root.transform,"East window "+level,new Vector3(8.82f,y+.6f,4),new Vector3(.05f,.6f,4),glow,false);
        }

        // Dividing walls with walk-through gaps; no invisible blocking colliders in openings.
        Part(root.transform,"Workshop partition A",new Vector3(-3.2f,1.7f,-6.7f),new Vector3(.25f,3.4f,6),wall,true);
        Part(root.transform,"Workshop partition B",new Vector3(-3.2f,1.7f,4.8f),new Vector3(.25f,3.4f,9),wall,true);
        Part(root.transform,"Living partition left",new Vector3(-6.1f,1.7f,1.8f),new Vector3(5.5f,3.4f,.25f),wall,true);
        Part(root.transform,"Living partition right",new Vector3(-.6f,1.7f,1.8f),new Vector3(2.1f,3.4f,.25f),wall,true);
        Part(root.transform,"Upper room partition A",new Vector3(-4.5f,5.3f,1f),new Vector3(.25f,3.2f,8),wall,true);
        Part(root.transform,"Upper room partition B",new Vector3(-4.5f,5.3f,8f),new Vector3(.25f,3.2f,3),wall,true);

        // Stair flight runs along +Z, 12 steps, each .30m high.
        // Continuous treads with colliders allow character controllers to ascend.
        for (int i=0; i<12; i++)
        {
            float h=(i+1)*.30f;
            float z=-7.2f+(i+.5f)*1.2f;
            Part(root.transform,"Stair step "+(i+1),new Vector3(6.7f,h*.5f,z),
                new Vector3(3.5f,h,1.22f),floor,true);
            Part(root.transform,"Stair edge "+(i+1),new Vector3(6.7f,h+.025f,z+.48f),
                new Vector3(3.5f,.05f,.12f),trim,false);
        }
        Part(root.transform,"Stair rail west",new Vector3(4.85f,2.2f,-.6f),new Vector3(.12f,.12f,13),trim,false);
        Part(root.transform,"Stair rail east",new Vector3(8.55f,2.2f,-.6f),new Vector3(.12f,.12f,13),trim,false);

        // Door root centered in entrance. Proximity uses Camera.main, no FPS script edits.
        var entrance = new GameObject("Automatic sliding entrance");
        entrance.transform.SetParent(root.transform,false);
        entrance.transform.localPosition=new Vector3(0,1.25f,-10f);
        var left=Part(entrance.transform,"Sliding left panel",new Vector3(-.78f,0,0),
            new Vector3(1.55f,2.5f,.18f),armor,true);
        var right=Part(entrance.transform,"Sliding right panel",new Vector3(.78f,0,0),
            new Vector3(1.55f,2.5f,.18f),armor,true);
        var door=entrance.AddComponent<FAHHabitatSlidingDoor>();
        door.LeftPanel=left.transform;
        door.RightPanel=right.transform;
        door.DetectionRange=4f;
        door.OpenDistance=3.2f;
        door.OpenSpeed=3.5f;
        Part(entrance.transform,"Door status strip",new Vector3(0,1.5f,-.2f),
            new Vector3(2.9f,.12f,.1f),glow,false);

        // Simple reusable props to make rooms readable.
        Part(root.transform,"Workshop bench",new Vector3(-6,1,-5),new Vector3(3,.8f,1.3f),dark,true);
        Part(root.transform,"Storage rack",new Vector3(-7.3f,1.4f,6),new Vector3(1.4f,2.8f,3),armor,true);
        Part(root.transform,"Living table",new Vector3(-5.7f,.65f,0),new Vector3(2,.2f,1.4f),armor,true);
        Part(root.transform,"Control console",new Vector3(0,1,6),new Vector3(2.4f,1.7f,1),dark,true);
        Part(root.transform,"Console screen",new Vector3(0,1.9f,5.48f),new Vector3(1.8f,.6f,.07f),glow,false);
        Part(root.transform,"Upper sleeping pod",new Vector3(-6,4.15f,-5),new Vector3(2.2f,.8f,3.5f),dark,true);

        for (int i=0;i<6;i++)
        {
            var lamp=new GameObject("Interior light "+(i+1));
            lamp.transform.SetParent(root.transform,false);
            lamp.transform.localPosition=new Vector3(i%2==0?-5f:2f,i<4?3.15f:6.8f,(i%3-1)*6f);
            var light=lamp.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=9f;
            light.intensity=2f;
            light.color=new Color(.75f,.86f,1f);
            light.shadows=LightShadows.None;
            Part(lamp.transform,"Fixture",Vector3.zero,new Vector3(.9f,.12f,.35f),glow,false);
            if (i==3) lamp.AddComponent<FAHHabitatFlicker>().TargetLight=light;
        }
        NPC(root.transform,"Technician - ambient NPC",new Vector3(-6,0,-4),new Color(.75f,.45f,.18f));
        NPC(root.transform,"Civilian - ambient NPC",new Vector3(-5.7f,0,0),new Color(.24f,.52f,.65f));
        NPC(root.transform,"Security - ambient NPC",new Vector3(1.5f,0,5),new Color(.18f,.28f,.4f));

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Habitat created",
            "The two-story habitat has been generated at the Scene view pivot. " +
            "Move the WHOLE habitat to a flat, clear site and align its ground floor to the terrain. " +
            "The three NPCs are decorative idle prototypes, not navigational AI. " +
            "Check FPS stair climbing and automatic door collision before reusing this building. Save Main_Scene.","OK");
    }

    static void NPC(Transform parent,string name,Vector3 pos,Color color)
    {
        var npc=new GameObject(name);
        npc.transform.SetParent(parent,false);
        npc.transform.localPosition=pos;
        npc.AddComponent<FAHHabitatAmbientNPC>();
        var clothes=Mat("NPC_"+name.Split(' ')[0],color,0);
        Part(npc.transform,"Body",new Vector3(0,1.05f,0),new Vector3(.5f,.9f,.32f),clothes,false);
        Part(npc.transform,"Head",new Vector3(0,1.72f,0),new Vector3(.34f,.34f,.34f),skin,false,PrimitiveType.Sphere);
        Part(npc.transform,"Left leg",new Vector3(-.16f,.38f,0),new Vector3(.18f,.75f,.2f),dark,false);
        Part(npc.transform,"Right leg",new Vector3(.16f,.38f,0),new Vector3(.18f,.75f,.2f),dark,false);
        Part(npc.transform,"Left arm",new Vector3(-.36f,1.08f,0),new Vector3(.18f,.75f,.22f),clothes,false);
        Part(npc.transform,"Right arm",new Vector3(.36f,1.08f,0),new Vector3(.18f,.75f,.22f),clothes,false);
    }

    static GameObject Part(Transform parent,string name,Vector3 pos,Vector3 scale,
        Material material,bool solid,PrimitiveType primitive=PrimitiveType.Cube)
    {
        var obj=GameObject.CreatePrimitive(primitive);
        obj.name=name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=pos;
        obj.transform.localScale=scale;
        obj.GetComponent<Renderer>().sharedMaterial=material;
        if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }
    static void Materials()
    {
        armor=Mat("Habitat_Armor",new Color(.22f,.28f,.34f),0);
        wall=Mat("Habitat_Walls",new Color(.36f,.42f,.47f),0);
        floor=Mat("Habitat_Floor",new Color(.16f,.2f,.23f),0);
        trim=Mat("Habitat_Trim",new Color(.07f,.12f,.15f),0);
        glow=Mat("Habitat_Light",new Color(.15f,.76f,1f),1.8f);
        glass=Mat("Habitat_Glass",new Color(.2f,.6f,.8f),0);
        dark=Mat("Habitat_Props",new Color(.1f,.13f,.17f),0);
        skin=Mat("Habitat_NPC_Head",new Color(.65f,.56f,.48f),0);
    }
    static Material Mat(string name,Color color,float emission)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/FPS","PlayableHabitat");
        string path=Folder+"/"+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader=Shader.Find("Standard");
        material=new Material(shader);
        material.color=color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
        if (emission>0)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor",color*emission);
        }
        AssetDatabase.CreateAsset(material,path);
        return material;
    }
}
#endif
