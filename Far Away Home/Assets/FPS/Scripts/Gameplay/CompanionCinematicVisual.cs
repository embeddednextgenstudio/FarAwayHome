using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    // Render-only copy: never duplicate a resident's AI, save identity or interaction scripts.
    public static class CompanionCinematicVisual
    {
        public static GameObject Create(GameObject source)
        {
            var original=source ? source.GetComponent<Animator>() : null;
            if(!original||!original.avatar||!original.avatar.isValid||!original.isHuman)
                throw new ArgumentException("A valid humanoid companion is required.");
            var root=new GameObject(source.name+" · cinematic visual");root.SetActive(false);
            try
            {
                root.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                root.transform.localScale=source.transform.lossyScale;
                root.layer=source.layer;
                var map=new Dictionary<Transform,Transform>{{source.transform,root.transform}};
                var renderers=new Dictionary<Renderer,Renderer>();
                CopyChildren(source.transform,root.transform,map);
                foreach(var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(skin.GetComponentInParent<WeaponController>()||!skin.sharedMesh)continue;
                    var copy=map[skin.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh=skin.sharedMesh;copy.sharedMaterials=skin.sharedMaterials;
                    copy.rootBone=skin.rootBone&&map.TryGetValue(skin.rootBone,out var mappedRoot)?mappedRoot:null;
                    var bones=skin.bones;var mapped=new Transform[bones.Length];
                    for(int i=0;i<bones.Length;i++)
                    {
                        if(bones[i]&&!map.TryGetValue(bones[i],out mapped[i]))
                            throw new InvalidOperationException("Skin references a bone outside its companion.");
                    }
                    copy.bones=mapped;copy.localBounds=skin.localBounds;copy.quality=skin.quality;
                    copy.updateWhenOffscreen=true;CopyRenderer(skin,copy);
                    renderers.Add(skin,copy);
                    for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)copy.SetBlendShapeWeight(i,skin.GetBlendShapeWeight(i));
                }
                foreach(var mesh in source.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!mesh.sharedMesh||mesh.GetComponentInParent<WeaponController>())continue;
                    var renderer=mesh.GetComponent<MeshRenderer>();if(!renderer)continue;
                    var target=map[mesh.transform].gameObject;target.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                    var copy=target.AddComponent<MeshRenderer>();copy.sharedMaterials=renderer.sharedMaterials;CopyRenderer(renderer,copy);renderers.Add(renderer,copy);
                }
                foreach(var originalGroup in source.GetComponentsInChildren<LODGroup>(true))
                {
                    var copy=map[originalGroup.transform].gameObject.AddComponent<LODGroup>();
                    var levels=originalGroup.GetLODs();
                    for(int i=0;i<levels.Length;i++)
                    {
                        var visible=new List<Renderer>();
                        foreach(var renderer in levels[i].renderers)if(renderer&&renderers.TryGetValue(renderer,out var mapped))visible.Add(mapped);
                        levels[i].renderers=visible.ToArray();
                    }
                    copy.SetLODs(levels);copy.size=originalGroup.size;copy.localReferencePoint=originalGroup.localReferencePoint;
                    copy.fadeMode=originalGroup.fadeMode;copy.animateCrossFading=originalGroup.animateCrossFading;copy.enabled=originalGroup.enabled;
                }
                var animator=root.AddComponent<Animator>();animator.avatar=original.avatar;
                animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                root.SetActive(true);return root;
            }
            catch
            {
                if(Application.isPlaying)UnityEngine.Object.Destroy(root);else UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }
        static void CopyChildren(Transform source,Transform target,Dictionary<Transform,Transform> map)
        {
            foreach(Transform child in source)
            {
                var copy=new GameObject(child.name);copy.transform.SetParent(target,false);
                copy.transform.SetLocalPositionAndRotation(child.localPosition,child.localRotation);copy.transform.localScale=child.localScale;
                copy.layer=child.gameObject.layer;copy.SetActive(child.gameObject.activeSelf);map.Add(child,copy.transform);
                CopyChildren(child,copy.transform,map);
            }
        }
        static void CopyRenderer(Renderer source,Renderer target)
        {
            target.enabled=source.enabled;target.shadowCastingMode=source.shadowCastingMode;target.receiveShadows=source.receiveShadows;
            target.lightProbeUsage=source.lightProbeUsage;target.reflectionProbeUsage=source.reflectionProbeUsage;
            target.renderingLayerMask=source.renderingLayerMask;
            var properties=new MaterialPropertyBlock();source.GetPropertyBlock(properties);target.SetPropertyBlock(properties);
        }
    }
}
