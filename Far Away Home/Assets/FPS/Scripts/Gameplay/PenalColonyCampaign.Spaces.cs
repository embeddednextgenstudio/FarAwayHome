using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PenalColonyCampaign
    {
        readonly List<Material> materials = new();
        GameObject prison, transport, citySite, warden, secondWarden, cellDoor, serviceDoor, lockerDisplay, cageDoor;
        Transform latch, isolationSwitch, transferSwitch, weaponRack, hatch, rescuePanel, worker, supply, shuttle;
        Vector3 cell, panelStart, armoryStart, cityEntry, captiveWorker, freedWorker;
        Vector3 origin;
        Material hull, floor, trim, red, blue, white;
        Transform cellDoorVisual;
        Vector3 closedDoorVisualPosition;
        float originalViewDistance;
        bool originalFog;
        Transform cellWarden;
        Vector3 baseViewPosition;

        void BuildSpaces()
        {
            cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            origin = new Vector3(0f, Mathf.Max(player.KillHeight + 12f, -36f), -90f);
            cell = origin + new Vector3(0, .05f, 0);
            panelStart = origin + new Vector3(0, .05f, 19.4f);
            armoryStart = origin + new Vector3(0, .05f, 26f);
            hull = CreateMaterial("Colony steel", new Color(.13f,.19f,.24f));
            floor = CreateMaterial("Grated floor", new Color(.20f,.25f,.27f));
            trim = CreateMaterial("Machinery", new Color(.32f,.36f,.37f));
            red = CreateMaterial("Interlock red", new Color(.83f,.20f,.12f), true);
            blue = CreateMaterial("Circuit cyan", new Color(.14f,.8f,.87f), true);
            white = CreateMaterial("Prison workwear", new Color(.65f,.49f,.26f));
            SurfaceMaps(hull, true, Vector2.one);
            SurfaceMaps(floor, true, new Vector2(3f,8f));
            SurfaceMaps(trim, false, Vector2.one);
            prison = new GameObject("Penal colony service level");
            prison.transform.position = origin;
            var p = prison.transform;
            Box(p, "Deck", new Vector3(0,-.3f,16), new Vector3(10,.6f,38), floor);
            Box(p, "Ceiling", new Vector3(0,3.6f,16), new Vector3(10,.5f,38), hull);
            Wall(p,-4.9f,16,.3f,38);
            Wall(p,4.9f,16,.3f,38);
            Wall(p,0,-2.85f,10,.3f);
            Wall(p,0,34.85f,10,.3f);
            Wall(p,-2.55f,3.1f,4.7f,.3f);
            Wall(p,3.54f,3.1f,2.7f,.3f);
            cellDoor = Box(p,"Cell 07 door",new Vector3(1.05f,1.6f,3.1f),new Vector3(2.6f,3.25f,.27f),trim);
            latch = PanelAt(p, "Cell 07 · Maintenance release", new Vector3(-.45f,1.1f,2.83f), red);
            for (int i = 0; i < 9; i++)
                Box(p,"Service pipe bracket",new Vector3(-4.55f,2.75f,i * 3.8f),new Vector3(.35f,.24f,.5f),trim);
            Box(p,"Exhaust main",new Vector3(-4.6f,2.85f,15),new Vector3(.23f,.23f,33),trim);
            Box(p,"Cell bunk",new Vector3(-3.25f,.49f,-.5f),new Vector3(1.3f,.98f,2.7f),trim);
            Sign(p,"CELL 07",new Vector3(.6f,2.55f,2.85f),0);
            for (int i = 0; i < 3; i++)
            {
                float z = 7f + i * 4.5f;
                Box(p,"Patrol cover",new Vector3(i % 2 == 0 ? -2.9f : 2.9f,.95f,z),
                    new Vector3(2.15f,1.9f,1.5f),trim);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = 1.5f + i * 6;
                Box(p,"Bulkhead light",new Vector3(0,3.28f,z),new Vector3(2,.10f,.25f),blue,false);
                Lamp(p,new Vector3(0,2.9f,z),i % 3 == 0 ? new Color(1,.78f,.56f) : new Color(.61f,.79f,1),4.0f,9);
            }
            Sign(p,"SERVICE WING",new Vector3(-1.7f,2.55f,19.8f),0);
            isolationSwitch = PanelAt(p,"1  EXHAUST ISOLATOR",new Vector3(-3.9f,1.12f,20.1f),red);
            transferSwitch = PanelAt(p,"2  TRANSFER POWER",new Vector3(3.85f,1.12f,22.2f),red);
            Wall(p,-3.0f,24,3.8f,.35f);
            Wall(p,3.0f,24,3.8f,.35f);
            serviceDoor = Box(p,"Armory interlock",new Vector3(0,1.6f,24),new Vector3(2.25f,3.25f,.33f),hull);
            Box(p,"Evidence locker",new Vector3(-2.8f,.7f,28.1f),new Vector3(1.7f,1.4f,1.2f),trim);
            weaponRack = PanelAt(p,"CONFISCATED SIDEARM",new Vector3(-2.8f,1.27f,27.42f),blue);
            lockerDisplay = Box(p,"Sidearm indicator",new Vector3(-2.8f,1.5f,27.8f),new Vector3(.53f,.15f,.22f),white,false);
            hatch = PanelAt(p,"SERVICE HATCH · MARS",new Vector3(0,1.2f,34.47f),blue);
            warden = CastActor(p,"OWD Corridor Guard",new Vector3(.2f,0,7.8f),0,true,out firstPatrol).gameObject;
            firstBeam = PatrolLamp(warden.transform);
            secondWarden = CastActor(p,"OWD Service Guard",new Vector3(.8f,0,15.5f),180,true,out secondPatrol).gameObject;
            secondBeam = PatrolLamp(secondWarden.transform);
            InstallPrisonKit(p);
            originalViewDistance = player.PlayerCamera.farClipPlane;
            originalFog = RenderSettings.fog;
            BuildTransport();
            BuildCityContact();
            SetUpSound(p);
        }

        void InstallPrisonKit(Transform parent)
        {
            var kit = Resources.Load<GameObject>("PenalColonyKit");
            if (!kit) return;
            var door = kit.transform.Find("PressureDoor");
            var wall = kit.transform.Find("ServiceWall");
            var surfaces = new Dictionary<string, Material>();
            if (door)
            {
                closedDoorVisualPosition = new Vector3(1.05f, .02f, 3.1f);
                cellDoorVisual = Place(door, "Cell 07 · pressure door", closedDoorVisualPosition, 0);
                cellDoor.GetComponent<Renderer>().enabled = false;
                Place(door, "Armory · pressure door", new Vector3(0, .02f, 24f), 0, serviceDoor.transform);
                serviceDoor.GetComponent<Renderer>().enabled = false;
            }
            if (wall)
                for (int i = 0; i < 5; i++)
                    foreach (int side in new[]{-1, 1})
                        Place(wall, "Machined service wall", new Vector3(side * 4.6f, .02f, 1.15f + 3.6f * i), 90);

            Transform Place(Transform model, string label, Vector3 point, float yaw, Transform container = null)
            {
                var mount = new GameObject(label).transform;
                mount.SetParent(parent, false);
                mount.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
                if (container)
                {
                    mount.SetParent(container, true);
                    // Account for the scale of the invisible collision box.
                    mount.localScale = new Vector3(.86f / container.localScale.x,
                        1f / container.localScale.y, 1f / container.localScale.z);
                }
                // Keep the model import's axis and unit conversion on the child.
                var visual = Instantiate(model, mount, false);
                foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (!slots[i]) continue;
                        string name = slots[i].name;
                        if (!surfaces.TryGetValue(name, out var material))
                        {
                            Color color = name switch
                            {
                                "PA_Frame" => new Color(.10f,.14f,.17f),
                                "PA_Plate" => new Color(.24f,.31f,.34f),
                                "PA_Recess" => new Color(.041f,.056f,.064f),
                                "PA_Bare_Metal" => new Color(.49f,.53f,.53f),
                                "PA_Ochre" => new Color(.75f,.39f,.10f),
                                "PA_Status" => new Color(.10f,.69f,.72f),
                                _ => slots[i].color
                            };
                            material = CreateMaterial(name, color, name == "PA_Status");
                            material.SetFloat("_Metallic", name == "PA_Bare_Metal" ? .63f : .2f);
                            material.SetFloat("_Smoothness", name == "PA_Bare_Metal" ? .48f : .32f);
                            if (name == "PA_Frame" || name == "PA_Plate" || name == "PA_Bare_Metal")
                                SurfaceMaps(material, false, Vector2.one);
                            surfaces.Add(name, material);
                        }
                        slots[i] = material;
                    }
                    renderer.sharedMaterials = slots;
                }
                return mount;
            }
        }

        void AnimateCellDoor()
        {
            if (!cellDoorVisual) return;
            var target = closedDoorVisualPosition + Vector3.up * (cellDoor.activeSelf ? 0f : 3.25f);
            cellDoorVisual.localPosition = Vector3.MoveTowards(cellDoorVisual.localPosition, target, Time.deltaTime * 5.8f);
            cellDoorVisual.gameObject.SetActive(cellDoor.activeSelf ||
                cellDoorVisual.localPosition.y < closedDoorVisualPosition.y + 3.22f);
        }

        void Wall(Transform parent, float x,float z,float width,float depth)
            => Box(parent,"Bulkhead",new Vector3(x,1.62f,z),new Vector3(width,3.35f,depth),hull);

        void TickGuard()
        {
            if (step == Step.Cell && player.transform.position.z >= origin.z + 18.8f)
            {
                Advance(Step.ServiceWing);
                return;
            }
            float priorAlert = alert;
            bool seen = ScanPatrol(firstPatrol,firstBeam,new Vector3(.2f,0,7.8f),
                new Vector3(.2f,0,12.8f),1.42f,ref patrolForward);
            seen |= ScanPatrol(secondPatrol,secondBeam,new Vector3(.8f,0,15.5f),
                new Vector3(.8f,0,18.3f),1.18f,ref sentryForward);
            alert = Mathf.MoveTowards(alert, seen ? 1f : 0f, Time.deltaTime * (seen ? .75f : 1.35f));
            if (priorAlert < .25f && alert >= .25f) SoundAlarm();
            if (alert >= 1f)
            {
                ResetAtCheckpoint();
                Note("The patrol spotted you. Wait for the searchlight to pass, then move from cover to cover.");
            }
        }
        void BuildTransport()
        {
            transport = new GameObject("Prisoner transfer staging");
            transport.transform.position = origin + new Vector3(20,0,0);
            var t = transport.transform;
            Box(t,"Shuttle deck",new Vector3(0,-.2f,0),new Vector3(7,.4f,13),floor);
            Box(t,"Shuttle ceiling",new Vector3(0,3.4f,0),new Vector3(7,.3f,13),hull);
            Box(t,"Cabin side",new Vector3(-3.5f,1.5f,0),new Vector3(.3f,3.3f,13),hull);
            Box(t,"Cabin side",new Vector3(3.5f,1.5f,0),new Vector3(.3f,3.3f,13),hull);
            Box(t,"Cargo ramp",new Vector3(0,1.5f,6.1f),new Vector3(7,3.4f,.35f),trim);
            Sign(t,"OWD  /  PRISONER TRANSFER",new Vector3(0,2.3f,5.9f),0);
            CastActor(t,"Escort 01",new Vector3(-1.55f,0,3.7f),180,true,out _);
            CastActor(t,"Escort 02",new Vector3(1.55f,0,3.7f),180,true,out _);
            Lamp(t,new Vector3(0,2.9f,2),new Color(.53f,.76f,1),7,15);
            Box(t,"Landing apron", new Vector3(9,-.4f,18),new Vector3(18,.5f,15),floor);
            shuttle = new GameObject("Prison transport shuttle").transform;
            shuttle.SetParent(t,false);
            Box(shuttle,"Fuselage",new Vector3(0,0,0),new Vector3(4.9f,1.65f,6.6f),hull);
            Box(shuttle,"Cockpit",new Vector3(0,.33f,3.28f),new Vector3(3,.97f,1.2f),trim);
            Box(shuttle,"Port thruster",new Vector3(-2.75f,-.18f,-1.15f),new Vector3(.9f,.85f,3.2f),blue,false);
            Box(shuttle,"Starboard thruster",new Vector3(2.75f,-.18f,-1.15f),new Vector3(.9f,.85f,3.2f),blue,false);
            Lamp(t,new Vector3(10,4,15),new Color(1,.55f,.35f),7,20);
            cellWarden = CastActor(prison.transform,"Cell escort",new Vector3(1.3f,0,2.1f),0,true,out escortMotion);
            cellWarden.gameObject.SetActive(false);
            baseViewPosition = player.PlayerCamera.transform.localPosition;
        }

        void ShowTransport(float elapsed)
        {
            var t = transport.transform;
            var view = player.PlayerCamera.transform;
            if (elapsed < 2.7f)
                view.SetPositionAndRotation(t.TransformPoint(new Vector3(0,1.57f,-4.6f)),Quaternion.identity);
            else if (elapsed < 5.4f)
            {
                shuttle.localPosition = new Vector3(9,Mathf.Lerp(4.5f,.7f,(elapsed-2.7f)/2.7f),20);
                var pos = t.TransformPoint(new Vector3(17,3.5f,13));
                view.SetPositionAndRotation(pos,Quaternion.LookRotation(shuttle.position-pos));
            }
            else
            {
                var pos = origin + new Vector3(0,1.56f,-1.7f);
                cellWarden.gameObject.SetActive(true);
                if (escortMotion) escortMotion.MoveTowards(new Vector3(1.3f,0,2.85f), .78f);
                view.SetPositionAndRotation(pos,Quaternion.identity);
            }
        }

        void BuildCityContact()
        {
            cityEntry = SurfaceAt(-42,-151);
            citySite = new GameObject("Detention annex and Pump Station");
            citySite.transform.position = SurfaceAt(-31,-153);
            var c = citySite.transform;
            Box(c,"Annex floor",new Vector3(0,-.12f,0),new Vector3(7,.28f,6),floor);
            Box(c,"Annex rear",new Vector3(0,1.3f,2.8f),new Vector3(7,2.6f,.25f),hull);
            Box(c,"Annex side",new Vector3(3.4f,1.3f,0),new Vector3(.25f,2.6f,5.6f),hull);
            Box(c,"Annex side",new Vector3(-3.4f,1.3f,0),new Vector3(.25f,2.6f,5.6f),hull);
            Box(c,"Annex canopy",new Vector3(0,2.65f,0),new Vector3(7,.25f,6),hull);
            cageDoor = new GameObject("Detention gate");
            cageDoor.transform.SetParent(c,false);
            for(int i=0;i<13;i++)
                Box(cageDoor.transform,"Gate bar",new Vector3(i*.48f-2.88f,1.3f,-2.8f),new Vector3(.12f,2.6f,.12f),trim);
            Box(cageDoor.transform,"Gate collision panel",new Vector3(0,1.3f,-2.8f),new Vector3(6.6f,2.6f,.1f),trim)
                .GetComponent<Renderer>().enabled = false;
            rescuePanel = PanelAt(c,"MARA · DETENTION RELEASE",new Vector3(-2.45f,1.22f,-3.02f),red);
            supply = PanelAt(c,"PUMP STATION · MED SUPPLIES", new Vector3(2,1.05f,1.8f),blue);
            Box(c,"Supply bench",new Vector3(2,.50f,2),new Vector3(1.5f,1f,1.1f),trim);
            Sign(c,"PUMP STATION · 07",new Vector3(0,2.83f,-2.72f),0);
            Lamp(c,new Vector3(0,2.2f,-1),new Color(.75f,.86f,1),4,9);
            DressPumpStation(c);
            worker = CastActor(c,"Mara · Resistance pump technician",new Vector3(-.4f,.04f,.15f),180,false,out maraMotion);
            captiveWorker = worker.position;
            freedWorker = c.TransformPoint(new Vector3(-1.55f,.04f,1.32f));
        }
        Vector3 SurfaceAt(float x, float z)
        {
            Vector3 seed = new Vector3(x, session.ClinicBed.position.y + 1.7f,z);
            if (Physics.Raycast(seed,Vector3.down,out var hit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * .06f;
            return seed - Vector3.up * 1.7f;
        }

        Transform Human(Transform parent,string name,Vector3 at,Material suit)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent,false);
            root.localPosition = at;
            Box(root,"Suit",new Vector3(0,1.13f,0),new Vector3(.57f,.7f,.35f),suit,false);
            Box(root,"Helmet",new Vector3(0,1.67f,0),new Vector3(.34f,.34f,.32f),trim,false);
            Box(root,"Visor",new Vector3(0,1.68f,-.17f),new Vector3(.26f,.10f,.03f),blue,false);
            foreach(float x in new[]{-.18f,.18f})
                Box(root,"Boot and leg",new Vector3(x,.36f,0),new Vector3(.21f,.72f,.23f),hull,false);
            foreach(float x in new[]{-.38f,.38f})
                Box(root,"Sleeve",new Vector3(x,1.06f,0),new Vector3(.16f,.57f,.19f),suit,false);
            return root;
        }

        GameObject Box(Transform parent,string name,Vector3 center,Vector3 size,Material surface,bool solid=true)
        {
            var box=GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name=name;
            box.transform.SetParent(parent,false);
            box.transform.localPosition=center;
            box.transform.localScale=size;
            box.GetComponent<Renderer>().sharedMaterial=surface;
            if (!solid) box.GetComponent<Collider>().enabled=false;
            return box;
        }

        Transform PanelAt(Transform parent,string label,Vector3 center,Material surface)
        {
            var sign=Box(parent,label,center,new Vector3(.48f,.39f,.16f),surface,false).transform;
            Sign(parent,label,center+new Vector3(0,.43f,-.09f),0);
            return sign;
        }

        void SetSignal(Transform signal,bool ready) => signal.GetComponent<Renderer>().sharedMaterial=ready?blue:red;

        void Sign(Transform parent,string label,Vector3 center,float yaw)
        {
            var go=new GameObject(label,typeof(TextMesh));
            go.transform.SetParent(parent,false);
            go.transform.localPosition=center;
            go.transform.localRotation=Quaternion.Euler(0,yaw,0);
            var text=go.GetComponent<TextMesh>();
            text.text=label;
            text.anchor=TextAnchor.MiddleCenter;
            text.fontSize=32;
            text.characterSize=.027f;
            text.color=new Color(.76f,.96f,1);
        }

        void Lamp(Transform parent,Vector3 center,Color color,float power,float range)
        {
            var light=new GameObject("Deck practical",typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent,false);
            light.transform.localPosition=center;
            light.type=LightType.Point;
            light.color=color;
            light.intensity=power;
            light.range=range;
        }

        Material CreateMaterial(string name,Color color,bool emissive=false)
        {
            var result=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name,color=color };
            result.SetFloat("_Smoothness",.22f);
            if(emissive)
            {
                result.EnableKeyword("_EMISSION");
                result.SetColor("_EmissionColor",color*.9f);
            }
            materials.Add(result);
            return result;
        }

        void OnDestroy()
        {
            if (started && InPrison) RenderSettings.fog = originalFog;
            if (synthesizedAlarm) Destroy(synthesizedAlarm);
            foreach(var material in materials) if(material) Destroy(material);
            foreach(var root in new[]{prison,transport,citySite}) if(root) Destroy(root);
        }
    }
}
