#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;

public static class FarAwayHomeRealHandsInstaller
{
    const string WeaponPath = "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab";
    const string CharacterPath = "Assets/AlexMakes3D/Characters/Futuristic girl/Prefabs/Futuristic_Girl Blue.prefab";
    const string ModelPath = "Assets/AlexMakes3D/Characters/Futuristic girl/Mesh/Futuristic_Girl.fbx";

    [MenuItem("Tools/Far Away Home/Visuals/Install Real Rigged FPS Hands")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Real FPS Hands", "Exit Play Mode before installing.", "OK");
            return;
        }
        GameObject character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
        GameObject weapon = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
        if (character == null || weapon == null)
        {
            EditorUtility.DisplayDialog("Real FPS Hands",
                "Missing existing character prefab or Alien Blaster prefab. Check Assets/AlexMakes3D and Assets/FPS/Prefabs/Weapons.", "OK");
            return;
        }

        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            FarAwayHomeRealHands hands = root.GetComponent<FarAwayHomeRealHands>();
            if (hands == null) hands = root.AddComponent<FarAwayHomeRealHands>();
            hands.CharacterPrefab = character;
            Unity.FPS.Game.WeaponController controller = root.GetComponent<Unity.FPS.Game.WeaponController>();
            hands.WeaponVisual = controller != null && controller.WeaponRoot != null
                ? controller.WeaponRoot.transform : root.transform;
            hands.EnableRealHands = true;
            hands.CurlFingers = true;
            hands.FingerCurlDegrees = 58f;
            hands.ThumbCurlDegrees = 26f;
            hands.IndexFingerCurl = .80f;
            hands.MiddleFingerCurl = 1.1f;
            hands.RingFingerCurl = 1.2f;
            hands.LittleFingerCurl = 1.25f;
            hands.UseGripTargets = true;
            hands.RightHandGrip = new Vector3(.12f, -.08f, -.06f);
            hands.LeftHandGrip = new Vector3(-.17f, -.04f, .27f);

            FarAwayHomeWeaponVisor visor = root.GetComponent<FarAwayHomeWeaponVisor>();
            if (visor != null)
            {
                visor.UseProceduralHands = false;
                visor.ScreenTextRotation = Vector3.zero;
            }

            EditorUtility.SetDirty(hands);
            if (visor != null) EditorUtility.SetDirty(visor);
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Real FPS Hands",
            "Installed the existing Futuristic Girl skinned arms onto the Alien Blaster. " +
            "The runtime extracts arm/hand triangles and preserves the real finger bones and original materials. " +
            "Procedural glove shapes are disabled; neon scanner remains. " +
            "Adjust Rig Position, Rig Rotation, Rig Scale and arm pose angles on Far Away Home Real Hands " +
            "in the weapon prefab. Save your scene and test. The grip is a first-pass pose, not final hand IK.", "OK");
    }

    [MenuItem("Tools/Far Away Home/Visuals/Restore Procedural FPS Hands")]
    static void Restore()
    {
        GameObject weapon = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath);
        if (weapon == null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
        try
        {
            FarAwayHomeRealHands hands = root.GetComponent<FarAwayHomeRealHands>();
            if (hands != null) Object.DestroyImmediate(hands);
            FarAwayHomeWeaponVisor visor = root.GetComponent<FarAwayHomeWeaponVisor>();
            if (visor != null) { visor.UseProceduralHands = true; EditorUtility.SetDirty(visor); }
            PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Real FPS Hands", "Restored procedural hands; real-hands component removed.", "OK");
    }
}
#endif
