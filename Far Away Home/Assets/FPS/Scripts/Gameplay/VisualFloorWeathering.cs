using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // Multiplicative, mesh-conforming grime decals keep the original floor lighting and UVs.
    public sealed class VisualFloorWeathering : MonoBehaviour
    {
        Material grime;
        Material haze;
        UniversalAdditionalCameraData hazeCamera;
        CameraOverrideOption previousDepth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            SceneLoaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }

        static void SceneLoaded(Scene scene,LoadSceneMode mode)
        {
            if (scene.name is not ("Main_Scene" or "OrbitalPrison")) return;
            foreach(var root in scene.GetRootGameObjects()) if(root.GetComponent<VisualFloorWeathering>()) return;
            var shader=Resources.Load<Shader>("FAHFloorGrime");
            if (!shader || !shader.isSupported) return;
            var host=new GameObject("FAH macro floor grime");
            SceneManager.MoveGameObjectToScene(host,scene);
            var effect=host.AddComponent<VisualFloorWeathering>();
            effect.grime=new Material(shader);
            effect.grime.SetFloat("_Amount",scene.name=="OrbitalPrison"?.56f:.27f);
            foreach(var root in scene.GetRootGameObjects())
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || renderer.sharedMaterials.Length!=1) continue;
                var material=renderer.sharedMaterial;
                if (!material || renderer.bounds.size.x<1.6f || renderer.bounds.size.z<1.6f) continue;
                bool prisonFloor=scene.name=="OrbitalPrison" && IsPrisonDeckRenderer(renderer);
                bool asphalt=scene.name=="Main_Scene" && material.name.Contains("Asphalt",StringComparison.OrdinalIgnoreCase) && renderer.bounds.size.y<2f;
                if (!prisonFloor && !asphalt) continue;
                var decal=new GameObject("Grime and macro variation");
                decal.transform.SetParent(renderer.transform,false);
                decal.layer=renderer.gameObject.layer;
                decal.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var overlay=decal.AddComponent<MeshRenderer>();
                overlay.sharedMaterial=effect.grime;
                overlay.shadowCastingMode=ShadowCastingMode.Off;
                overlay.receiveShadows=false;
                overlay.lightProbeUsage=LightProbeUsage.Off;
                overlay.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            if (scene.name=="OrbitalPrison") effect.AddPrisonHaze(scene);
        }

        public static bool IsPrisonDeckRenderer(MeshRenderer renderer)
        {
            if(!renderer || !renderer.sharedMaterial || renderer.sharedMaterials.Length!=1 ||
                renderer.bounds.size.x<1.6f || renderer.bounds.size.z<1.6f || renderer.bounds.size.y>4.5f)return false;
            return renderer.sharedMaterial.name.Contains("Deck plates",StringComparison.OrdinalIgnoreCase) ||
                renderer.name is "Floor" or "Main level gallery" or "Upper gallery" or "Lower detention deck" or "Ramp to observation gallery";
        }

        void AddPrisonHaze(Scene scene)
        {
            var shader=Shader.Find("Far Away Home/Local Atmosphere");
            if(!shader || !shader.isSupported)return;
            Transform prison=null;
            foreach(var root in scene.GetRootGameObjects())if(root.name.StartsWith("Orbital Prison",StringComparison.Ordinal)){prison=root.transform;break;}
            if(!prison)return;
            var volume=GameObject.CreatePrimitive(PrimitiveType.Cube);
            volume.name="Low prison deck haze";
            volume.transform.SetParent(prison,false);
            volume.transform.localPosition=new Vector3(0,-1.25f,21f);
            volume.transform.localScale=new Vector3(23f,6.2f,30f);
            var collider=volume.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            haze=new Material(shader);
            haze.SetColor("_Tint",new Color(.39f,.48f,.57f));
            haze.SetFloat("_Density",.009f);haze.SetFloat("_Opacity",.08f);haze.SetFloat("_ClearRadius",5f);
            var renderer=volume.GetComponent<Renderer>();renderer.sharedMaterial=haze;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        void LateUpdate()
        {
            if(!haze)return;
            var camera=SceneManager.GetActiveScene().name=="OrbitalPrison"?Camera.main:null;
            var data=camera?camera.GetUniversalAdditionalCameraData():null;
            if(data==hazeCamera)return;
            RestoreDepth();
            if(!data)return;
            hazeCamera=data;previousDepth=data.requiresDepthOption;data.requiresDepthTexture=true;
        }

        void RestoreDepth(){if(hazeCamera)hazeCamera.requiresDepthOption=previousDepth;hazeCamera=null;}
        void OnDestroy() { RestoreDepth(); if (grime) Destroy(grime); if(haze)Destroy(haze); }
    }
}
