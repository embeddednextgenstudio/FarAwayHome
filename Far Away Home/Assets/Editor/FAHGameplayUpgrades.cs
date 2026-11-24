using FarAwayHome.Gameplay;
using FarAwayHome.SpaceTravel;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class FAHGameplayUpgrades
{
    const string ShipPath = "Assets/Own created 3D Objects/spaceship/Vesper9_Explorer.obj";

    [MenuItem("Tools/Far Away Home/Install All Gameplay Upgrades")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        FAHEnemyCombatInstaller.InstallPrefabs();
        var travel = Object.FindAnyObjectByType<FAHSpaceTravelManager>();
        if (!travel) { Debug.LogWarning("Open Main_Scene to repair its spaceports."); return; }
        var interior = GameObject.Find("FAH Giant Spaceship - Generated");
        if (interior && travel.InteriorRoot != interior.transform)
        {
            Undo.RecordObject(travel,"Connect walkable ship");
            travel.InteriorRoot = interior.transform;
        }
        if (travel.FirstSpaceport && travel.FirstSpaceport.LandingAnchor &&
            (!travel.ExteriorShip || EditorUtility.IsPersistent(travel.ExteriorShip)))
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPath);
            if (!model) { Debug.LogError("Vesper9 model missing at "+ShipPath); return; }
            var ship = (GameObject)PrefabUtility.InstantiatePrefab(model,travel.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(ship,"Install Vesper9 Explorer");
            ship.transform.SetPositionAndRotation(travel.FirstSpaceport.LandingAnchor.position,travel.FirstSpaceport.LandingAnchor.rotation);
            Undo.RecordObject(travel,"Connect docked Vesper");
            travel.ExteriorShip = ship.transform;
        }
        Validate();
    }

    [MenuItem("Tools/Far Away Home/Validate Gameplay Systems")]
    public static void Validate()
    {
        var m = Object.FindAnyObjectByType<FAHSpaceTravelManager>();
        if (!m) { Debug.LogError("Space travel manager missing in active scene."); return; }
        int issues = 0;
        void Check(bool ok,string message) { if (!ok) { ++issues; Debug.LogWarning(message,m); } }
        Check(m.Player && m.Companion,"Missing player or companion binding.");
        Check(m.FirstSpaceport != m.SecondSpaceport,"Both destinations use the same port.");
        foreach (var port in new[]{m.FirstSpaceport,m.SecondSpaceport})
        {
            Check(port && port.LandingAnchor && port.InteractionPoint && port.PlayerArrival,"Missing docking or boarding anchor.");
            if (!port || !port.PlayerArrival) continue;
            Check(Physics.Raycast(port.PlayerArrival.position + Vector3.up, Vector3.down, 5f),"No disembark floor at "+port.name);
            Check(NavMesh.SamplePosition(port.PlayerArrival.position,out _,3f,NavMesh.AllAreas),"No nearby navigation mesh at "+port.name);
        }
        Check(m.ExteriorShip && !EditorUtility.IsPersistent(m.ExteriorShip),"Exterior needs a scene instance. Runtime repair will instantiate a bound model.");
        Check(m.InteriorRoot && !EditorUtility.IsPersistent(m.InteriorRoot) && m.InteriorRoot.Find("Command Bridge"),"Check walkable interior and command bridge.");
        foreach (var enemy in new[]{"Enemy_HoverBot","Enemy_Turret"})
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Prefabs/Enemies/"+enemy+".prefab");
            Check(prefab && prefab.GetComponentInChildren<FAHEnemyCombatReactions>(true) &&
                prefab.GetComponentInChildren<FAHProceduralCombatFX>(true),"Missing combat reactions on "+enemy);
        }
        Debug.Log("Gameplay validation finished with "+issues+" issue(s).",m);
    }
}
