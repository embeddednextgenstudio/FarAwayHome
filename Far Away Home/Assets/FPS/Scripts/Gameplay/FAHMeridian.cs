using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    // District-local changes. No shared asset or collision mesh is modified.
    public sealed class FAHMeridian : MonoBehaviour
    {
        readonly List<Material> owned=new();
        Material Pbr(string title,Color color,Texture map,Texture normal,float repeat,float gloss)
        {
            var m=new Material(FAHQuality.Current.lit){ name=title, color=color,enableInstancing=true };
            m.SetTexture("_BaseMap",map);
            m.SetTextureScale("_BaseMap",Vector2.one*repeat);
            if(normal) {m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");}
            m.SetFloat("_Smoothness",gloss);
            owned.Add(m);
            return m;
        }
        void Start()
        {
            var kit=FAHQuality.Current;
            var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if(!kit.lit || !cast) return;
            var stone=Pbr("Meridian paving",new Color(.47f,.51f,.54f),cast.ConcreteAlbedo,cast.ConcreteNormal,12,.32f);
            var hull=Pbr("Meridian alloy",new Color(.44f,.56f,.6f),cast.SteelAlbedo,cast.SteelNormal,5,.55f);
            var ice=Pbr("Porcelain trim",new Color(.84f,.8f,.69f),cast.SteelAlbedo,cast.SteelNormal,4,.34f);
            var lamps=Pbr("Wayfinding",Color.white,null,null,1,.4f);
            lamps.EnableKeyword("_EMISSION");lamps.SetColor("_EmissionColor",new Color(.48f,1.56f,2.1f));
            var source=kit.tree?kit.tree.GetComponent<MeshFilter>():null;
            var treeRenderer=kit.tree?kit.tree.GetComponent<MeshRenderer>():null;
            bool trees=source && source.sharedMesh && treeRenderer && treeRenderer.sharedMaterials.Length>0;
            int tower=0;
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                string key=r.name=="Surface" && r.transform.parent ? r.transform.parent.name : r.name;
                if(trees && key=="Pine canopy") r.enabled=false;
                if(trees && key=="Pine trunk")
                {
                    var t=new GameObject("Meridian grove").transform;
                    t.SetParent(transform,false);
                    t.position=new Vector3(r.bounds.center.x,r.bounds.min.y,r.bounds.center.z);
                    float seed=Mathf.Abs(Mathf.Sin(r.transform.localPosition.x));
                    t.rotation=Quaternion.Euler(0,seed*310,0);
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                    var leaves=t.gameObject.AddComponent<MeshRenderer>();
                    leaves.sharedMaterials=treeRenderer.sharedMaterials;
                    t.localScale=Vector3.one*((6f+seed*3)/Mathf.Max(.1f,leaves.bounds.size.y));
                    t.position+=Vector3.up*(r.bounds.min.y-leaves.bounds.min.y-.12f);
                    var lod=t.gameObject.AddComponent<LODGroup>();
                    lod.SetLODs(new[]{new LOD(.017f,new Renderer[]{leaves})});lod.RecalculateBounds();
                    r.enabled=false;
                }
                else if(key is "Landing avenue" or "Lakeshore service road" or "Jet Landing Deck")
                    r.sharedMaterial=kit.asphalt?kit.asphalt:stone;
                else if(key=="Earth terrain") r.sharedMaterial=stone;
                else if(key.StartsWith("Low-poly Building") && r.sharedMaterials.Length==1 &&
                    (!r.sharedMaterial || !r.sharedMaterial.mainTexture))
                    r.sharedMaterial=(tower++%3)==0?ice:hull;
            }
            // Place paired lamps along the authored avenue, outside the lane markings.
            for(int i=0;i<8;i++)
            {
                int side=i%2==0?1:-1;
                Vector3 p=transform.TransformPoint(new Vector3(1100+side*11,0,-831+(i/2)*45));
                if(!Physics.Raycast(p+Vector3.up*6,Vector3.down,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var pole=Piece(transform,"Avenue mast",hit.point+Vector3.up*2.35f,new Vector3(.16f,4.7f,.16f),hull);
                Piece(transform,"Route light",hit.point+new Vector3(-side*.65f,4.7f,0),new Vector3(1.55f,.15f,.46f),lamps);
                if(i%3==0)
                {
                    var sign=new GameObject("Arrival direction").AddComponent<TextMesh>();
                    sign.transform.SetParent(transform,false);sign.transform.position=hit.point+Vector3.up*3+Vector3.back*.22f;
                    sign.anchor=TextAnchor.MiddleCenter;sign.fontSize=64;sign.characterSize=.052f;
                    sign.text=i==0?"MERIDIAN   /   01":"TRANSIT   ↑";
                    Piece(transform,"Direction fascia",sign.transform.position+Vector3.forward*.09f,new Vector3(3.2f,.67f,.1f),hull);
                }
                if(FAHQuality.Level>=FAHQuality.Tier.High)
                {
                    var light=new GameObject("Avenue pool").AddComponent<Light>();
                    light.transform.SetParent(pole.transform,false);light.transform.position=hit.point+Vector3.up*4.4f;
                    light.type=LightType.Spot;light.transform.rotation=Quaternion.Euler(90,0,0);
                    light.spotAngle=108;light.range=9;light.intensity=4;light.color=new Color(.65f,.85f,1f);
                }
            }
        }
        internal static GameObject Piece(Transform parent,string label,Vector3 position,Vector3 size,Material finish)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=label;go.transform.SetParent(parent,false);go.transform.position=position;go.transform.localScale=size;
            go.GetComponent<Collider>().enabled=false;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=finish;
            if(size.sqrMagnitude<3)r.shadowCastingMode=ShadowCastingMode.Off;
            return go;
        }
        void OnDestroy(){foreach(var m in owned) if(m) Destroy(m);}
    }
}
