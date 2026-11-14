#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Optional original cinematic nightclub light show, safe to rebuild or remove.</summary>
public sealed class FAHClubCinematicLightsInstaller : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    const string ShowName = "FAH_Cinematic_Club_Lightshow";
    float brightness = 1.6f;
    float motionSpeed = .8f;
    bool enableStrobe = false;
    bool addFloorWash = true;

    [MenuItem("Tools/Far Away Home/Disco/Install Cinematic Club Lights")]
    static void Open() => GetWindow<FAHClubCinematicLightsInstaller>("Club Lightshow");

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Builds a removable nightclub lightshow inside the existing club. Sweeping beams, orbiting spots and floor washes. " +
            "Does not change dancers, geometry or existing neon lights. Effects animate in Play Mode. " +
            "Spotlight cones in mid-air require fog/volumetrics, not included here.",MessageType.Info);
        brightness = EditorGUILayout.Slider("Light brightness",brightness,.25f,3f);
        motionSpeed = EditorGUILayout.Slider("Movement speed",motionSpeed,.2f,2.5f);
        addFloorWash = EditorGUILayout.Toggle("Colored floor wash",addFloorWash);
        enableStrobe = EditorGUILayout.Toggle("Enable optional strobe",enableStrobe);
        if (GUILayout.Button("Build / Replace Lightshow")) Build();
        if (GUILayout.Button("Remove Lightshow")) Remove();
    }

    static Transform Club()
    {
        foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if(go.name==ClubName) return go.transform;
        return null;
    }

    static void Clear(Transform club)
    {
        if (!club) return;
        var existing = club.Find(ShowName);
        if (existing) Undo.DestroyObjectImmediate(existing.gameObject);
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var club=Club();
        if(!club) return;
        Clear(club);
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
    }

    static void Add(Transform root,Transform club,string name,Vector3 position,Color color,
        LightType type,float intensity,float range,float angle,FAHClubCinematicLight.Pattern pattern,
        float speed,float phase,float radius)
    {
        var go=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go,"Create cinematic club light");
        go.transform.SetParent(root,false);
        go.transform.localPosition=position;
        var lamp=Undo.AddComponent<Light>(go);
        lamp.type=type;
        lamp.color=color;
        lamp.intensity=intensity;
        lamp.range=range;
        lamp.shadows=LightShadows.None;
        if(type==LightType.Spot) lamp.spotAngle=angle;
        var motion=Undo.AddComponent<FAHClubCinematicLight>(go);
        motion.pattern=pattern;
        motion.clubRoot=club;
        motion.speed=speed;
        motion.phase=phase;
        motion.sweepRadius=radius;
        if(type==LightType.Spot)
        {
            var direction=club.TransformPoint(new Vector3(0,.2f,0))-go.transform.position;
            if(direction.sqrMagnitude>.001f) go.transform.rotation=Quaternion.LookRotation(direction);
        }
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode only","Stop Play Mode first.","OK"); return; }
        var club=Club();
        if(!club)
        { EditorUtility.DisplayDialog("Nightclub not found",
            "Open the scene containing FAH_NeonDisco_Building.","OK"); return; }
        var roof=club.Find("Roof");
        var floor=club.Find("Solid Walkable Floor");
        if(!roof || !floor)
        { EditorUtility.DisplayDialog("Club geometry missing",
            "Expected Roof and Solid Walkable Floor beneath the nightclub.","OK"); return; }
        if(!EditorUtility.DisplayDialog("Install cinematic club lights?",
            "Replaces only "+ShowName+". Dancers, existing lights and club building stay untouched.",
            "Install","Cancel")) return;
        Clear(club);
        var show=new GameObject(ShowName);
        Undo.RegisterCreatedObjectUndo(show,"Install club lightshow");
        show.transform.SetParent(club,false);
        float h=Mathf.Max(3f,roof.localPosition.y-.65f);
        float x=Mathf.Min(6.5f,floor.localScale.x*.31f);
        float z=Mathf.Min(5.5f,floor.localScale.z*.29f);
        Color[] colors={
            new Color(.05f,.65f,1f),new Color(1f,.08f,.55f),
            new Color(.48f,.15f,1f),new Color(.05f,1f,.7f),
            new Color(1f,.55f,.12f),new Color(.3f,.3f,1f)
        };
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI*2f/8f;
            Vector3 pos=new Vector3(Mathf.Cos(angle)*x,h,Mathf.Sin(angle)*z);
            Add(show.transform,club,"Moving Head "+(i+1),pos,colors[i%colors.Length],
                LightType.Spot,brightness*3.3f,18f,24f,
                i%2==0 ? FAHClubCinematicLight.Pattern.Sweep : FAHClubCinematicLight.Pattern.Orbit,
                motionSpeed*(.65f+i*.085f),i*.83f,3.5f+i*.22f);
        }
        for(int i=0;i<4;i++)
        {
            Vector3 pos=new Vector3(i%2==0 ? -x : x,h*.72f,i<2 ? -z : z);
            Add(show.transform,club,"Wide Dance Wash "+(i+1),pos,colors[(i+1)%colors.Length],
                LightType.Spot,brightness*2.1f,15f,66f,
                FAHClubCinematicLight.Pattern.Sweep,motionSpeed*.45f,i*1.4f,2.2f);
        }
        if(addFloorWash)
            for(int i=0;i<4;i++)
            {
                Vector3 pos=new Vector3(i%2==0 ? -3f : 3f,.35f,i<2 ? -2.5f : 2.5f);
                Add(show.transform,club,"Floor Color Pulse "+(i+1),pos,colors[i],
                    LightType.Point,brightness*.6f,5.5f,0f,
                    FAHClubCinematicLight.Pattern.Pulse,motionSpeed,i*1.6f,0f);
            }
        if(enableStrobe)
            Add(show.transform,club,"Optional White Strobe",new Vector3(0,h,0),Color.white,
                LightType.Point,brightness*1.2f,11f,0f,
                FAHClubCinematicLight.Pattern.Strobe,motionSpeed,0f,0f);
        Selection.activeGameObject=show;
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
        Debug.Log("[FAH Club] Cinematic lightshow installed. Preview in Play Mode; save scene after reviewing. Strobe disabled by default.",show);
    }
}
#endif
