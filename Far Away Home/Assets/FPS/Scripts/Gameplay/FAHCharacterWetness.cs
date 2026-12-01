using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Character-only wetness; never mutate shared UMA or wardrobe materials.
    internal sealed class FAHCharacterWetness
    {
        sealed class Slot
        {
            public Material material;
            public Color color;
            public float smoothness;
            public string colorProperty;
            public string glossProperty;
            public bool skin;
            public bool hadBlock;
            public MaterialPropertyBlock original;
        }
        sealed class Character
        {
            public SkinnedMeshRenderer renderer;
            public Slot[] slots;
            public float amount;
        }
        readonly Dictionary<SkinnedMeshRenderer,Character> characters=new();
        readonly List<SkinnedMeshRenderer> stale=new();
        readonly MaterialPropertyBlock block=new();
        float nextScan,nextTick;
        void Restore(Character c)
        {
            if(!c.renderer)return;
            var materials=c.renderer.sharedMaterials;
            for(int i=0;i<c.slots.Length && i<materials.Length;i++)
            {
                var s=c.slots[i];
                if(s==null || materials[i]!=s.material)continue;
                c.renderer.SetPropertyBlock(s.hadBlock?s.original:null,i);
            }
        }
        void Scan(Transform target,float radius)
        {
            stale.Clear();
            foreach(var pair in characters)
            {
                var renderer=pair.Key;
                if(!renderer){stale.Add(renderer);continue;}
                var materials=renderer.sharedMaterials;
                bool changed=materials.Length!=pair.Value.slots.Length;
                for(int i=0;!changed && i<materials.Length;i++)
                    if(pair.Value.slots[i]!=null && pair.Value.slots[i].material!=materials[i])changed=true;
                if(changed || !renderer.gameObject.activeInHierarchy ||
                    (renderer.bounds.center-target.position).sqrMagnitude>radius*radius)
                {Restore(pair.Value);stale.Add(renderer);}
            }
            foreach(var renderer in stale)characters.Remove(renderer);
            foreach(var renderer in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if(!renderer.enabled || characters.ContainsKey(renderer) ||
                    (renderer.bounds.center-target.position).sqrMagnitude>radius*radius)continue;
                var animator=renderer.GetComponentInParent<Animator>();
                if(!animator)animator=renderer.transform.root.GetComponentInChildren<Animator>(true);
                if(!animator || !animator.isHuman)continue;
                var materials=renderer.sharedMaterials;
                var c=new Character{renderer=renderer,slots=new Slot[materials.Length]};
                bool valid=false;
                for(int i=0;i<materials.Length;i++)
                {
                    var m=materials[i];
                    if(!m || m.renderQueue>=3000 || m.IsKeywordEnabled("_EMISSION"))continue;
                    string gloss=m.HasProperty("_Smoothness")?"_Smoothness":m.HasProperty("_Glossiness")?"_Glossiness":m.HasProperty("_Gloss")?"_Gloss":null;
                    string n=m.name.ToLowerInvariant();
                    if(n.Contains("eye")||n.Contains("teeth")||n.Contains("tongue")||n.Contains("lash"))continue;
                    string color=m.HasProperty("_BaseColor")?"_BaseColor":m.HasProperty("_Color")?"_Color":null;
                    if(color==null)continue;
                    var original=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original,i);
                    bool had=!original.isEmpty;
                    if(!had)renderer.GetPropertyBlock(original);
                    c.slots[i]=new Slot{material=m,colorProperty=color,glossProperty=gloss,skin=n.Contains("skin")||n.Contains("face")||n.Contains("body")||n.Contains("head"),hadBlock=had,original=original,
                        color=original.HasColor(color)?original.GetColor(color):m.GetColor(color),
                        smoothness=gloss==null?0:original.HasFloat(gloss)?original.GetFloat(gloss):m.GetFloat(gloss)};
                    valid=true;
                }
                if(valid)characters.Add(renderer,c);
            }
        }
        public void Tick(Transform target,float rain,float radius)
        {
            if(!target){Dispose();return;}
            if(rain<=.001f && characters.Count==0)return;
            if(Time.time>=nextScan){nextScan=Time.time+3f;Scan(target,radius);}
            if(Time.time<nextTick)return;
            nextTick=Time.time+.25f;
            bool any=false;
            foreach(var c in characters.Values)
            {
                if(!c.renderer)continue;
                var bounds=c.renderer.bounds;
                // Only nearby solid roofs count; city-scale dome and distant geometry must not block local rain.
                bool covered=false;
                foreach(var hit in Physics.RaycastAll(new Vector3(bounds.center.x,bounds.max.y+.15f,bounds.center.z),Vector3.up,5f,~0,QueryTriggerInteraction.Ignore))
                {
                    if(hit.collider.transform.IsChildOf(c.renderer.transform.root))continue;
                    string name=hit.collider.name.ToLowerInvariant();
                    if(name.Contains("dome")||name.Contains("shield")||name.Contains("boundary"))continue;
                    covered=true;break;
                }
                float desired=covered?0:Mathf.Clamp01(rain*1.5f);
                c.amount=Mathf.MoveTowards(c.amount,desired,.25f/(desired>c.amount?3f:50f));
                if(c.amount<=0){Restore(c);continue;}
                any=true;
                var materials=c.renderer.sharedMaterials;
                for(int i=0;i<c.slots.Length && i<materials.Length;i++)
                {
                    var s=c.slots[i];
                    if(s==null || materials[i]!=s.material)continue;
                    c.renderer.GetPropertyBlock(block,i);
                    if(block.isEmpty)c.renderer.GetPropertyBlock(block);
                    var color=Color.Lerp(s.color,s.color*(s.skin?.78f:.62f),c.amount);color.a=s.color.a;
                    block.SetColor(s.colorProperty,color);
                    if(s.glossProperty!=null)block.SetFloat(s.glossProperty,Mathf.Lerp(s.smoothness,Mathf.Max(s.smoothness,.97f),c.amount));
                    c.renderer.SetPropertyBlock(block,i);
                }
            }
            if(!any && rain<=.001f)Dispose();
        }
        public void Dispose()
        {
            foreach(var c in characters.Values)Restore(c);
            characters.Clear();stale.Clear();nextScan=nextTick=0;
        }
    }
}
