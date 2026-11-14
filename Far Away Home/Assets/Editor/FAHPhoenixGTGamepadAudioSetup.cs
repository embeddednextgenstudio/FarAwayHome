#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Configures an already placed Phoenix GT without reinstalling or moving it.</summary>
public sealed class FAHPhoenixGTGamepadAudioSetup : EditorWindow
{
    AudioClip engineClip;
    [MenuItem("Tools/Far Away Home/Vehicles/Configure PHOENIX GT Gamepad and Engine")]
    static void Open() => GetWindow<FAHPhoenixGTGamepadAudioSetup>("Phoenix GT Audio");
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Xbox controller support is built into the updated car script. Assign a LOOPABLE engine recording here for sound. This updates the existing vehicle and leaves its placement and wheel physics untouched.",MessageType.Info);
        engineClip=(AudioClip)EditorGUILayout.ObjectField("Engine loop clip",engineClip,typeof(AudioClip),false);
        if(GUILayout.Button("Configure Existing PHOENIX GT")) Configure();
    }
    void Configure()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Stop Play Mode","Configure the car outside Play Mode.","OK"); return; }
        var car=Object.FindFirstObjectByType<FAHPhoenixGTController>();
        if(!car)
        { EditorUtility.DisplayDialog("Car not found","Install PHOENIX GT first, then run this tool.","OK"); return; }
        AudioSource source=car.EngineAudio;
        if(!source) source=car.GetComponent<AudioSource>();
        if(!source) source=Undo.AddComponent<AudioSource>(car.gameObject);
        Undo.RecordObject(source,"Configure Phoenix GT engine sound");
        source.playOnAwake=false;
        source.loop=true;
        source.spatialBlend=.65f;
        source.minDistance=3f;
        source.maxDistance=55f;
        source.volume=.35f;
        if(engineClip) source.clip=engineClip;
        Undo.RecordObject(car,"Connect Phoenix GT engine audio");
        car.EngineAudio=source;
        EditorUtility.SetDirty(car);
        EditorUtility.SetDirty(source);
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject=car.gameObject;
        EditorUtility.DisplayDialog("PHOENIX GT updated",
            source.clip ? "Engine clip assigned. Enter the car in Play Mode to hear pitch/volume respond to driving. Xbox: A enter/exit, left stick steer, RT accelerate, LT brake/reverse, B handbrake." :
            "AudioSource added, but no engine clip is assigned yet. Drag a looping engine recording into the Engine loop clip field and run Configure again. Xbox controls are already in the updated script.","OK");
    }
}
#endif
