using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.SpaceTravel
{
    public sealed class FAHNavigationHolograms : MonoBehaviour
    {
        const float Reach=8f, TargetRadius=.68f;
        static readonly string[] Ports={"helix","meridian","sidon-valley","orbital-relay"};
        static readonly string[] Names={"Mars · Helix","Mars · Meridian","Earth","Orbital Station"};
        static readonly Color[] Colors={new(1f,.47f,.24f),new(1f,.66f,.29f),new(.34f,.76f,1f),new(.39f,.81f,1f)};
        static readonly string[] DestinationInfo={
            "SURFACE PAD\nHelix City",
            "SURFACE PAD\nGlass Meridian",
            "SURFACE PAD\nCanopy Landing",
            "ORBITAL DOCK\nRelay concourse"
        };
        readonly List<Material> owned=new();
        readonly Transform[] targets=new Transform[4];
        readonly Transform[] figures=new Transform[4];
        readonly TextMeshPro[] labels=new TextMeshPro[4];
        readonly TextMeshPro[] readouts=new TextMeshPro[4];
        FAHSpaceTravelManager manager;
        PlayerInputHandler input;
        bool built;
        int consumedFrame=-1;
        int focused=-1;
        string message;
        float messageUntil;
        public bool IsTargeted => focused>=0;
        internal Vector3 Approach => transform.TransformPoint(new Vector3(0,.10f,-5.5f));

        internal void Configure(FAHSpaceTravelManager owner)
        {
            manager=owner;
            input=manager.Player ? manager.Player.GetComponent<PlayerInputHandler>() : null;
            Build();
            if(input)
            {
                input.WorldInteractionUsesJump=ConsumesControllerJump;
                input.WorldControlContext=ShipContext;
            }
        }

        GameplayControlContext? ShipContext() => manager && manager.Aboard ? GameplayControlContext.Spaceship : null;

        internal void Build()
        {
            if(built) return;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader) return;
            built=true;
            var dark=Paint(shader,new Color(.042f,.075f,.112f));
            Part(transform,"Navigation table",PrimitiveType.Cube,new Vector3(0,.58f,0),new Vector3(8.6f,1.16f,1.25f),dark,true);
            Label(transform,"DESTINATIONS",new Vector3(0,.81f,-.635f),4.5f,new Color(.58f,.90f,1f),6f);
            for(int i=0;i<Ports.Length;i++)
            {
                var color=Colors[i];
                var beam=Paint(shader,color);
                var volume=Paint(shader,Color.Lerp(new Color(.025f,.065f,.085f),color,.33f));
                float x=(i-1.5f)*2.12f;
                Part(transform,"Hologram emitter",PrimitiveType.Cylinder,new Vector3(x,1.17f,0),
                    new Vector3(1.35f,.025f,.88f),beam);
                var anchor=new GameObject(Names[i]).transform;
                anchor.SetParent(transform,false);
                anchor.localPosition=new Vector3(x,1.96f,0);
                targets[i]=anchor;
                var figure=new GameObject("Projection").transform;
                figure.SetParent(anchor,false);
                figures[i]=figure;
                if(i==3) Station(figure,beam,volume);
                else Planet(figure,beam,volume);
                labels[i]=Label(transform,Names[i],new Vector3(x,1.34f,-.69f),2.92f,color,2.1f);
                readouts[i]=Label(transform,DestinationInfo[i],new Vector3(x,2.91f,0),2.5f,color,2.1f);
                readouts[i].gameObject.SetActive(false);
            }
        }

        void Planet(Transform parent,Material beam,Material core)
        {
            Part(parent,"Planet globe",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.77f,core);
            for(int i=-1;i<=1;i++) Ring(parent,new Vector3(0,i*.21f,0),Vector3.up,
                Mathf.Sqrt(.42f*.42f-i*i*.21f*.21f),beam,.018f);
            Ring(parent,Vector3.zero,Vector3.right,.421f,beam,.018f);
            Ring(parent,Vector3.zero,new Vector3(.26f,1f,.3f),.61f,beam,.019f);
        }

        void Station(Transform parent,Material beam,Material core)
        {
            Part(parent,"Relay core",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.35f,.36f,.35f),core);
            Part(parent,"Docking crossbeam",PrimitiveType.Cube,Vector3.zero,new Vector3(1.12f,.09f,.12f),beam);
            Ring(parent,Vector3.zero,Vector3.up,.54f,beam,.051f);
            Ring(parent,Vector3.zero,new Vector3(.21f,.8f,.3f),.58f,beam,.022f);
            foreach(float side in new[]{-1f,1f})
                Part(parent,"Solar array",PrimitiveType.Cube,new Vector3(side*.61f,0,0),new Vector3(.22f,.045f,.48f),core);
        }

        static void Ring(Transform parent,Vector3 center,Vector3 normal,float radius,Material material,float width)
        {
            var ring=new GameObject("Projection ring").AddComponent<LineRenderer>();
            ring.transform.SetParent(parent,false);
            ring.useWorldSpace=false;
            ring.loop=true;
            ring.widthMultiplier=width;
            ring.sharedMaterial=material;
            ring.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows=false;
            var rotation=Quaternion.FromToRotation(Vector3.up,normal.normalized);
            var points=new Vector3[48];
            for(int i=0;i<points.Length;i++)
            {
                float angle=i*Mathf.PI*2f/points.Length;
                points[i]=center+rotation*new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
            }
            ring.positionCount=points.Length;
            ring.SetPositions(points);
        }

        Material Paint(Shader shader,Color color)
        {
            var material=new Material(shader){color=color};
            owned.Add(material);
            return material;
        }

        static void Part(Transform parent,string name,PrimitiveType shape,Vector3 position,Vector3 size,Material material,bool solid=false)
        {
            var part=GameObject.CreatePrimitive(shape);
            part.name=name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=material;
            part.GetComponent<Collider>().enabled=solid;
        }

        static TextMeshPro Label(Transform parent,string name,Vector3 position,float size,Color color,float width)
        {
            var label=new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent,false);
            label.transform.localPosition=position;
            label.rectTransform.sizeDelta=new Vector2(width,.55f);
            label.alignment=TextAlignmentOptions.Center;
            label.fontSize=size;
            label.color=color;
            label.text=name;
            return label;
        }

        public int Pick(Ray aim)
        {
            float nearest=Reach;
            int result=-1;
            for(int i=0;i<targets.Length;i++)
            {
                if(!targets[i]) continue;
                Vector3 delta=targets[i].position-aim.origin;
                float projected=Vector3.Dot(delta,aim.direction);
                if(projected<=0 || projected>=nearest || (delta-aim.direction*projected).sqrMagnitude>TargetRadius*TargetRadius)
                    continue;
                nearest=projected;
                result=i;
            }
            return result;
        }

        int Focus()
        {
            if(!built || !manager || !manager.CanSelectHologram() || !input ||
                !input.CanProcessInput() || input.ActivityCapturesInput) return -1;
            Vector3 local=transform.InverseTransformPoint(manager.Player.position);
            if(Mathf.Abs(local.x)>5.4f || local.z>-.70f || local.z< -8.2f || Mathf.Abs(local.y)>2.9f) return -1;
            var view=manager.Player.GetComponent<PlayerCharacterController>()?.PlayerCamera;
            if(!view) return -1;
            var ray=new Ray(view.transform.position,view.transform.forward);
            int hit=Pick(ray);
            if(hit<0) return -1;
            float distance=Vector3.Dot(targets[hit].position-ray.origin,ray.direction);
            return Physics.Raycast(ray,out _,Mathf.Max(0,distance-TargetRadius),Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? -1 : hit;
        }

        bool ConsumesControllerJump()
        {
            var confirm=Gamepad.current?.buttonSouth;
            return confirm!=null && (confirm.isPressed || confirm.wasPressedThisFrame) &&
                (input.Held(UnifiedControl.Destination) || input.Pressed(UnifiedControl.Destination)) &&
                (Time.frameCount==consumedFrame || Focus()>=0);
        }

        void Update()
        {
            if(!built || !manager || !manager.Aboard)
            {
                if(focused>=0 && readouts[focused]) readouts[focused].gameObject.SetActive(false);
                focused=-1;
                return;
            }
            focused=Focus();
            for(int i=0;i<figures.Length;i++)
            {
                figures[i].localRotation=Quaternion.Euler(0,Time.unscaledTime*(i==focused?42f:19f),0);
                figures[i].localScale=Vector3.one*(i==focused?1.15f:1f);
                labels[i].color=i==focused?Color.white:Colors[i];
                if(readouts[i].gameObject.activeSelf!=(i==focused))
                    readouts[i].gameObject.SetActive(i==focused);
            }
            if(focused<0 || !input.Pressed(UnifiedControl.Destination)) return;
            consumedFrame=Time.frameCount;
            message=manager.TravelFromHologram(Ports[focused]);
            messageUntil=Time.unscaledTime+2.6f;
        }

        void OnGUI()
        {
            if(!manager || !manager.CanSelectHologram() || focused<0) return;
            string prompt=Time.unscaledTime<messageUntil && !string.IsNullOrEmpty(message) ? message :
                input.BindingName(UnifiedControl.Destination,input.UsesGamepad)+"   ·   "+
                (focused==3?"Dock at ":"Land at ")+Names[focused];
            GUI.Box(new Rect((Screen.width-344f)*.5f,Screen.height-153,344f,40f),prompt);
        }

        void OnDestroy()
        {
            if(input && input.WorldInteractionUsesJump==ConsumesControllerJump) input.WorldInteractionUsesJump=null;
            if(input && input.WorldControlContext==ShipContext) input.WorldControlContext=null;
            foreach(var material in owned)
                if(material)
                {
                    if(Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
                }
        }
    }
}
