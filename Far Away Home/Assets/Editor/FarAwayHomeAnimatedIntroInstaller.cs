#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Generates an editable Animation Clip and Animator Controller for a real spaceship camera.
/// No runtime waypoint script, Unity Recorder, or Timeline package required.
/// </summary>
public static class FarAwayHomeAnimatedIntroInstaller
{
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string ClipPath = Folder + "/SpaceshipIntroCamera.anim";
    const string ControllerPath = Folder + "/SpaceshipIntroCamera.controller";
    const string HostName = "FAH Animated Intro Camera";

    [MenuItem("Tools/Far Away Home/Create Animation-Based Spaceship Intro")]
    static void Install()
    {
        GameObject ship = GameObject.Find("FAH Giant Spaceship - Generated");
        if (ship == null)
        {
            EditorUtility.DisplayDialog("Animated intro", "Open the gameplay scene containing FAH Giant Spaceship - Generated first.", "OK");
            return;
        }

        // All positions are inside actual room/corridor centers. Route avoids
        // the diagonal shortcuts of the earlier waypoint implementation.
        string[] roomNames = { "Hangar", "Command Bridge", "Central Atrium", "Reactor Core" };
        Transform[] rooms = new Transform[roomNames.Length];
        for (int i = 0; i < rooms.Length; i++)
        {
            rooms[i] = ship.transform.Find(roomNames[i]);
            if (rooms[i] == null)
            {
                EditorUtility.DisplayDialog("Animated intro", "Missing room: " + roomNames[i], "OK");
                return;
            }
        }

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");

        // A fresh clip is generated only on first installation. Existing hand-edited
        // animation curves are preserved on subsequent runs.
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip { name = "Spaceship Intro Camera", frameRate = 30f };
            const float eyeHeight = 2.7f;
            var positions = new List<Vector3>();
            // Extra intermediate keys keep the camera aligned with connected corridors.
            positions.Add(rooms[0].position + Vector3.up * eyeHeight);
            positions.Add(Vector3.Lerp(rooms[0].position, rooms[1].position, .5f) + Vector3.up * eyeHeight);
            positions.Add(rooms[1].position + Vector3.up * eyeHeight);
            positions.Add(Vector3.Lerp(rooms[1].position, rooms[2].position, .5f) + Vector3.up * eyeHeight);
            positions.Add(rooms[2].position + Vector3.up * eyeHeight);
            positions.Add(Vector3.Lerp(rooms[2].position, rooms[3].position, .5f) + Vector3.up * eyeHeight);
            positions.Add(rooms[3].position + Vector3.up * eyeHeight);

            float[] times = { 0f, 3.5f, 7f, 10.5f, 14f, 17.5f, 21f };
            var px = new Keyframe[times.Length];
            var py = new Keyframe[times.Length];
            var pz = new Keyframe[times.Length];
            var yaw = new Keyframe[times.Length];
            float previousYaw = 0f;
            for (int i = 0; i < times.Length; i++)
            {
                Vector3 p = positions[i];
                px[i] = new Keyframe(times[i], p.x);
                py[i] = new Keyframe(times[i], p.y);
                pz[i] = new Keyframe(times[i], p.z);

                // Fixed horizon and yaw-only turns: no rolling or tumbling.
                Vector3 direction = positions[Mathf.Min(i + 1, positions.Count - 1)] -
                                    positions[Mathf.Max(i - 1, 0)];
                direction.y = 0f;
                float targetYaw = direction.sqrMagnitude > .001f ?
                    Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg : previousYaw;
                if (i > 0) targetYaw = previousYaw + Mathf.DeltaAngle(previousYaw, targetYaw);
                previousYaw = targetYaw;
                yaw[i] = new Keyframe(times[i], targetYaw);
            }

            SetCurve(clip, "m_LocalPosition.x", px);
            SetCurve(clip, "m_LocalPosition.y", py);
            SetCurve(clip, "m_LocalPosition.z", pz);
            // Use a single continuous yaw curve and zero pitch/roll to avoid spins.
            SetCurve(clip, "localEulerAnglesRaw.x", new Keyframe(0f, 0f), new Keyframe(21f, 0f));
            SetCurve(clip, "localEulerAnglesRaw.y", yaw);
            SetCurve(clip, "localEulerAnglesRaw.z", new Keyframe(0f, 0f), new Keyframe(21f, 0f));
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, ClipPath);
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddMotion(clip);
        }

        GameObject host = GameObject.Find(HostName);
        if (host == null)
        {
            host = new GameObject(HostName);
            Undo.RegisterCreatedObjectUndo(host, "Create animated spaceship intro");
        }
        // Clip uses world-space positions as root localPosition values.
        host.transform.SetParent(null);
        host.transform.position = Vector3.zero;
        host.transform.rotation = Quaternion.identity;

        Camera camera = host.GetComponent<Camera>();
        if (camera == null) camera = Undo.AddComponent<Camera>(host);
        camera.fieldOfView = 68f;
        camera.depth = 100f;
        camera.enabled = true;
        AudioListener listener = host.GetComponent<AudioListener>();
        if (listener != null) Object.DestroyImmediate(listener);

        Animator animator = host.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(host);
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;

        GameObject previousFlythrough = GameObject.Find("FAH Cinematic Flythrough");
        if (previousFlythrough != null) previousFlythrough.SetActive(false);

        // Explicit opt-in: normal gameplay never starts with an unexpected camera.
        host.SetActive(false);
        EditorUtility.SetDirty(host);
        EditorSceneManager.MarkSceneDirty(host.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = host;
        EditorUtility.DisplayDialog("Animation-based intro ready",
            "Created an editable 21-second camera animation. In Play Mode, activate 'FAH Animated Intro Camera' to preview. Edit the clip using Window > Animation > Animation. The previous spinning flythrough is not used. This is a live scene preview, not an exported MP4.", "OK");
    }

    static void SetCurve(AnimationClip clip, string property, params Keyframe[] keys)
    {
        AnimationCurve curve = new AnimationCurve(keys);
        for (int i = 0; i < curve.length; i++)
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        for (int i = 0; i < curve.length; i++)
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(Transform), property), curve);
    }
}
#endif
