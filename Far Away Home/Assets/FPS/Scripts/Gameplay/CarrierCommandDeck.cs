using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed class CarrierCommandDeck : MonoBehaviour
    {
        Material alloy, dark, deck, cyan, glass, screen;
        Transform geometry, exteriorHull;
        readonly System.Collections.Generic.List<Material> materials = new();
        readonly System.Collections.Generic.List<Mesh> meshes = new();
        readonly System.Collections.Generic.Dictionary<Texture,Material> signMaterials = new();
        float refreshSignsAt;
        internal Transform PilotSeat { get; private set; }
        internal Renderer FlightScreen { get; private set; }
        TextMesh telemetry;

        public static CarrierCommandDeck Install(Transform ship)
        {
            var existing = ship.GetComponent<CarrierCommandDeck>();
            if (existing) return existing;
            var command = ship.gameObject.AddComponent<CarrierCommandDeck>();
            command.Build();
            command.RefreshSigns();
            return command;
        }

        void Build()
        {
            geometry = new GameObject("Command deck and observation promenade").transform;
            geometry.SetParent(transform, false);
            var helm=transform.Find("Helm");if(helm)helm.localPosition=new Vector3(0,.12f,8.95f);
            alloy = Surface("Brushed gunmetal", new Color(.37f,.43f,.48f), .42f,.42f);
            dark = Surface("Graphite pressure framing", new Color(.11f,.15f,.19f), .26f,.28f);
            deck = Surface("Non-slip dark deck", new Color(.23f,.27f,.30f), .08f,.3f);
            cyan = Surface("Ice blue lighting", new Color(.12f,.55f,.7f), 0,.3f, true);
            screen = Surface("Helm flight display", new Color(.025f,.13f,.19f), 0,.35f, true);
            glass = new Material(Shader.Find("Universal Render Pipeline/Unlit")) {name="Pressure glazing", color=new Color(.13f,.42f,.55f,.10f)};
            glass.SetFloat("_Surface",1); glass.SetFloat("_Blend",0); glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha); glass.SetInt("_ZWrite",0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.renderQueue=(int)RenderQueue.Transparent; materials.Add(glass);

            foreach (Transform child in transform)
            {
                if (child.name is "Helm console" or "Forward viewport" or "Pressure glazing collision" or "Viewport brace" or "Viewport wing" or "Viewport sill" or "Viewport header" or "Bridge pressure wall" or "Pilot console" or "Co-pilot console" or "Bridge status display" or "Instrument display" || child.name == "Distant star")
                    child.gameObject.SetActive(false);
            }
            // Bridge floor overlay and low-profile angular instrument desk.
            CeilingLight(new Vector3(0,3.86f,10f),8f,9f);
            CeilingLight(new Vector3(0,3.86f,13.3f),7f,9f);
            foreach(int side in new[]{-1,1})
            {
                float x=side*1.86f;
                Box("Compact navigator pedestal",new Vector3(x,.58f,11.67f),new Vector3(.66f,1.16f,.66f),alloy,true);
                Box("Navigator instrument casing",new Vector3(x,1.20f,11.62f),new Vector3(.82f,.16f,.58f),dark,true,Quaternion.Euler(-22,0,0));
                Box("Navigator display",new Vector3(x,1.31f,11.58f),new Vector3(.70f,.035f,.46f),screen,false,Quaternion.Euler(-22,0,0));
                for(int button=0;button<4;button++)Box("Navigator key",new Vector3(x-.24f+button*.16f,1.31f,11.31f),new Vector3(.09f,.035f,.06f),cyan,false);
                foreach(Transform child in transform)
                    if(Mathf.Abs(child.localPosition.x-side*2.66f)<.5f&&Mathf.Abs(child.localPosition.z-10.43f)<.65f&&(child.name.ToLowerInvariant().Contains("chair")||child.name.ToLowerInvariant().Contains("seat")))child.gameObject.SetActive(false);
                BuildSeat(new Vector3(side*1.86f,0,10.05f));
            }
            Box("Bridge charcoal deck", new Vector3(0,.026f,10.6f),new Vector3(10.85f,.045f,8.35f),deck,false);
            for(int side=-1;side<=1;side+=2)
            {
                Box("Bridge floor inlay",new Vector3(side*1.35f,.057f,10.6f),new Vector3(.055f,.025f,8.2f),cyan,false);
                Box("Helm side console",new Vector3(side*.72f,.68f,11.38f),new Vector3(.48f,1.30f,.95f),alloy,true,Quaternion.Euler(0,side*18f,0));
                Box("Touch panel",new Vector3(side*.72f,1.36f,11.35f),new Vector3(.39f,.045f,.65f),screen,false,Quaternion.Euler(-14,side*18f,0));
                for(int button=0;button<5;button++) Box("Instrument key",new Vector3(side*.72f-.15f+button*.075f,1.405f,11.04f),new Vector3(.045f,.025f,.06f),cyan,false);
            }
            Box("Central navigation pedestal",new Vector3(0,.62f,11.86f),new Vector3(.76f,1.24f,.55f),dark,true);
            Box("Navigation glass",new Vector3(0,1.31f,11.78f),new Vector3(.69f,.06f,.55f),screen,false,Quaternion.Euler(-22,0,0));
            BuildSeat(new Vector3(0,0,10.05f));
            PilotSeat=new GameObject("Pilot seat anchor").transform; PilotSeat.SetParent(geometry,false); PilotSeat.localPosition=new Vector3(0,-.17f,10.05f);
            Box("Forward sensor frame",new Vector3(0,2.50f,14.67f),new Vector3(2.64f,1.82f,.15f),dark,true);
            FlightScreen=Box("Live forward sensor screen",new Vector3(0,2.5f,14.57f),new Vector3(2.48f,1.58f,.025f),screen,false).GetComponent<Renderer>();
            Label("FLIGHT CONTROL",new Vector3(0,3.54f,14.48f),.042f);
            telemetry=Label("CARRIER ONLINE  /  HELM STANDBY",new Vector3(0,1.66f,11.50f),.025f);
            var hull=transform.Find("Pressure hull");if(hull){var reference=hull.GetComponentInChildren<MeshRenderer>();if(reference&&reference.sharedMaterial){var source=reference.sharedMaterial;foreach(var mat in new[]{alloy,dark}){if(source.GetTexture("_BaseMap"))mat.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));if(source.GetTexture("_BumpMap")){mat.SetTexture("_BumpMap",source.GetTexture("_BumpMap"));mat.EnableKeyword("_NORMALMAP");}}}}
            // A chamfered ring with a sealed pressure core and outward-facing panoramic windows.
            Vector2[] outer={new(-6,14.8f),new(6,14.8f),new(12,14.8f),new(17,19.8f),new(17,38),new(12,43),new(-12,43),new(-17,38),new(-17,19.8f),new(-12,14.8f)};
            Vector2[] inner={new(-6,19),new(6,19),new(10.3f,19),new(12.8f,21.5f),new(12.8f,36.3f),new(10.3f,38.8f),new(-10.3f,38.8f),new(-12.8f,36.3f),new(-12.8f,21.5f),new(-10.3f,19)};
            for(int i=0;i<outer.Length;i++)
            {
                int next=(i+1)%outer.Length;
                FloorPanel(outer[i],outer[next],inner[next],inner[i],0,deck,"Promenade floor");
                FloorPanel(outer[i],outer[next],inner[next],inner[i],3.7f,dark,"Pressure ceiling");
                Wall(inner[i],inner[next],false);
                if(i!=0) Wall(outer[i],outer[next],i>=3 && i<=7);
                HullSkirt(outer[i],outer[next]);
                int lights=Mathf.Max(1,Mathf.CeilToInt((outer[next]-outer[i]).magnitude/4.5f));
                for(int l=0;l<lights;l++){float t=(l+.5f)/lights;var mid=(Vector2.Lerp(outer[i],outer[next],t)+Vector2.Lerp(inner[i],inner[next],t))*.5f;CeilingLight(At(mid,3.48f),6.5f,7f);
                    Box("Recessed overhead fixture",At(mid,3.61f),new Vector3(1.05f,.12f,.40f),alloy,false);Box("Overhead luminous lens",At(mid,3.53f),new Vector3(.84f,.035f,.25f),cyan,false); }
            }
            BuildExteriorHull();
            BuildPressureCasing();
            // Armored shoulders occlude aft-facing sightlines to the inhabited decks.
            foreach(int side in new[]{-1,1})
            {
                Box("Aft pressure shoulder",new Vector3(side*17.65f,2.1f,14.55f),new Vector3(23.3f,4.7f,.65f),alloy,true);
                Box("Shoulder-to-hull keel web",new Vector3(side*17.65f,-1.35f,14.55f),new Vector3(23.3f,2.35f,1.0f),dark,false);
                Box("Shoulder armored brow",new Vector3(side*17.65f,4.45f,14.4f),new Vector3(23.3f,.42f,1.05f),dark,false);
                for(int panel=0;panel<6;panel++)
                    Box("Shoulder hull plating",new Vector3(side*(7.95f+panel*3.9f),2.1f,14.93f),new Vector3(3.75f,3.8f,.14f),dark,false);
            }
            // The two portals share the bridge wall; the glass above and between them is sealed.
            Box("Bridge center mullion",new Vector3(0,1.1f,14.8f),new Vector3(3.45f,2.2f,.25f),alloy,true);
            Box("Central pressure glazing",new Vector3(0,2.86f,14.86f),new Vector3(3.45f,1.33f,.10f),glass,true);
            Box("Bridge central header",new Vector3(0,4.0f,14.8f),new Vector3(12,1f,.30f),dark,true);
            foreach(int side in new[]{-1,1})
            {
                Box("Bridge outer pressure post",new Vector3(side*5.45f,1.82f,14.8f),new Vector3(1.1f,3.65f,.3f),alloy,true);
                var hatch=new GameObject(side<0?"Port observation pressure hatch":"Starboard observation pressure hatch"); hatch.transform.SetParent(geometry,false); hatch.transform.localPosition=new Vector3(side*3.35f,1.65f,14.8f);
                var door=hatch.AddComponent<CarrierRadialHatch>(); door.Build(alloy,dark,cyan);
                Label(side<0?"PORT PROMENADE":"STARBOARD PROMENADE",new Vector3(side*3.35f,3.63f,14.58f),.029f);
            }
        }

        void BuildExteriorHull()
        {
            // The authored carrier hull is permanently beneath the pressure deck. Keeping it
            // below the walking surface prevents the exterior model clipping crew and rooms.
            exteriorHull = MarsInvasion.BuildCarrierHull(geometry, 155f, (shader, surface) =>
            {
                var material = MarsInvasion.CreateCarrierMetal(shader, surface);
                materials.Add(material);
                return material;
            });
            if (!exteriorHull) return;
            exteriorHull.name = "Cutscene carrier exterior";
            if (MarsInvasion.TryGetModelBounds(exteriorHull, out var bounds))
            {
                Vector3 scale = exteriorHull.localScale;
                scale.x = Mathf.Max(scale.x, 76f / Mathf.Max(.01f, bounds.size.x));
                exteriorHull.localScale = scale;
                exteriorHull.localPosition = new Vector3(0f, -.45f, 90f) -
                    Vector3.Scale(new Vector3(bounds.center.x, bounds.max.y, bounds.max.z), scale);
            }
            foreach (var collider in exteriorHull.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var part in exteriorHull.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 2;
            var light = new GameObject("Exterior navigation lighting").AddComponent<Light>();
            light.transform.SetParent(exteriorHull, false);
            light.transform.rotation = Quaternion.Euler(37f, -35f, 0f);
            light.type = LightType.Directional;
            light.color = new Color(.64f, .76f, .91f);
            light.intensity = .9f;
            light.cullingMask = 1 << 2;
        }

        void BuildPressureCasing()
        {
            // All existing crew modules, including runtime recreation and private rooms, remain
            // rendered within an opaque, chamfered exterior pressure casing.
            const float length = 80f, middle = -25f;
            Box("Observation platform hull foundation",new Vector3(0f,-.79f,28.8f),new Vector3(34.15f,.76f,28.1f),dark,false);
            Box("Upper pressure deck armor",new Vector3(0f,5.08f,middle),new Vector3(53.8f,.28f,length),dark,false);
            Box("Aft pressure armor",new Vector3(0f,2.1f,-64.7f),new Vector3(58.4f,4.7f,.55f),alloy,false);
            foreach(int side in new[]{-1,1})
            {
                Box("Outboard crew-module pressure armor",new Vector3(side*29.1f,2.1f,middle),new Vector3(.55f,4.7f,length),alloy,false);
                Box("Chamfered upper hull shoulder",new Vector3(side*28.0f,4.76f,middle),new Vector3(2.8f,.35f,length),dark,false,Quaternion.Euler(0,0,-side*24f));
                Box("Lower hull reinforcement",new Vector3(side*29.0f,-.2f,middle),new Vector3(.85f,.7f,length),dark,false);
                for(int i=0;i<13;i++)
                    Box("Segmented pressure armor panel",new Vector3(side*29.39f,2.1f,-61.5f+i*6f),new Vector3(.12f,3.8f,5.76f),dark,false);
            }
        }
        void HullSkirt(Vector2 from, Vector2 to)
        {
            Vector2 direction = to - from;
            Quaternion rotation = Quaternion.LookRotation(new Vector3(direction.y, 0f, -direction.x));
            Vector2 middle = (from + to) * .5f;
            Box("Armored observation deck skirt", At(middle, -.37f), new Vector3(direction.magnitude+.12f,.72f,.55f), alloy, false, rotation);
        }
        void CeilingLight(Vector3 point,float intensity,float range)
        {
            var lamp=new GameObject("White overhead lighting").AddComponent<Light>();lamp.transform.SetParent(geometry,false);lamp.transform.localPosition=point;lamp.type=LightType.Point;lamp.range=range;lamp.intensity=intensity;lamp.color=new Color(.72f,.86f,1f);
        }
        void BuildSeat(Vector3 pos)
        {
            Box("Pilot seat pedestal",pos+new Vector3(0,.24f,0),new Vector3(.62f,.48f,.58f),alloy,true);
            Box("Pilot seat cushion",pos+new Vector3(0,.52f,0),new Vector3(.72f,.16f,.66f),dark,true);
            Box("Reinforced seat back",pos+new Vector3(0,1.01f,-.30f),new Vector3(.78f,.95f,.19f),alloy,true,Quaternion.Euler(-9,0,0));
            Box("Padded back",pos+new Vector3(0,1.02f,-.20f),new Vector3(.62f,.79f,.12f),dark,false,Quaternion.Euler(-9,0,0));
            Box("Pilot headrest",pos+new Vector3(0,1.55f,-.35f),new Vector3(.48f,.25f,.19f),dark,false);
            foreach(int side in new[]{-1,1}){Box("Seat armrest",pos+new Vector3(side*.40f,.80f,.04f),new Vector3(.11f,.12f,.55f),alloy,false);Box("Armrest status light",pos+new Vector3(side*.40f,.87f,.17f),new Vector3(.07f,.025f,.14f),cyan,false);}
        }
        Material Surface(string name,Color color,float metal,float smooth,bool emission=false)
        {
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=color};
            mat.SetFloat("_Metallic",metal); mat.SetFloat("_Smoothness",smooth);
            if(emission){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*1.7f);}
            materials.Add(mat);return mat;
        }
        Transform Box(string name,Vector3 position,Vector3 size,Material material,bool collision,Quaternion rotation=default)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(geometry,false);
            obj.transform.localPosition=position;obj.transform.localScale=size;obj.transform.localRotation=rotation==default?Quaternion.identity:rotation;
            obj.GetComponent<Renderer>().sharedMaterial=material;obj.GetComponent<Collider>().enabled=collision;
            return obj.transform;
        }
        void FloorPanel(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float height,Material material,string name)
        {
            var obj=new GameObject(name);obj.transform.SetParent(geometry,false);
            var mesh=new Mesh{name=name};mesh.vertices=new[]{At(a,height),At(b,height),At(c,height),At(d,height)};
            mesh.triangles=height==0?new[]{0,2,1,0,3,2}:new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=material;obj.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        static Vector3 At(Vector2 v,float y)=>new(v.x,y,v.y);
        void Wall(Vector2 from,Vector2 to,bool window)
        {
            var direction=to-from;int bays=Mathf.Max(1,Mathf.CeilToInt(direction.magnitude/3.2f));float width=direction.magnitude/bays;
            var rotation=Quaternion.LookRotation(new Vector3(direction.y,0,-direction.x));
            for(int i=0;i<bays;i++)
            {
                Vector2 center=Vector2.Lerp(from,to,(i+.5f)/bays);
                float sillHeight = window ? .32f : .76f;
                Box("Pressure sill",At(center,sillHeight*.5f),new Vector3(width+.03f,sillHeight,.24f),alloy,true,rotation);
                Box("Pressure header",At(center,3.35f),new Vector3(width+.03f,.70f,.25f),dark,true,rotation);
                Box(window ? "Panoramic pressure glass" : "Sealed pressure bulkhead", At(center,(sillHeight+3.07f)*.5f), new Vector3(width+.02f,3.07f-sillHeight+.04f,.16f), window ? glass : alloy, true, rotation);
                if (!window) Box("Recessed bulkhead panel",At(center,1.89f),new Vector3(width-.26f,1.87f,.21f),dark,false,rotation);
                Box("Window structural rib",At(Vector2.Lerp(from,to,i/(float)bays),1.85f),new Vector3(.19f,3.7f,.37f),alloy,true,rotation);
                Box("Ceiling light strip",At(center,3.07f),new Vector3(width-.24f,.07f,.29f),cyan,false,rotation);
                Box("Deck guide strip",At(center,sillHeight+.04f),new Vector3(width-.24f,.055f,.28f),cyan,false,rotation);
                Box("Lower service panel",At(center,sillHeight*.5f),new Vector3(width-.27f,sillHeight*.68f,.28f),dark,false,rotation);
                Box("Window diagonal support",At(Vector2.Lerp(from,to,i/(float)bays),1.91f),new Vector3(.12f,2.4f,.42f),alloy,false,rotation*Quaternion.Euler(0,0,-12));
            }
        }
        TextMesh Label(string message,Vector3 at,float size)
        {
            var label=new GameObject(message);label.transform.SetParent(geometry,false);label.transform.localPosition=at;
            var text=label.AddComponent<TextMesh>();text.text=message;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.fontSize=64;text.characterSize=size;text.color=new Color(.55f,.92f,1);return text;
        }
        void LateUpdate()
        {
            if (Time.unscaledTime < refreshSignsAt) return;
            refreshSignsAt = Time.unscaledTime + .5f;
            RefreshSigns();
        }
        void RefreshSigns()
        {
            Shader shader = Shader.Find("FarAwayHome/Ship/Depth Tested Sign");
            if (!shader) return;
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                if (!text.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var source = renderer.sharedMaterial;
                var atlas = text.font && text.font.material ? text.font.material.mainTexture : source ? source.mainTexture : null;
                if (!atlas || (source && source.shader == shader && source.mainTexture == atlas)) continue;
                if (!signMaterials.TryGetValue(atlas, out var material))
                {
                    material = new Material(shader) { name = "Carrier depth-tested signage", mainTexture = atlas };
                    signMaterials.Add(atlas, material);
                    materials.Add(material);
                }
                renderer.sharedMaterial = material;
            }
        }
        internal void UpdateFlightTelemetry(float speed,float altitude,bool orbital)
        {
            if(telemetry)telemetry.text=$"CARRIER NAVIGATION  /  {(orbital?"ORBIT":"ATMOSPHERE")}\n{speed*3.6f:000} KM/H    ALT {altitude:0000} M";
        }

        void OnDestroy(){foreach(var mat in materials) if(mat) Release(mat);foreach(var mesh in meshes) if(mesh) Release(mesh); }
        static void Release(Object item){if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
    }
}
