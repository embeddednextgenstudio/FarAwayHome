
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // The architecture tool builds stationary, non-colliding facade detail from individual cubes.
    public sealed class CityFacadeBatches : MonoBehaviour
    {
        const float CellSize = 24f;
        public static event System.Action<MeshRenderer> BatchCreated;
        public static void NotifyStaticBatchCreated(MeshRenderer renderer)=>BatchCreated?.Invoke(renderer);
        const string FacadeRoot = "FAH_SciFi_ArchitectureV2";
        readonly List<Mesh> meshes = new();
#if UNITY_EDITOR
        readonly List<(MeshRenderer combined,MeshRenderer[] originals)> comparisonGroups=new();
        public void SetComparisonMode(bool combined)
        {
            foreach(var group in comparisonGroups)
            {
                if(!group.combined)continue;
                bool hidden=group.combined.forceRenderingOff;
                group.combined.enabled=combined;
                foreach(var original in group.originals)if(original){original.enabled=!combined;if(!combined)original.forceRenderingOff=hidden;}
            }
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode _)
        {
            if (scene.name != "Main_Scene") return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == FacadeRoot && root.activeInHierarchy)
                    root.AddComponent<CityFacadeBatches>();
        }

        IEnumerator Start()
        {
            foreach (Transform building in transform)
            {
                if (building.gameObject.activeInHierarchy)
                {
                    foreach (Transform side in building)
                    {
                        // Leave non-facade children, such as independently placed props, alone.
                        if (side.name != "North Facade" && side.name != "South Facade" &&
                            side.name != "East Facade" && side.name != "West Facade") continue;
                        BatchSide(side);
                        yield return null;
                    }
                }
            }
        }

        void BatchSide(Transform side)
        {
            var groups = new Dictionary<(Vector3Int cell, Material material, int layer, uint renderingLayers,
                ShadowCastingMode shadows, bool receiveShadows, LightProbeUsage lightProbes,
                ReflectionProbeUsage reflectionProbes), List<MeshRenderer>>();
            foreach (var renderer in side.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.HasPropertyBlock() ||
                    renderer.probeAnchor || (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534) ||
                    !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                    !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount != 1) continue;
                var materials = renderer.sharedMaterials;
                if (materials.Length != 1 || !materials[0] || materials[0].renderQueue > 2500) continue;

                var cell = Vector3Int.FloorToInt(renderer.bounds.center / CellSize);
                var key = (cell, materials[0], renderer.gameObject.layer, renderer.renderingLayerMask,
                    renderer.shadowCastingMode, renderer.receiveShadows,
                    renderer.lightProbeUsage, renderer.reflectionProbeUsage);
                if (!groups.TryGetValue(key, out var pieces))
                    groups.Add(key, pieces = new List<MeshRenderer>());
                pieces.Add(renderer);
            }

            foreach (var (key, pieces) in groups)
            {
                if (pieces.Count < 3) continue;
                var center = ((Vector3)key.cell + Vector3.one * .5f) * CellSize;
                var worldToCell = Matrix4x4.Translate(-center);
                var instances = new CombineInstance[pieces.Count];
                for (int i = 0; i < pieces.Count; i++)
                {
                    instances[i].mesh = pieces[i].GetComponent<MeshFilter>().sharedMesh;
                    instances[i].transform = worldToCell * pieces[i].localToWorldMatrix;
                }

                var mesh = new Mesh { name = "City facade batch", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(instances);
                mesh.UploadMeshData(true);
                meshes.Add(mesh);

                var chunk = new GameObject("Batched facade detail", typeof(MeshFilter), typeof(MeshRenderer));
                chunk.layer = key.layer;
                chunk.transform.position = center;
                chunk.transform.SetParent(side, true);
                chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = key.material;
                renderer.renderingLayerMask = key.renderingLayers;
                renderer.shadowCastingMode = key.shadows;
                renderer.receiveShadows = key.receiveShadows;
                renderer.lightProbeUsage = key.lightProbes;
                renderer.reflectionProbeUsage = key.reflectionProbes;
                bool allHidden=true;
                foreach (var original in pieces){allHidden &= original.forceRenderingOff;original.enabled=false;}
                renderer.forceRenderingOff=allHidden;
#if UNITY_EDITOR
                comparisonGroups.Add((renderer,pieces.ToArray()));
#endif
                BatchCreated?.Invoke(renderer);
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh) Destroy(mesh);
        }
    }
}
