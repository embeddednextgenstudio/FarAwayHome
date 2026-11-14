#if UNITY_EDITOR
using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds a collectible unlimited-fuel flame weapon from the user's V2 Blender model.</summary>
public sealed class FAHFlamethrowerInstaller : EditorWindow
{
    const string Model = "Assets/Guns_Nova/own_scifi_flamethrower_v2.blend";
    const string BaseGun = "Assets/FPS/Prefabs/Weapons/Weapon_AK74.prefab";
    const string BasePickup = "Assets/FPS/Prefabs/Pickups/Pickup_AK74.prefab";
    const string Gun = "Assets/FPS/Prefabs/Weapons/Weapon_OwnSciFiFlamethrower.prefab";
    const string Pickup = "Assets/FPS/Prefabs/Pickups/Pickup_OwnSciFiFlamethrower.prefab";
    const string Pulse = "Assets/FPS/Prefabs/Weapons/Flamethrower_FlamePulse.prefab";

    Vector3 heldOffset = new Vector3(-.12f,.045f,.22f);
    Vector3 heldRotation = new Vector3(0,180,0);
    Vector3 muzzle = new Vector3(0,.124f,.456f);
    float heldLength=.85f;
    float pickupLength=.7f;
    float flameRange=6.5f;
    float damagePerSecond=18f;

    [MenuItem("Tools/Far Away Home/Weapons/Install Own Sci-Fi Flamethrower")]
    static void Open() => GetWindow<FAHFlamethrowerInstaller>("Sci-Fi Flamethrower");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Uses own_scifi_flamethrower_v2.blend. Unlimited fuel: " +
          "hold fire for continuous short-range flame damage. The FPS inventory and pickup " +
          "system remain unchanged. No scenes are edited unless you place the pickup.",
          MessageType.Info);
        heldOffset=EditorGUILayout.Vector3Field("Held Model Offset",heldOffset);
        heldRotation=EditorGUILayout.Vector3Field("Held Model Rotation",heldRotation);
        heldLength=EditorGUILayout.Slider("Held Model Length",heldLength,.2f,1.5f);
        pickupLength=EditorGUILayout.Slider("Pickup Model Length",pickupLength,.2f,1.5f);
        muzzle=EditorGUILayout.Vector3Field("Muzzle Position",muzzle);
        flameRange=EditorGUILayout.Slider("Flame Range",flameRange,2f,12f);
        damagePerSecond=EditorGUILayout.Slider("Damage Per Second",damagePerSecond,2f,80f);
        bool exists=AssetDatabase.LoadAssetAtPath<GameObject>(Gun)!=null;
        if (exists) EditorGUILayout.HelpBox("Rebuild replaces ONLY the generated flamethrower prefabs.",MessageType.Warning);
        if (GUILayout.Button(exists?"Rebuild Flamethrower + Pickup":"Build Flamethrower + Pickup",GUILayout.Height(35)))
        {
            if (!exists || EditorUtility.DisplayDialog("Rebuild?","Replace the generated flamethrower prefabs?",
                "Rebuild","Cancel")) Build();
        }
        if (GUILayout.Button("Place Flamethrower Pickup in Open Scene")) Place();
    }

    static void RemoveOldVisuals(Transform root)
    {
        // Keep the AK74 root hierarchy and required FPS components, but remove visible gun meshes.
        foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            r.enabled=false;
    }

    static Transform AttachModel(GameObject source,Transform parent,string name,
        Vector3 offset,Vector3 angles,float targetSize)
    {
        var holder=new GameObject(name).transform;
        holder.SetParent(parent,false);
        holder.localPosition=offset;
        var imported=(GameObject)PrefabUtility.InstantiatePrefab(source);
        imported.transform.SetParent(holder,false);
        imported.transform.localRotation=Quaternion.Euler(angles);
        imported.transform.localPosition=Vector3.zero;
        imported.transform.localScale=Vector3.one;
        foreach(var c in imported.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach(var rb in imported.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        var renderers=imported.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length==0) throw new Exception("Imported Blender model contains no renderers.");
        Bounds b=renderers[0].bounds;
        foreach(var r in renderers) b.Encapsulate(r.bounds);
        float dimension=Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
        if(dimension<.00001f) throw new Exception("Blender model has zero-sized bounds.");
        imported.transform.localScale=Vector3.one*Mathf.Clamp(targetSize/dimension,.00001f,10000f);
        b=renderers[0].bounds;
        foreach(var r in renderers) b.Encapsulate(r.bounds);
        imported.transform.localPosition-=holder.InverseTransformPoint(b.center);
        return holder;
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var baseGun=AssetDatabase.LoadAssetAtPath<GameObject>(BaseGun);
        var basePickup=AssetDatabase.LoadAssetAtPath<GameObject>(BasePickup);
        if(!source || !baseGun || !basePickup)
        {
            EditorUtility.DisplayDialog("Missing asset","Unity must import the V2 .blend as a model; " +
                "the AK74 weapon and pickup prefabs must also exist. Install Blender if model import fails.","OK");
            return;
        }
        try
        {
            // A tiny prefab that only applies flame damage and destroys itself immediately.
            var projectileObject=new GameObject("Flamethrower_FlamePulse");
            try
            {
                var pulse=projectileObject.AddComponent<FAHFlamethrowerProjectile>();
                pulse.Range=flameRange;
                pulse.DamagePerPulse=damagePerSecond*.08f;
                PrefabUtility.SaveAsPrefabAsset(projectileObject,Pulse);
            }
            finally {DestroyImmediate(projectileObject);}
            var pulsePrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Pulse);
            var pulseComponent=pulsePrefab.GetComponent<FAHFlamethrowerProjectile>();

            var root=PrefabUtility.LoadPrefabContents(BaseGun);
            try
            {
                root.name="Weapon_OwnSciFiFlamethrower";
                var gun=root.GetComponent<WeaponController>();
                if(!gun || !gun.WeaponRoot || !gun.WeaponMuzzle)
                    throw new Exception("Base weapon has missing FPS references.");
                gun.WeaponName="Sci-Fi Flamethrower";
                gun.ProjectilePrefab=pulseComponent;
                gun.ShootType=WeaponShootType.Automatic;
                gun.DelayBetweenShots=.08f;
                gun.BulletsPerShot=1;
                gun.BulletSpreadAngle=0f;
                gun.RecoilForce=.1f;
                gun.MaxAmmo=1000000;
                gun.ClipSize=1000000;
                gun.AutomaticReload=true;
                gun.AmmoReloadDelay=0f;
                gun.AmmoReloadRate=1000000f;
                gun.HasPhysicalBullets=false;
                gun.ShootSfx=null;
                gun.MuzzleFlashPrefab=null;
                gun.UseContinuousShootSound=false;
                gun.WeaponMuzzle.localPosition=muzzle;
                RemoveOldVisuals(gun.WeaponRoot.transform);
                var visual=AttachModel(source,gun.WeaponRoot.transform,
                    "Flamethrower V2 Visual",heldOffset,heldRotation,heldLength);
                var motion=visual.gameObject.AddComponent<FAHOwnSciFiGunAnimation>();
                motion.Weapon=gun;
                var fx=root.AddComponent<FAHFlamethrowerFX>();
                fx.Muzzle=gun.WeaponMuzzle;
                fx.FlameLength=flameRange;
                PrefabUtility.SaveAsPrefabAsset(root,Gun);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}

            var createdGun=AssetDatabase.LoadAssetAtPath<GameObject>(Gun);
            var pickupRoot=PrefabUtility.LoadPrefabContents(BasePickup);
            try
            {
                pickupRoot.name="Pickup_OwnSciFiFlamethrower";
                var pickup=pickupRoot.GetComponent<WeaponPickup>();
                if(!pickup) throw new Exception("Base pickup lacks WeaponPickup.");
                pickup.WeaponPrefab=createdGun.GetComponent<WeaponController>();
                pickup.BobbingAmount=.24f;
                pickup.VerticalBobFrequency=1.2f;
                pickup.RotatingSpeed=85f;
                RemoveOldVisuals(pickupRoot.transform);
                AttachModel(source,pickupRoot.transform,"Flamethrower Pickup Visual",
                    new Vector3(0,.45f,0),new Vector3(0,90,0),pickupLength);
                PrefabUtility.SaveAsPrefabAsset(pickupRoot,Pickup);
            }
            finally {PrefabUtility.UnloadPrefabContents(pickupRoot);}
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Flamethrower created",
                "Created the flamethrower, flame pulse and pickup prefabs. " +
                "Place the pickup in the open scene, check the barrel/muzzle alignment, then test Play Mode.","OK");
        }
        catch(Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Build failed",e.Message,"OK"); }
    }

    void Place()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Pickup);
        if(!prefab){EditorUtility.DisplayDialog("Not built","Build the flamethrower first.","OK");return;}
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(!scene.IsValid() || !scene.isLoaded)return;
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        Undo.RegisterCreatedObjectUndo(obj,"Place Flamethrower Pickup");
        obj.transform.position=(SceneView.lastActiveSceneView?
            SceneView.lastActiveSceneView.pivot:Vector3.zero)+Vector3.up*1.25f;
        Selection.activeGameObject=obj;
        EditorSceneManager.MarkSceneDirty(scene);
    }
}
#endif
