using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        static Material residentSignBacking;
        public Transform HomeFor(string id)=>Residents.FirstOrDefault(x=>x&&x.ResidentId==id)?.Home;
        IEnumerator BuildNeighborhood()
        {
            var all=FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach(var profile in SocialResidents.All)
            {
                // Other startup systems remove temporary objects while this coroutine yields.
                // Unity's destroyed transforms remain in the snapshot as managed references.
                var building=all.FirstOrDefault(t=>t&&t.name==profile.Building&&t.Find("Playable floor 1"));
                if(!building){SetupWarnings.Add(profile.Name+": building "+profile.Building+" not found.");continue;}
                var floor=building.Find("Playable floor 1");
                var door=floor.Find("Passenger door");
                if(!door){SetupWarnings.Add(profile.Name+": entrance missing.");continue;}
                var additions=new GameObject(profile.Name+" · residence").transform;additions.SetParent(floor,false);
                var home=Anchor(additions,"Resident return point",new Vector3(-4,.08f,door.localPosition.z+4.5f));
                var entry=Anchor(additions,"Street entrance",new Vector3(0,.08f,door.localPosition.z-2.2f));
                var work=Anchor(additions,"Work arrival",new Vector3(3,.08f,door.localPosition.z-3.5f));
                var leisure=Anchor(additions,"Social meeting",new Vector3(-3,.08f,door.localPosition.z-3.5f));
                string venue=profile.Activity+":"+profile.Id;Venues[venue]=leisure;
                if(!Venues.ContainsKey(profile.Activity))Venues[profile.Activity]=leisure;
                Furnish(additions,profile,door.localPosition.z);
                Sign(additions,profile.Name+"\n"+profile.Home,new Vector3(2,1.45f,door.localPosition.z-.2f),.12f);
                var actor=new GameObject(profile.Name);actor.transform.SetParent(transform,false);actor.transform.position=home.position;
                var resident=actor.AddComponent<SocialResidentActor>();
                resident.Initialize(this,profile.Id,home,entry,work,leisure);Residents.Add(resident);
                Register(resident.GetComponent<SocialIdentity>());
                var access=door.gameObject.AddComponent<ResidentDoorAccess>();access.Panel=door.Find("Door panel");access.Resident=actor.transform;
                access.Inside=door.position+door.forward*2.2f;access.Outside=door.position-door.forward*2.2f;
                yield return new WaitForSeconds(.25f);
            }
            if(Residents.Count>0)
            {
                foreach(var hub in new[]{("cafe","theo"),("music","julian"),("market","rafiq"),("walk","noah"),("garden","noah"),("race","mateo"),("workshop","owen")})
                {var host=Residents.FirstOrDefault(x=>x.ResidentId==hub.Item2);if(host)Venues[hub.Item1]=host.Leisure;}
                var board=Anchor(Residents[0].Entrance.parent,"Neighborhood directory",Residents[0].Entrance.localPosition+new Vector3(2.4f,0,-.2f));
                Sign(board,"MERIDIAN NEIGHBORS\nF6 · Directory & relationships\nG · Talk to a nearby resident",new Vector3(0,1.4f,0),.13f);
                var terminal=FieldTerminal.Instance;
                if(terminal)
                {
                    var list=terminal.Locations==null?new System.Collections.Generic.List<FieldTerminal.Location>():terminal.Locations.ToList();
                    foreach(var actor in Residents)list.Add(new FieldTerminal.Location{Name=actor.Profile.Name+" · home",Point=actor.Entrance});
                    terminal.Locations=list.ToArray();
                }
            }
        }
        static Transform Anchor(Transform parent,string label,Vector3 local)
        {var t=new GameObject(label).transform;t.SetParent(parent,false);t.localPosition=local;return t;}
        static void Sign(Transform parent,string text,Vector3 local,float size)
        {
            var go=new GameObject("Resident sign");go.transform.SetParent(parent,false);go.transform.localPosition=local;
            go.transform.localRotation=Quaternion.identity;
            var mesh=go.AddComponent<TextMesh>();mesh.text=text;mesh.fontSize=48;mesh.characterSize=size;mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;mesh.color=new Color(.65f,.94f,1);
            var bounds=go.GetComponent<Renderer>().bounds.size;
            go.transform.localScale=Vector3.one*Mathf.Min(1,3.8f/Mathf.Max(.01f,bounds.x));
            if(!residentSignBacking){residentSignBacking=new Material(Shader.Find("Universal Render Pipeline/Unlit"));residentSignBacking.color=new Color(.025f,.04f,.055f);}
            var plate=GameObject.CreatePrimitive(PrimitiveType.Cube);plate.name="Opaque sign backing";plate.transform.SetParent(go.transform,false);
            plate.transform.localPosition=new Vector3(0,0,.04f);plate.transform.localScale=new Vector3(Mathf.Max(.6f,bounds.x+.18f),Mathf.Max(.3f,bounds.y+.12f),.04f);
            Destroy(plate.GetComponent<Collider>());var renderer=plate.GetComponent<Renderer>();renderer.sharedMaterial=residentSignBacking;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        static void Furnish(Transform root,ResidentProfile profile,float front)
        {
            Material surface=null;
            var slab=root.parent.Find("Floor slab");if(slab&&slab.TryGetComponent<Renderer>(out var renderer))surface=renderer.sharedMaterial;
            void Box(string label,Vector3 p,Vector3 s)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(root,false);go.transform.localPosition=p;go.transform.localScale=s;
                if(surface)go.GetComponent<Renderer>().sharedMaterial=surface;
            }
            // Keep the main entrance and utility-room route clear. Existing upstairs bed/bath/lift stay usable.
            Box("Personal desk · "+profile.Job,new Vector3(-6,.72f,front+7),new Vector3(2.2f,.12f,1));
            Box("Resident seat",new Vector3(-6,.36f,front+5.9f),new Vector3(.65f,.72f,.65f));
            Box("Private bed",new Vector3(-7,.32f,front+3.4f),new Vector3(1.4f,.64f,2.25f));
            Box("Storage",new Vector3(-8,1,front+7.2f),new Vector3(.8f,2,.6f));
            int index=System.Array.FindIndex(SocialResidents.All,x=>x.Id==profile.Id);
            for(int i=0;i<2+index%3;i++)Box(profile.Id=="noah"?"Garden planter":"Personal equipment",new Vector3(-5.7f+i*.25f,.88f,front+7),new Vector3(.18f,.18f,.22f));
            Sign(root,profile.Name+"\n"+profile.Goal,new Vector3(-6,1.6f,front+7.4f),.075f);
        }
    }
}
