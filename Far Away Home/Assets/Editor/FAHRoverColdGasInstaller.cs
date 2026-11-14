#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Repeat-safe, removable visual cold-gas upgrade for existing rover.</summary>
public static class FAHRoverColdGasInstaller
{
    const string RootName = "FAH Mars Exploration Rover";
    const string EffectsName = "FAH Cold Gas Nozzles";

    [MenuItem("Tools/Far Away Home/World/Install Rover Cold-Gas Thrusters")]
    static void Install()
    {
        var roverObject = GameObject.Find(RootName);
        if (!roverObject || !roverObject.GetComponent<MarsTwoSeatRover>())
        {
            EditorUtility.DisplayDialog("Cold Gas", "Open Main_Scene and create the existing Mars rover first.", "OK");
            return;
        }
        Undo.RecordObject(roverObject, "Install rover cold-gas thrusters");
        var thrusters = roverObject.GetComponent<MarsRoverColdGasThrusters>();
        if (!thrusters) thrusters = Undo.AddComponent<MarsRoverColdGasThrusters>(roverObject);
        var existing = roverObject.transform.Find(EffectsName);
        if (existing) Undo.DestroyObjectImmediate(existing.gameObject);
        var parent = new GameObject(EffectsName);
        Undo.RegisterCreatedObjectUndo(parent, "Cold-gas nozzle visuals");
        parent.transform.SetParent(roverObject.transform, false);
        var emitters = new ParticleSystem[6];
        var locations = new Vector3[]
        {
            new Vector3(-1.5f,.35f,-2.25f), new Vector3(1.5f,.35f,-2.25f),
            new Vector3(-1.5f,.35f,1.8f), new Vector3(1.5f,.35f,1.8f),
            new Vector3(-1.25f,-.1f,0f), new Vector3(1.25f,-.1f,0f)
        };
        for (int i = 0; i < emitters.Length; i++)
        {
            var nozzle = new GameObject("Cold Gas Jet " + (i + 1));
            nozzle.transform.SetParent(parent.transform, false);
            nozzle.transform.localPosition = locations[i];
            nozzle.transform.localRotation = Quaternion.Euler(i >= 4 ? 90f : 0f, 0f, 0f);
            var ps = nozzle.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = .24f;
            main.startSpeed = 5f;
            main.startSize = .19f;
            main.startColor = new Color(.5f,.94f,1f,.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var emission = ps.emission;
            emission.rateOverTime = 75f;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11f;
            shape.radius = .09f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            emitters[i] = ps;
        }
        thrusters.Nozzles = emitters;
        EditorUtility.SetDirty(thrusters);
        EditorSceneManager.MarkSceneDirty(roverObject.scene);
        Selection.activeGameObject = roverObject;
        EditorUtility.DisplayDialog("Cold Gas",
            "Cold-gas jets installed. Save the scene. While driving: Shift boosts, Space hops, Q dodges left. E still exits. Pressure recharges automatically. This rover is kinematic: hops are terrain-relative arcade motion, not realistic flight.", "OK");
    }
}
#endif
