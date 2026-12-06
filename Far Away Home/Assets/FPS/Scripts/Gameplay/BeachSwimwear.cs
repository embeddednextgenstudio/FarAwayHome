using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class BeachSwimwear : ScriptableObject
    {
        public GameObject Visitor;
        public Texture2D Fabric;

        public bool Apply(GameObject visual)
        {
            if (!visual || !Fabric) return false;
            SkinnedMeshRenderer top = null, bottom = null, outerShorts = null;
            foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name == "sf-bikini-top") top = renderer;
                else if (renderer.name == "sf-bikini-bot") bottom = renderer;
                else if (renderer.name == "FlutterSleeveShortsButton.Shape") outerShorts = renderer;
            }
            if (!HasFittedGarment(top) || !HasFittedGarment(bottom)) return false;
            ApplyFabric(top);
            ApplyFabric(bottom);
            if (outerShorts) outerShorts.enabled = false;
            return true;
        }

        static bool HasFittedGarment(SkinnedMeshRenderer garment) =>
            garment && garment.enabled && garment.gameObject.activeInHierarchy && garment.sharedMesh && garment.bones.Length != 0;

        void ApplyFabric(Renderer garment)
        {
            var block = new MaterialPropertyBlock();
            var materials = garment.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (!material) continue;
                garment.GetPropertyBlock(block, i);
                if (material.HasProperty("_BaseMap")) block.SetTexture("_BaseMap", Fabric);
                else if (material.HasProperty("_MainTex")) block.SetTexture("_MainTex", Fabric);
                else continue;
                garment.SetPropertyBlock(block, i);
            }
        }
    }
}