#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.FPS.Game;

public sealed class FAHPostApocalypseGunSounds : EditorWindow
{
    static readonly string[] Categories = { "Pistol", "Rifle", "SMG", "Shotgun", "Sniper", "Machine gun" };
    static readonly string[][] Hints = {
        new[]{"pistol","handgun","revolver","1911","glock"},
        new[]{"rifle","ak47","ak74","akm","m4","ar15","assault"},
        new[]{"smg","uzi","mp5","mp7","submachine"},
        new[]{"shotgun","pump","benelli","scatter"},
        new[]{"sniper","bolt","marksman","railstorm"},
        new[]{"machinegun","machine gun","lmg","minigun","m249"}
    };
    AudioClip[] clips = new AudioClip[6];
    DefaultAsset folder;
    string status = "Select the imported sound pack folder, then find and review clips.";
    [MenuItem("Tools/Far Away Home/Weapons/Assign Post Apocalypse Gun Sounds")]
    static void Open() => GetWindow<FAHPostApocalypseGunSounds>("Post Apocalypse Guns");
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Maps single-shot audio to FPS weapon controllers, including enemy prefabs and open scene instances. Special launchers, flamethrowers and continuous audio weapons are preserved.", MessageType.Info);
        folder = (DefaultAsset)EditorGUILayout.ObjectField("Sound pack folder", folder, typeof(DefaultAsset), false);
        if (GUILayout.Button("Find gunshot clips")) FindClips();
        for (int i=0;i<clips.Length;i++)
            clips[i]=(AudioClip)EditorGUILayout.ObjectField(Categories[i],clips[i],typeof(AudioClip),false);
        if (GUILayout.Button("Apply to FPS prefabs and open scenes")) Apply();
        EditorGUILayout.HelpBox(status, MessageType.None);
    }
    static string Normalize(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    void FindClips()
    {
        string root=folder?AssetDatabase.GetAssetPath(folder):null;
        if (folder && !AssetDatabase.IsValidFolder(root)) { status="Select a folder, not a file."; return; }
        var paths=(folder?AssetDatabase.FindAssets("t:AudioClip",new[]{root}):AssetDatabase.FindAssets("t:AudioClip"))
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p=>folder || Normalize(p).Contains("postapocalypse"))
            .Where(p=> {
                string n=Normalize(System.IO.Path.GetFileNameWithoutExtension(p));
                return !new[]{"reload","equip","empty","dryfire","click","shell","casing","impact","ricochet","foley","loop","burst","tail","cock","magazine"}.Any(n.Contains);
            }).OrderBy(p=>p).ToArray();
        for(int i=0;i<clips.Length;i++)
        {
            int category=i;
            string match=paths.Where(p=>Hints[category].Any(h=>Normalize(p).Contains(Normalize(h))))
                .OrderByDescending(p=>new[]{"shot","fire","single"}.Any(Normalize(System.IO.Path.GetFileNameWithoutExtension(p)).Contains))
                .FirstOrDefault();
            if(match!=null) clips[i]=AssetDatabase.LoadAssetAtPath<AudioClip>(match);
        }
        status="Found "+paths.Length+" candidate clips. Review every slot; drag in a single-shot clip for any missing or incorrect match.";
    }
    AudioClip Match(WeaponController w)
    {
        if(w.UseContinuousShootSound) return null;
        string n=Normalize(w.WeaponName+" "+w.name);
        if(new[]{"launcher","rocket","flame","grenade","firework","laser","plasma","beam"}.Any(n.Contains)) return null;
        if(new[]{"shotgun","thunderforge","scatter"}.Any(n.Contains)) return clips[3];
        if(new[]{"sniper","railstorm","marksman"}.Any(n.Contains)) return clips[4];
        if(new[]{"lmg","minigun","machinegun","neonhexa","overdrive"}.Any(n.Contains)) return clips[5];
        if(new[]{"smg","viper","uzi"}.Any(n.Contains)) return clips[2];
        if(new[]{"pistol","sidearm","handgun","revolver"}.Any(n.Contains)) return clips[0];
        return clips[1];
    }
    void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) { status="Exit Play Mode first."; return; }
        if(!clips.Any(c=>c)) { status="Assign at least one clip first."; return; }
        if(!EditorUtility.DisplayDialog("Replace gunshot sounds","Update FPS weapon prefabs and weapon instances in open scenes? Review matches first. Other audio and weapon mechanics remain unchanged.","Apply","Cancel")) return;
        int count=0;
        foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/FPS"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset || !asset.GetComponentInChildren<WeaponController>(true)) continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            try {
                bool changed=false;
                foreach(var w in root.GetComponentsInChildren<WeaponController>(true))
                {
                    var clip=Match(w);
                    if(!clip || w.ShootSfx==clip) continue;
                    w.ShootSfx=clip; changed=true; count++;
                }
                if(changed) PrefabUtility.SaveAsPrefabAsset(root,path);
            } finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        foreach(var w in UnityEngine.Object.FindObjectsByType<WeaponController>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(!w.gameObject.scene.IsValid() || !w.gameObject.scene.isLoaded) continue;
            var clip=Match(w);
            if(!clip || w.ShootSfx==clip) continue;
            Undo.RecordObject(w,"Replace gunshot");
            w.ShootSfx=clip;
            PrefabUtility.RecordPrefabInstancePropertyModifications(w);
            EditorSceneManager.MarkSceneDirty(w.gameObject.scene);
            count++;
        }
        AssetDatabase.SaveAssets();
        status="Updated "+count+" weapon controllers. Save open scenes after review. Custom scripted gunfire outside WeaponController may need separate assignments.";
    }
}
#endif
