using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public sealed partial class HyperRealisticMaterialManager
    {
        const string WorldVariants = CinematicSurfaceMaps.Root + "/Variants/World";

        static readonly Dictionary<string, SurfaceFinish> WorldFinishes = new()
        {
            ["Titanium Wall"] = SurfaceFinish.TitaniumArmor,
            ["Sliding Door Armor"] = SurfaceFinish.BrushedDoor,
            ["FAH_V2_SilverTitanium"] = SurfaceFinish.BrushedDoor,
            ["FAH_V2_BlueSteel"] = SurfaceFinish.BrushedDoor,
            ["V3_BlueSteelTrim"] = SurfaceFinish.BrushedDoor,
            ["Graphite Floor"] = SurfaceFinish.AntiSlipFloor,
            ["Furniture Upholstery"] = SurfaceFinish.WovenTextile,
            ["Habitat_Walls"] = SurfaceFinish.TitaniumArmor,
            ["Habitat_Armor"] = SurfaceFinish.BrushedDoor,
            ["Habitat_Floor"] = SurfaceFinish.AntiSlipFloor,
            ["DarkWall"] = SurfaceFinish.ClubGraphite,
            ["DarkFloor"] = SurfaceFinish.AntiSlipFloor,
            ["Door_Titanium"] = SurfaceFinish.BrushedDoor,
            ["Vertical_Road_Asphalt"] = SurfaceFinish.CompositeRoad,
            ["Vertical_Bridge_Metal"] = SurfaceFinish.AntiSlipFloor,
            ["FAH_Engineered_Asphalt"] = SurfaceFinish.CompositeRoad,
            ["Settlement_Road"] = SurfaceFinish.CompositeRoad,
            ["Settlement_Plaza"] = SurfaceFinish.AntiSlipFloor,
            ["Settlement_Armor"] = SurfaceFinish.TitaniumArmor,
            ["Brushed_SciFi_Wall"] = SurfaceFinish.BrushedDoor,
            ["Cinematic Deck Tiles"] = SurfaceFinish.AntiSlipFloor,
            ["Cinematic Brushed Steel"] = SurfaceFinish.BrushedDoor,
            ["Spaceship Trim Steel"] = SurfaceFinish.BrushedDoor,
            ["FAH Sci-Fi Wall Panels"] = SurfaceFinish.AutomotiveFinish,
            ["FAH Station Hull"] = SurfaceFinish.TitaniumArmor,
            ["FAH Station Floor"] = SurfaceFinish.AntiSlipFloor,
            ["FarAwayHome_SciFi_Floor"] = SurfaceFinish.AutomotiveFinish,
            ["SCIFI_Texture"] = SurfaceFinish.AutomotiveFinish,
            ["Cosmic_Retro"] = SurfaceFinish.AutomotiveFinish,
            ["Titanium Silver"] = SurfaceFinish.AutomotiveFinish,
            ["Midnight Graphite"] = SurfaceFinish.AutomotiveFinish,
            ["Mars Copper"] = SurfaceFinish.AutomotiveFinish,
            ["FAH Rover - Interior"] = SurfaceFinish.AutomotiveFinish
        };

        static readonly HashSet<string> WorldRoots = new()
        {
            "FAH_ReadyMade_PlayerHome",
            "FAH PLAYABLE HABITAT - Prototype",
            "FAH_NeonDisco_Building",
            "FAH_VerticalCity_Infrastructure",
            "FAH_SciFi_VisualUpgrade",
            "FAH WORLD EXPANSION - Prototype Settlements",
            "FAH Giant Spaceship - Generated",
            "FAH Mission 01 - Research Station",
            "City_Awat_Main_Level",
            "FAH Mars Exploration Rover"
        };

        static readonly HashSet<string> ArcadeSurfaces = new()
        {
            "Floor_DarkGrey", "Floor_Grey", "Wall_DarkGrey", "Wall_Grey", "Ramp_Blue"
        };

        [MenuItem(MenuRoot + "Apply World Surface Materials")]
        public static void ApplyWorldSurfaces() => RunWorldSurfaces(false);

        [MenuItem(MenuRoot + "Capture and Apply World Surface Materials")]
        public static void CaptureWorldSurfaces() => RunWorldSurfaces(true);

        static void RunWorldSurfaces(bool capture)
        {
            var scene = SceneManager.GetActiveScene();
            bool arcade = scene.path == "Assets/Arcade_Level.unity";
            if (EditorApplication.isPlayingOrWillChangePlaymode || (!arcade && scene.path != "Assets/Main_Scene.unity"))
                throw new InvalidOperationException("Open Main_Scene or Arcade_Level in Edit Mode.");
            var assignments = new List<(Renderer renderer, int slot, Material original, Material variant)>();
            var materials = new Dictionary<(Material source, SurfaceFinish finish, Vector2 tiling), Material>();
            var groupCounts = new Dictionary<string, int>();
            var uvSkipped = new HashSet<string>();
            var comparison = FindRenderer("FAH_ReadyMade_PlayerHome/Level 1/Front Wall With Entrance/Left Solid Wall");
            var comparisonTargets = comparison ? new[]
            {
                (new Target("08 Home wall", "", "", SurfaceFinish.TitaniumArmor,
                    new Vector3(.85f, .14f, -3.45f), Vector3.zero), comparison)
            } : Array.Empty<(Target, Renderer)>();

            foreach (var root in scene.GetRootGameObjects().Where(obj =>
                arcade || WorldRoots.Contains(obj.name) || obj.name.StartsWith("CRR_ArcadeMachine_", StringComparison.Ordinal)))
            {
                int start = assignments.Count;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int slot = 0; slot < slots.Length; slot++)
                    {
                        var source = slots[slot];
                        if (!source ||
                            !source.shader || source.shader.name != Lit || source.GetFloat("_Surface") > .5f ||
                            source.IsKeywordEnabled("_ALPHATEST_ON") ||
                            source.GetTexture("_DetailNormalMap")) continue;
                        SurfaceFinish finish = SurfaceFinish.AutomotiveFinish;
                        if (arcade ? !ArcadeSurfaces.Contains(source.name) : !WorldFinishes.TryGetValue(source.name, out finish)) continue;
                        bool detail = CinematicSurfaceMaps.UsesSourceMaps(finish);
                        if (!detail && (source.GetTexture("_BaseMap") || source.GetTexture("_BumpMap") ||
                            source.IsKeywordEnabled("_EMISSION"))) continue;

                        Vector2 tiling = Vector2.one;
                        if (!detail)
                        {
                            try
                            {
                                var metric = MeshTiling(renderer, DominantFace(renderer), CinematicSurfaceMaps.RepeatMetres(finish));
                                tiling = new Vector2(QuantizeTiling(metric.x), QuantizeTiling(metric.y));
                            }
                            catch (InvalidOperationException)
                            {
                                uvSkipped.Add(renderer.name);
                                continue;
                            }
                        }
                        var key = (source, finish, tiling);
                        if (!materials.TryGetValue(key, out var variant))
                        {
                            variant = CreateWorldVariant(source, finish, tiling);
                            materials.Add(key, variant);
                        }
                        assignments.Add((renderer, slot, source, variant));
                    }
                }

                if (assignments.Count > start) groupCounts[root.name] = assignments.Count - start;
            }

            if (assignments.Count == 0)
            {
                Debug.Log("World surface materials are already applied.");
                return;
            }
            if (capture) CaptureStage(comparisonTargets, "World-Before");
            RegisterAssignments(assignments);
            if (capture) CaptureStage(comparisonTargets, "World-After");
            AssetDatabase.SaveAssets();
            Debug.Log("World surface pass: " + assignments.Count + " updated slots using " + materials.Count +
                " shared variants. " + string.Join(" | ", groupCounts.OrderByDescending(g => g.Value).Take(16).Select(g => g.Key + "=" + g.Value)) +
                ". UVs skipped: " + uvSkipped.Count + ".");
        }

        static float QuantizeTiling(float value) => Mathf.Max(.25f, Mathf.Round(value * 4f) * .25f);

        static Material CreateWorldVariant(Material source, SurfaceFinish finish, Vector2 tiling)
        {
            if (!AssetDatabase.IsValidFolder(WorldVariants))
                AssetDatabase.CreateFolder(CinematicSurfaceMaps.Root + "/Variants", "World");
            var variant = CinematicSurfaceMaps.Make(finish, source, tiling);
            if (!CinematicSurfaceMaps.UsesSourceMaps(finish))
            {
                Color original = source.GetColor("_BaseColor");
                float tint = finish == SurfaceFinish.ClubGraphite ? .2f : .46f;
                variant.SetColor("_BaseColor", Color.Lerp(Color.white, original, tint));
            }
            else if (source.name == "Cosmic_Retro" || source.name == "FAH Sci-Fi Wall Panels" ||
                    source.name == "SCIFI_Texture" || source.name == "FarAwayHome_SciFi_Floor" || ArcadeSurfaces.Contains(source.name))
            {
                // These assets have authored artwork. Add fine relief without replacing their albedo.
                variant.SetFloat("_DetailNormalMapScale", .17f);
            }
            string stem = string.Concat(source.name.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
            string path = WorldVariants + "/" + stem + "_" + finish + "_" +
                Mathf.RoundToInt(tiling.x * 4f) + "x" + Mathf.RoundToInt(tiling.y * 4f) + ".mat";
            variant.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(variant, AssetDatabase.GenerateUniqueAssetPath(path));
            return variant;
        }
    }
}

