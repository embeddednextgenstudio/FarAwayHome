using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        Transform MechPart(Transform parent,string label,Vector3 position,Vector3 dimensions,Material finish,PrimitiveType shape=PrimitiveType.Cube)
        {
            var part=GameObject.CreatePrimitive(shape).transform;
            part.name=label;
            part.SetParent(parent,false);
            part.localPosition=position;
            part.localScale=dimensions;
            part.GetComponent<Collider>().enabled=false;
            part.GetComponent<Renderer>().sharedMaterial=finish;
            return part;
        }

        void BuildWalkerVisuals()
        {
            var d=duel;
            d.core=breacher.transform.Find("Exposed power core");
            d.core.localPosition=new Vector3(0,1.95f,1.34f);
            d.coreLight=d.core.gameObject.AddComponent<Light>();
            d.coreLight.range=2.2f;
            d.coreLight.color=new Color(.1f,.83f,1f);
            d.coreLight.intensity=0;
            d.muzzleLight=new GameObject("Repeater discharge").AddComponent<Light>();
            d.muzzleLight.transform.SetParent(d.walker,false);
            d.muzzleLight.range=3.4f;
            d.muzzleLight.color=new Color(1f,.58f,.24f);
            d.muzzleLight.intensity=0;
            d.armorFinish=MakeMaterial("Lunar walker · worn ceramic",new Color(.47f,.54f,.58f));
            var surfaces=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (surfaces) ApplySurface(d.armorFinish,surfaces.SteelAlbedo,surfaces.SteelNormal,2f);
            var frame=MakeMaterial("Lunar walker · ceramic plating",new Color(.72f,.73f,.70f));
            var rubber=MakeMaterial("Lunar walker · graphite tread",new Color(.055f,.06f,.065f));
            var thruster=MakeMaterial("Lunar walker · thrust",new Color(.15f,.7f,1f),true);
            var enemyFinish=MakeMaterial("Security walker · oxidized red",new Color(.47f,.16f,.09f));
            if (surfaces) ApplySurface(enemyFinish,surfaces.SteelAlbedo,surfaces.SteelNormal,2f);
            foreach(var root in new[]{d.walker,breacher.transform})
            {
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.transform==d.core || renderer.name=="Damageable hull") continue;
                    var parts=renderer.sharedMaterials;
                    for(int i=0;i<parts.Length;i++)
                        parts[i]=root==d.walker ? d.armorFinish : enemyFinish;
                    renderer.sharedMaterials=parts;
                }
            }
            var hull=d.walker.gameObject.AddComponent<BoxCollider>();
            hull.center=Vector3.up*1.77f;
            hull.size=new Vector3(2.6f,3.54f,2.1f);
            foreach (var joint in d.walker.GetComponentsInChildren<Transform>())
            {
                if (joint.name is "UpperLeg_L" or "LowerLeg_L" or "UpperLeg_R" or "LowerLeg_R")
                {
                    d.legs.Add(joint);
                    d.legRest.Add(joint.localRotation);
                }
            }
            for (int side=-1;side<=1;side+=2)
            {
                for (int j=-1;j<=1;j+=2)
                {
                    Vector3 pos=new Vector3(side*.82f,.24f,j*.32f);
                    MechPart(d.walker,"Roller spindle",pos-Vector3.right*side*.28f,new Vector3(.46f,.14f,.15f),steel);
                    var roller=MechPart(d.walker,"Traction roller",pos,new Vector3(.5f,.14f,.5f),rubber,PrimitiveType.Cylinder);
                    roller.localRotation=Quaternion.Euler(0,0,90);
                    d.rollers.Add(roller);
                    var hub=MechPart(d.walker,"Wheel hub",pos+Vector3.right*side*.154f,new Vector3(.3f,.03f,.3f),steel,PrimitiveType.Cylinder);
                    hub.localRotation=roller.localRotation;
                    MechPart(roller,"Tread marker",new Vector3(.36f,0,0),new Vector3(.16f,1.05f,.06f),frame);
                }
                MechPart(d.walker,"Suspension carrier",new Vector3(side*.55f,.52f,0),new Vector3(.29f,.58f,.91f),d.armorFinish);
                MechPart(d.walker,"Suspension brace",new Vector3(side*.55f,.95f,0),new Vector3(.17f,.52f,.35f),steel);
                MechPart(d.walker,"Side identification",new Vector3(side*1.14f,2.55f,-.58f),new Vector3(.09f,.16f,.69f),cyan);
                var thrusterHousing=MechPart(d.walker,"Boost nozzle",new Vector3(side*.79f,2.1f,-1.14f),
                    new Vector3(.36f,.25f,.36f),steel,PrimitiveType.Cylinder);
                thrusterHousing.localRotation=Quaternion.Euler(90,0,0);
                var jet=MechPart(d.walker,"Boost plume",new Vector3(side*.79f,2.1f,-1.72f),
                    new Vector3(.23f,.38f,.23f),thruster,PrimitiveType.Sphere);
                jet.localRotation=Quaternion.Euler(90,0,0);
                jet.gameObject.SetActive(false);
                d.jets.Add(jet);
                var gun=MechPart(d.walker,"Coil repeater",new Vector3(side*1.24f,2.15f,1.25f),
                    new Vector3(.23f,.64f,.23f),rubber,PrimitiveType.Cylinder);
                d.gunsights.Add(gun);
                gun.localRotation=Quaternion.Euler(90,0,0);
                var muzzle=new GameObject("Muzzle").transform;
                muzzle.SetParent(d.walker,false);
                muzzle.localPosition=new Vector3(side*1.24f,2.15f,1.95f);
                if (side<0) d.leftGun=muzzle;
                else d.rightGun=muzzle;
                MechPart(d.walker,"Shoulder launcher",new Vector3(side*.66f,3.09f,-.5f),
                    new Vector3(.4f,.42f,.83f),frame);
                for (int row=0;row<3;row++)
                {
                    var vent=MechPart(d.walker,"Launch tube",new Vector3(side*.66f,2.98f+.11f*row,-.07f),
                        new Vector3(.09f,.035f,.09f),rubber,PrimitiveType.Cylinder);
                    vent.localRotation=Quaternion.Euler(90,0,0);
                }
                var plate=MechPart(breacher.transform,"Reactive armor",new Vector3(side*.61f,1.95f,1.41f),
                    new Vector3(.64f,.9f,.16f),d.armorFinish);
                for (int j=0;j<3;j++)
                    MechPart(plate,"Armor vent",new Vector3(0,-.3f+j*.14f,.54f),new Vector3(.72f,.06f,.12f),rubber);
                d.shutters.Add(plate);
            }
            d.sight=new GameObject("Security mech targeting beam").AddComponent<LineRenderer>();
            d.sight.transform.SetParent(district,false);
            d.sight.positionCount=2;
            d.sight.sharedMaterial=amber;
            d.sight.startWidth=.055f;
            d.sight.endWidth=.025f;
            d.sight.enabled=false;
            d.impactRing=new GameObject("Salvo impact warning").AddComponent<LineRenderer>();
            d.impactRing.transform.SetParent(district,false);
            d.impactRing.sharedMaterial=amber;
            d.impactRing.positionCount=36;
            d.impactRing.loop=true;
            d.impactRing.startWidth=d.impactRing.endWidth=.055f;
            d.impactRing.enabled=false;
            d.cockpit=new GameObject("Walker instruments").transform;
            d.cockpit.SetParent(player.PlayerCamera.transform,false);
            for (int side=-1;side<=1;side+=2)
            {
                var rail=MechPart(d.cockpit,"Cockpit pillar",new Vector3(side*.59f,0,.64f),new Vector3(.065f,.91f,.08f),dark);
                rail.localRotation=Quaternion.Euler(0,0,side*9);
                MechPart(d.cockpit,"Grip base",new Vector3(side*.34f,-.35f,.48f),new Vector3(.09f,.16f,.09f),steel,PrimitiveType.Cylinder);
                var grip=MechPart(d.cockpit,"Control grip",new Vector3(side*.34f,-.215f,.48f),new Vector3(.043f,.085f,.046f),rubber,PrimitiveType.Cylinder);
                grip.localRotation=Quaternion.Euler(-14,0,side*7);
                for (int i=0;i<5;i++)
                    MechPart(d.cockpit,"Indicator",new Vector3(side*(.21f+.027f*i),-.305f,.49f),new Vector3(.016f,.012f,.02f),i==0 ? amber : cyan);
            }
            MechPart(d.cockpit,"Instrument sill",new Vector3(0,-.39f,.55f),new Vector3(1.3f,.15f,.28f),dark);
            for (int i=0;i<7;i++)
                MechPart(d.cockpit,"Console channel",new Vector3(-.12f+.04f*i,-.308f,.55f),new Vector3(.026f,.009f,.065f),i==3 ? amber : steel);
            foreach (var r in d.cockpit.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode=ShadowCastingMode.Off;
            d.cockpit.gameObject.SetActive(false);
        }

        void PoseWalker(float dt)
        {
            var d=duel;
            float pace=d.velocity.magnitude;
            for (int i=0;i<d.rollers.Count;i++)
                d.rollers[i].Rotate(Vector3.up,pace*dt*230f,Space.Self);
            for (int i=0;i<d.legs.Count;i++)
            {
                var joint=d.legs[i];
                float swing=Mathf.Sin(d.gait+(joint.name.EndsWith("_R") ? Mathf.PI : 0));
                float motion=joint.name.StartsWith("Upper") ? 16*swing : -20*Mathf.Max(0,swing);
                var axis=joint.InverseTransformDirection(d.walker.right);
                joint.localRotation=d.legRest[i]*Quaternion.AngleAxis(motion*Mathf.Clamp01(pace/3f)*(d.boosted ? .25f : 1f),axis);
            }
            foreach (var jet in d.jets)
            {
                jet.gameObject.SetActive(d.boosted || d.height>.05f);
                jet.localScale=new Vector3(.22f,.7f+.13f*Mathf.Sin(Time.time*42f),.22f);
            }
            for (int i=0;i<d.gunsights.Count;i++)
            {
                var barrel=d.gunsights[i];
                var point=barrel.localPosition;
                point.z=1.25f-d.recoil*.55f+(i==1 ? Mathf.Sin(Mathf.Clamp01((d.punchAt-Time.time)/.85f)*Mathf.PI)*.65f : 0f);
                barrel.localPosition=point;
            }
            if (pace>1 && !d.boosted && d.height==0 && Time.time>=d.nextStep)
            {
                d.nextStep=Time.time+.48f;
                if (d.stride) d.audio.PlayOneShot(d.stride,.55f);
            }
            float cover=Time.time<d.exposedUntil ? 1f : 0f;
            for (int i=0;i<d.shutters.Count;i++)
            {
                var panel=d.shutters[i];
                var pos=panel.localPosition;
                pos.x=Mathf.MoveTowards(pos.x,(i==0 ? -1 : 1)*(.46f+cover*.49f),dt*2);
                panel.localPosition=pos;
            }
        }

        void SetWalkerView(bool chase)
        {
            var d=duel;
            d.chase=chase;
            d.cockpit.gameObject.SetActive(!chase);
            foreach (var mesh in d.walker.GetComponentsInChildren<Renderer>(true))
                mesh.enabled=chase;
            d.cameraVelocity=Vector3.zero;
            UpdateMechCamera(true);
        }

        void UpdateMechCamera(bool immediate)
        {
            var d=duel;
            var view=player.PlayerCamera;
            var rotation=Quaternion.Euler(d.pitch,d.yaw,0);
            var focus=d.walker.position+Vector3.up*2.65f;
            var eye=focus+rotation*Vector3.forward*1.24f;
            if (d.chase)
            {
                // Keep the boom above the shoulders even when the pilot looks up.
                var heading=Quaternion.Euler(0,d.yaw,0);
                var offset=heading*new Vector3(1.8f,1.65f,-6.2f);
                float clearance=offset.magnitude;
                int count=Physics.SphereCastNonAlloc(focus,.25f,offset.normalized,d.cameraHits,clearance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)
                {
                    var hit=d.cameraHits[i];
                    if (!hit.collider || hit.transform.IsChildOf(d.walker) || hit.transform.IsChildOf(player.transform)) continue;
                    clearance=Mathf.Min(clearance,hit.distance-.12f);
                }
                bool blocked=clearance<(d.cockpit.gameObject.activeSelf ? 4.25f : 3.75f);
                if (d.cockpit.gameObject.activeSelf!=blocked)
                {
                    d.cockpit.gameObject.SetActive(blocked);
                    foreach(var mesh in d.walker.GetComponentsInChildren<Renderer>(true)) mesh.enabled=!blocked;
                    immediate=true;
                }
                if (!blocked) eye=focus+offset.normalized*clearance;
                if (clearance<offset.magnitude) immediate=true;
            }
            float dt=Time.deltaTime;
            d.recoil=Mathf.MoveTowards(d.recoil,0,dt*1.3f);
            d.shock=Mathf.MoveTowards(d.shock,0,dt*.7f);
            eye+=Vector3.up*(Mathf.Sin(d.gait*2)*.026f*Mathf.Clamp01(d.velocity.magnitude/4f));
            view.transform.position=immediate ? eye : Vector3.SmoothDamp(view.transform.position,eye,ref d.cameraVelocity,.065f);
            var aim=focus+rotation*Vector3.forward*18f;
            if (d.chase && !d.cockpit.gameObject.activeSelf)
                rotation=Quaternion.LookRotation(aim-view.transform.position);
            view.transform.rotation=rotation*Quaternion.Euler(-d.recoil*2f,d.shock*Mathf.Sin(Time.time*35f)*3f,0);
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,d.boosted ? 80f : 69f,1f-Mathf.Exp(-dt*7f));
        }

        void DrawDuel()
        {
            var d=duel;
            var matrix=GUI.matrix;
            float unit=Mathf.Min(Screen.width/980f,Screen.height/550f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(unit,unit,1));
            float w=Screen.width/unit,h=Screen.height/unit;
            panelStyle ??=new GUIStyle(GUI.skin.box){fontSize=18,alignment=TextAnchor.MiddleCenter};
            var instruments=new GUIStyle(panelStyle){fontSize=16,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(4,4,3,3)};
            var label=new GUIStyle(GUI.skin.label){fontSize=15,alignment=TextAnchor.MiddleCenter};
            var warm=new Color(1f,.68f,.27f);
            var tint=GUI.color;
            if (!d.chase)
            {
                GUI.color=new Color(.07f,.09f,.11f,.96f);
                GUI.DrawTexture(new Rect(0,0,88,h),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(w-88,0,88,h),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0,0,w,25),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0,h-46,w,46),Texture2D.whiteTexture);
            }
            GUI.color=tint;
            GUI.Box(new Rect(w*.5f-183,28,366,56),$"SECURITY WALKER   ·   {d.phase}/3   ·   {breacher.HullRatio*100f:0}%\n"+
                (Time.time<d.exposedUntil ? "CORE EXPOSED" : "ARMOR SEALED"),instruments);
            GUI.Box(new Rect(12,h-174,172,111),$"HULL   {d.armor:0} / 360\nBOOST   {d.fuel:0}%\nHEAT   {d.heat:0}%",panelStyle);
            GUI.Box(new Rect(w-198,h-174,186,111),$"{d.velocity.magnitude*3.6f:0} km/h\nMISSILES  {Mathf.Max(0,d.missileAt-Time.time):0.0}s\n{(d.overheated ? "VENTING" : "REPEATER")}",panelStyle);
            GUI.color=Time.time<d.hitUntil ? (d.landedHit ? Color.cyan : Color.white) : warm;
            float x=w*.5f,y=h*.5f;
            for (int i=-1;i<=1;i+=2)
            {
                GUI.DrawTexture(new Rect(x+i*15-4,y-1,8,2),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x-1,y+i*15-4,2,8),Texture2D.whiteTexture);
            }
            GUI.color=tint;
            if (Time.time<d.shieldUntil)
                GUI.Label(new Rect(x-110,y+22,220,32),"ARMOR DEFLECTED",label);
            else if (Time.time<d.ventUntil)
                GUI.Label(new Rect(x-110,y+22,220,32),"VENTING HEAT",label);
            if (Time.unscaledTime<subtitleUntil && !string.IsNullOrEmpty(subtitle))
                GUI.Box(new Rect(x-250,h-113,500,58),subtitle,instruments);
            if (d.strikeAt>0 || d.attackTime>Time.time)
                GUI.Box(new Rect(x-200,90,400,38),d.warning,panelStyle);
            var target=player.PlayerCamera.WorldToViewportPoint(d.core.position);
            if (target.z>0 && target.x>.12f && target.x<.88f && target.y>.14f && target.y<.85f)
            {
                GUI.color=Time.time<d.exposedUntil ? Color.cyan : warm;
                GUI.Label(new Rect(target.x*w-45,(1-target.y)*h-38,90,28),$"{Vector3.Distance(d.walker.position,breacher.transform.position):0} m",label);
                GUI.color=tint;
            }
            GUI.Label(new Rect(0,h-42,w,34),input.UsesGamepad ?
                "RT cannon   ·   LB missiles   ·   RB strike   ·   LS boost   ·   A hop   ·   Y camera   ·   Hold B to retry" :
                "LMB cannon   ·   Q missiles   ·   F strike   ·   Shift boost   ·   Space hop   ·   V camera   ·   Hold Esc to retry",label);
            GUI.matrix=matrix;
        }
    }
}
