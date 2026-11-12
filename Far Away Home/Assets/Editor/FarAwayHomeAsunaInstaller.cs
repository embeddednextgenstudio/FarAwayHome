#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Places the user's locally imported Asuna prefab in the ship Medical Bay.</summary>
public sealed class FarAwayHomeAsunaInstaller : EditorWindow
{
    const string ShipName = "FAH Giant Spaceship - Generated";
    const string RoomName = "Medical Bay";
    const string NpcName = "FAH Asuna - Special NPC";
    GameObject asunaPrefab;
    Vector3 roomOffset = new Vector3(4f, .05f, -3f);
    float facing = 180f;

    [MenuItem("Tools/Far Away Home/Characters/Place Asuna in Medical Bay")]
    static void Open()
    {
        GetWindow<FarAwayHomeAsunaInstaller>("Place Asuna NPC");
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Asuna — Future Companion", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Place the imported Free Test Character Asuna prefab in the generated spaceship's Medical Bay. " +
            "Asuna stays a special story NPC until a future mission recruits her.", MessageType.Info);
        asunaPrefab = (GameObject)EditorGUILayout.ObjectField(
            "Asuna Character Prefab", asunaPrefab, typeof(GameObject), false);
        roomOffset = EditorGUILayout.Vector3Field("Room Floor Offset", roomOffset);
        facing = EditorGUILayout.FloatField("Facing (Y Degrees)", facing);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(asunaPrefab == null))
        {
            if (GUILayout.Button("Place / Update Asuna", GUILayout.Height(34))) Install();
        }
        if (GUILayout.Button("Select Existing Asuna"))
        {
            GameObject existing = GameObject.Find(NpcName);
            if (existing != null) Selection.activeGameObject = existing;
            else EditorUtility.DisplayDialog("Asuna", "Asuna has not been placed in this scene.", "OK");
        }
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Asuna", "Exit Play Mode before placing Asuna.", "OK");
            return;
        }
        if (asunaPrefab == null || !PrefabUtility.IsPartOfPrefabAsset(asunaPrefab))
        {
            EditorUtility.DisplayDialog("Asuna", "Select the Asuna prefab asset from the Project window.", "OK");
            return;
        }
        GameObject ship = GameObject.Find(ShipName);
        Transform room = ship != null ? ship.transform.Find(RoomName) : null;
        if (room == null)
        {
            EditorUtility.DisplayDialog("Asuna",
                "Medical Bay not found under FAH Giant Spaceship - Generated. " +
                "Open the correct scene or build the spaceship first.", "OK");
            return;
        }
        Transform existing = room.Find(NpcName);
        GameObject npc;
        if (existing != null)
        {
            npc = existing.gameObject;
            // Preserve the existing instance; do not destroy any manually configured NPC.
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(npc);
            if (source != asunaPrefab)
            {
                EditorUtility.DisplayDialog("Asuna",
                    "An Asuna NPC already exists with a different prefab. " +
                    "Delete or rename it manually if you want to replace the character.", "OK");
                return;
            }
            Undo.RecordObject(npc.transform, "Update Asuna placement");
        }
        else
        {
            npc = (GameObject)PrefabUtility.InstantiatePrefab(asunaPrefab, room.gameObject.scene);
            if (npc == null)
            {
                EditorUtility.DisplayDialog("Asuna", "Unable to instantiate the selected prefab.", "OK");
                return;
            }
            Undo.RegisterCreatedObjectUndo(npc, "Place Asuna NPC");
            npc.name = NpcName;
            Undo.SetTransformParent(npc.transform, room, "Parent Asuna to Medical Bay");
        }
        npc.transform.localPosition = roomOffset;
        npc.transform.localRotation = Quaternion.Euler(0f, facing, 0f);
        // Do not modify the prefab's scale, animator, wardrobe, or materials.
        MarsAsunaSpecialNpc marker = npc.GetComponent<MarsAsunaSpecialNpc>();
        if (marker == null) marker = Undo.AddComponent<MarsAsunaSpecialNpc>(npc);
        EditorUtility.SetDirty(marker);
        EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        Selection.activeGameObject = npc;
        EditorUtility.DisplayDialog("Asuna placed",
            "Asuna is in the spaceship Medical Bay as a special story NPC. " +
            "Save the scene. Her companion state is locked until a future mission unlocks it. " +
            "Check her feet and facing in Scene view; adjust Room Floor Offset if necessary.", "OK");
    }
}
#endif
