using FarAwayHome.Gameplay;
using Unity.FPS.AI;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public static class FarAwayHomeGunShopInstaller
    {
        const string ScenePath = "Assets/Main_Scene.unity";
        const string CharacterPath = "Assets/AlexMakes3D/Characters/Futuristic girl/Prefabs/Futuristic_Girl Green.prefab";

        [MenuItem("Tools/Far Away Home/Rebuild Physical Armory (Force)")]
        public static void ForceRebuild() { InstallInternal(true); }

        [MenuItem("Tools/Far Away Home/Install NPC Gun Shop + Credits")]
        public static void Install() { InstallInternal(false); }

        static void InstallInternal(bool force)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Gun Shop", "Open Assets/Main_Scene.unity and run this command again.", "OK");
                return;
            }

            PlayerWeaponsManager player = Object.FindAnyObjectByType<PlayerWeaponsManager>();
            if (!player) { Debug.LogError("Gun Shop: No FPS player found."); return; }
            if (!player.GetComponent<GunShopWallet>()) Undo.AddComponent<GunShopWallet>(player.gameObject);

            // Replace the previous civilian-girl shopkeeper without touching other companions.
            GameObject npc = GameObject.Find("MainHub_GunShop_Nova");
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath);
            if (!source) { Debug.LogError("Gun Shop: Missing " + CharacterPath); return; }
            if (npc && PrefabUtility.GetCorrespondingObjectFromSource(npc) != source)
            {
                Undo.DestroyObjectImmediate(npc);
                npc = null;
            }

            GameObject building = GameObject.Find("MainHub_Nova_Armory");
            if (building && force)
            {
                Undo.DestroyObjectImmediate(building);
                building = null;
            }
            if (!building)
            {
                building = new GameObject("MainHub_Nova_Armory");
                Undo.RegisterCreatedObjectUndo(building, "Build Nova's Armory");
                // Entrance faces the player. The building is offset from the spawn to
                // avoid placing solid walls directly around the player.
                Vector3 forward = player.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                forward.Normalize();
                building.transform.SetPositionAndRotation(
                    player.transform.position + forward * 11f + player.transform.right * 5f,
                    Quaternion.LookRotation(-forward, Vector3.up));
                BuildArmory(building.transform);
            }

            if (!npc)
            {
                npc = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                Undo.RegisterCreatedObjectUndo(npc, "Create futuristic shopkeeper");
                npc.name = "MainHub_GunShop_Nova";
            }
            // Nova stands behind the service counter, inside the actual shop.
            npc.transform.SetParent(building.transform, false);
            npc.transform.localPosition = new Vector3(0f, 0.15f, 1.4f);
            npc.transform.localRotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc.transform);

            GunShopNpc shop = npc.GetComponent<GunShopNpc>();
            if (!shop) shop = Undo.AddComponent<GunShopNpc>(npc);
            if (shop.Stock.Count == 0)
            {
                Add(shop, "Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_Blaster 1.prefab", 100);
                Add(shop, "Shotgun", "Assets/FPS/Prefabs/Weapons/Weapon_Shotgun.prefab", 200);
                Add(shop, "Launcher", "Assets/FPS/Prefabs/Weapons/Weapon_Launcher.prefab", 325);
                Add(shop, "Fireworks Rocket", "Assets/FPS/Prefabs/Weapons/Weapon_FireworksRocket.prefab", 450);
                Add(shop, "Overdrive Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_OverdriveBlaster.prefab", 600);
                Add(shop, "Alien Blaster", "Assets/FPS/Prefabs/Weapons/Weapon_AlienBlaster.prefab", 800);
            }
            shop.InteractionDistance = 4.5f;
            EditorUtility.SetDirty(shop);

            // Existing scene enemies receive a reward; the horde's runtime spawns
            // are handled by the shared MainHubEnemyVariant component.
            foreach (EnemyController enemy in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                if (enemy.gameObject.scene != scene) continue;
                if (!enemy.GetComponent<GunShopEnemyReward>())
                    Undo.AddComponent<GunShopEnemyReward>(enemy.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = building;
            EditorGUIUtility.PingObject(building);
            Debug.Log("[Gun Shop] Physical armory installed: " + building.name + " with " + building.transform.childCount + " children.", building);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Gun Shop Installed",
                "Built Nova\u0027s physical armory with a different futuristic character, counter, weapon displays, walls, roof and doorway. Walk into the shop and press E near Nova. You can move MainHub_Nova_Armory as a single object.", "OK");
        }

        static void BuildArmory(Transform root)
        {
            // Local -Z is the open front entrance; player approaches from that side.
            Material walls = MakeMaterial("Armory_Walls", new Color(.10f, .16f, .23f));
            Material metal = MakeMaterial("Armory_Metal", new Color(.22f, .29f, .36f));
            Material neon = MakeMaterial("Armory_Neon", new Color(.04f, .85f, .88f));
            Material glass = MakeMaterial("Armory_Display", new Color(.13f, .30f, .38f));

            Part(root, "Foundation", new Vector3(0, -.12f, 0), new Vector3(9, .24f, 8), metal);
            Part(root, "Floor", new Vector3(0, .04f, 0), new Vector3(8.7f, .08f, 7.7f), walls);
            Part(root, "Back wall", new Vector3(0, 2.1f, 4), new Vector3(9, 4.2f, .25f), walls);
            Part(root, "Left wall", new Vector3(-4.5f, 2.1f, 0), new Vector3(.25f, 4.2f, 8), walls);
            Part(root, "Right wall", new Vector3(4.5f, 2.1f, 0), new Vector3(.25f, 4.2f, 8), walls);
            // Front wall has a generous 3-meter doorway.
            Part(root, "Front left", new Vector3(-3.05f, 2.1f, -4), new Vector3(2.9f, 4.2f, .25f), walls);
            Part(root, "Front right", new Vector3(3.05f, 2.1f, -4), new Vector3(2.9f, 4.2f, .25f), walls);
            Part(root, "Door lintel", new Vector3(0, 3.65f, -4), new Vector3(3.2f, 1.1f, .25f), metal);
            Part(root, "Roof", new Vector3(0, 4.3f, 0), new Vector3(9.5f, .28f, 8.5f), metal);
            Part(root, "Door left glow", new Vector3(-1.6f, 1.5f, -4.17f), new Vector3(.12f, 3, .12f), neon, false);
            Part(root, "Door right glow", new Vector3(1.6f, 1.5f, -4.17f), new Vector3(.12f, 3, .12f), neon, false);
            Part(root, "ARMORY sign", new Vector3(0, 3.25f, -4.18f), new Vector3(2.8f, .12f, .12f), neon, false);
            Part(root, "Sales counter", new Vector3(0, .62f, -.2f), new Vector3(5.5f, 1.15f, .9f), metal);
            Part(root, "Counter light strip", new Vector3(0, 1.19f, -.69f), new Vector3(5.5f, .08f, .1f), neon, false);
            Part(root, "Left weapon display", new Vector3(-3.65f, 1.5f, 1.3f), new Vector3(.4f, 2.5f, 3.6f), glass);
            Part(root, "Right weapon display", new Vector3(3.65f, 1.5f, 1.3f), new Vector3(.4f, 2.5f, 3.6f), glass);
            for (int i = 0; i < 3; i++)
            {
                float z = .2f + i * 1.1f;
                Part(root, "Left display shelf " + i, new Vector3(-3.25f, .7f + i * .6f, z),
                    new Vector3(.9f, .1f, .65f), neon, false);
                Part(root, "Right display shelf " + i, new Vector3(3.25f, .7f + i * .6f, z),
                    new Vector3(.9f, .1f, .65f), neon, false);
            }

            GameObject label = new GameObject("ARMORY - WEAPONS & UPGRADES");
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(0, 3.45f, -4.26f);
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            TextMesh text = label.AddComponent<TextMesh>();
            text.text = "NOVA'S ARMORY";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = .23f;
            text.fontSize = 64;
            text.color = Color.cyan;
        }

        static Material MakeMaterial(string name, Color color)
        {
            // Editor-generated materials persist across scene reloads.
            const string folder = "Assets/FarAwayHomeGenerated";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
            string path = folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            material = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static GameObject Part(Transform parent, string name, Vector3 pos, Vector3 size,
            Material material, bool solid = true)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        static void Add(GunShopNpc shop, string name, string path, int price)
        {
            WeaponController weapon = AssetDatabase.LoadAssetAtPath<WeaponController>(path);
            if (!weapon) { Debug.LogWarning("Gun Shop skipped missing weapon: " + path); return; }
            shop.Stock.Add(new GunShopNpc.StockItem { DisplayName = name, WeaponPrefab = weapon, Price = price });
        }
    }
}
