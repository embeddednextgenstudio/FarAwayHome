using System;
using System.Globalization;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class AtlantisTowerKart : MonoBehaviour
    {
        internal static bool Active => current;
        static AtlantisTowerKart current;
        PlayerCharacterController player;
        PlayerInputHandler input;
        Transform launch, kart;
        readonly Transform[] rivals=new Transform[2];
        readonly float[] rivalProgress=new float[2];
        Camera view;
        GameObject weaponCamera;
        Vector3 cameraLocalPosition;
        Quaternion cameraLocalRotation;
        bool weaponVisible, playerEnabled;
        float started, finish, speed, previousAngle, progress;
        Vector3[] racingLine;
        float[] racingDistances;
        MeshCollider asphalt;
        float lapLength;

        internal void Configure(PlayerCharacterController actor,Transform entrance,Material dark,Material paint,
            GameObject kartModel=null,Material frame=null,Material tyres=null)
        {
            player=actor;
            launch=entrance;
            kart=new GameObject("Electric sprint kart").transform;
            kart.SetParent(transform,false);
            if(kartModel)
            {
                var model=Instantiate(kartModel,kart,false);
                // The imported SprintKart points along local -Z. The kart controller drives along +Z.
                model.transform.localRotation=Quaternion.Euler(0f,180f,0f);
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var material=renderer.name switch
                    {
                        "Kart body" => paint,
                        "Frame" => frame,
                        "Wheels" => tyres,
                        _ => dark
                    };
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++) slots[i]=material;
                    renderer.sharedMaterials=slots;
                }
            }
            else
            {
                KartPart("Kart chassis",new Vector3(0,.20f,0),new Vector3(.95f,.25f,1.62f),paint);
                KartPart("Seat",new Vector3(0,.45f,-.28f),new Vector3(.48f,.34f,.56f),dark);
                KartPart("Nose",new Vector3(0,.33f,.50f),new Vector3(.54f,.19f,.60f),paint);
                for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                    KartPart("Wheel",new Vector3(.51f*x,.18f,.53f*z),new Vector3(.17f,.34f,.35f),dark);
            }
            for(int i=0;i<rivals.Length;i++)
            {
                rivals[i]=Instantiate(kart,transform,false);
                rivals[i].name="Rival sprint kart "+(i+1);
                var chassis=kartModel ? rivals[i].GetChild(0).Find("Kart body") : rivals[i].GetChild(0);
                if(chassis && i==0) chassis.GetComponent<Renderer>().sharedMaterial=dark;
                rivals[i].gameObject.SetActive(false);
            }
            Park();
        }

        internal bool SetImportedCircuit(TextAsset route,MeshCollider surface)
        {
            if(!route || !surface) return false;
            var rows=route.text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
            if(rows.Length<12) return false;
            var points=new Vector3[rows.Length];
            for(int i=0;i<rows.Length;i++)
            {
                var pair=rows[i].Split(',');
                if(pair.Length!=2 || !float.TryParse(pair[0],NumberStyles.Float,CultureInfo.InvariantCulture,out float x) ||
                   !float.TryParse(pair[1],NumberStyles.Float,CultureInfo.InvariantCulture,out float z)) return false;
                points[i]=new Vector3(x,.055f,z);
            }
            racingDistances=new float[points.Length+1];
            for(int i=0;i<points.Length;i++)
                racingDistances[i+1]=racingDistances[i]+Vector3.Distance(points[i],points[(i+1)%points.Length]);
            lapLength=racingDistances[points.Length];
            if(lapLength<20f) return false;
            racingLine=points;
            asphalt=surface;
            return true;
        }

        void KartPart(string name,Vector3 position,Vector3 size,Material material)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name=name;part.transform.SetParent(kart,false);part.transform.localPosition=position;
            part.transform.localScale=size;
            part.GetComponent<Collider>().enabled=false;part.GetComponent<Renderer>().sharedMaterial=material;
        }

        bool Nearby => player && player.isActiveAndEnabled && launch &&
            (player.transform.position-launch.position).sqrMagnitude<8f;

        void Update()
        {
            if(!player) return;
            if(!input) input=player.GetComponent<PlayerInputHandler>();
            var key=Keyboard.current;
            var pad=Gamepad.current;
            if(current!=this)
            {
                if(!current && Nearby && input && input.CanProcessInput() && !input.ActivityCapturesInput &&
                    (key?.eKey.wasPressedThisFrame==true ||
                    (pad?.buttonWest.wasPressedThisFrame==true && !pad.leftShoulder.isPressed))) Begin();
                return;
            }
            if(player.IsDead || key?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            { End();return; }
            if(finish>0f || PhotoMode.CapturesInput || Time.timeScale<=0f) return;
            float stick=pad?.leftStick.x.ReadValue()??0f;
            float gas=(pad?.rightTrigger.ReadValue()??0f)-(pad?.leftTrigger.ReadValue()??0f);
            if(key!=null)
            {
                stick+=(key.dKey.isPressed?1f:0f)-(key.aKey.isPressed?1f:0f);
                gas+=(key.wKey.isPressed?1f:0f)-(key.sKey.isPressed?1f:0f);
            }
            float delta=Mathf.Min(.045f,Time.deltaTime);
            speed=Mathf.MoveTowards(speed,Mathf.Clamp(gas,-1f,1f)*(gas<0f?2.4f:asphalt?15f:9f),delta*7.4f);
            kart.localRotation*=Quaternion.Euler(0,Mathf.Clamp(stick,-1f,1f)*115f*delta*Mathf.Clamp(speed*.32f,-1f,1f),0);
            Vector3 move=kart.localPosition+kart.localRotation*Vector3.forward*speed*delta;
            float radius=new Vector2(move.x/10.6f,move.z/6.25f).magnitude;
            if(asphalt ? !OnAsphalt(move) : radius<.82f || radius>1.17f) speed*=.63f;
            else kart.localPosition=move;
            float angle=asphalt ? RouteAngle(kart.localPosition) :
                Mathf.Atan2(kart.localPosition.z/6.25f,kart.localPosition.x/10.6f)*Mathf.Rad2Deg;
            progress=Mathf.Max(0,progress+Mathf.DeltaAngle(previousAngle,angle));
            previousAngle=angle;
            for(int i=0;i<rivals.Length;i++)
            {
                float rate=asphalt ? (9.8f+i*.65f)*360f/lapLength : 41f+i*2.4f;
                rivalProgress[i]=Mathf.Min(1080f,rivalProgress[i]+rate*delta);
                PlaceRival(i);
            }
            if(progress>=1080f) {finish=Time.unscaledTime-started;speed=0f;}
        }

        bool OnAsphalt(Vector3 position)
        {
            var world=transform.TransformPoint(position+Vector3.up*.6f);
            return asphalt.Raycast(new Ray(world,Vector3.down),out _,1.6f);
        }

        float RouteAngle(Vector3 position)
        {
            float closest=float.PositiveInfinity,distance=0f;
            for(int i=0;i<racingLine.Length;i++)
            {
                Vector3 start=racingLine[i],segment=racingLine[(i+1)%racingLine.Length]-start;
                float t=Mathf.Clamp01(Vector3.Dot(position-start,segment)/Mathf.Max(.0001f,segment.sqrMagnitude));
                float error=(position-start-segment*t).sqrMagnitude;
                if(error>=closest) continue;
                closest=error;
                distance=Mathf.Lerp(racingDistances[i],racingDistances[i+1],t);
            }
            return distance*360f/lapLength;
        }

        void PlaceRival(int index)
        {
            if(asphalt)
            {
                float distance=Mathf.Repeat((rivalProgress[index]*lapLength/360f)+(index+1)*2.35f,lapLength);
                int i=0;
                while(racingDistances[i+1]<distance) i++;
                Vector3 start=racingLine[i],end=racingLine[(i+1)%racingLine.Length];
                var heading=Quaternion.LookRotation(end-start);
                var pointOnLine=Vector3.Lerp(start,end,Mathf.InverseLerp(racingDistances[i],racingDistances[i+1],distance));
                var lanePoint=pointOnLine+heading*Vector3.right*(index==0?-.58f:.58f);
                rivals[index].SetLocalPositionAndRotation(OnAsphalt(lanePoint)?lanePoint:pointOnLine,heading);
                return;
            }
            float angle=(rivalProgress[index]+4f+index*7f)*Mathf.Deg2Rad;
            float lane=index==0?.91f:1.095f;
            Vector3 point=new(Mathf.Cos(angle)*10.6f*lane,.04f,Mathf.Sin(angle)*6.25f*lane);
            Vector3 facing=new(-Mathf.Sin(angle)*10.6f,0,Mathf.Cos(angle)*6.25f);
            rivals[index].SetLocalPositionAndRotation(point,Quaternion.LookRotation(facing));
        }

        int RacePosition()
        {
            int rank=1;
            foreach(float rival in rivalProgress)
                if(rival>=1080f || rival>progress+2f) rank++;
            return rank;
        }

        void Begin()
        {
            view=player.PlayerCamera;
            if(!view) return;
            current=this;started=Time.unscaledTime;finish=progress=previousAngle=speed=0;
            Park();
            for(int i=0;i<rivals.Length;i++)
            {
                rivalProgress[i]=0;
                PlaceRival(i);
                rivals[i].gameObject.SetActive(true);
            }
            cameraLocalPosition=view.transform.localPosition;cameraLocalRotation=view.transform.localRotation;
            playerEnabled=player.enabled;player.enabled=false;
            var weapons=player.GetComponent<PlayerWeaponsManager>();
            weaponCamera=weapons&&weapons.WeaponCamera?weapons.WeaponCamera.gameObject:null;
            weaponVisible=weaponCamera&&weaponCamera.activeSelf;
            if(weaponVisible) weaponCamera.SetActive(false);
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void LateUpdate()
        {
            if(current!=this || !view || PhotoMode.IsActive) return;
            var point=kart.position-kart.forward*2.6f+Vector3.up*1.72f;
            view.transform.SetPositionAndRotation(point,Quaternion.LookRotation(kart.position+kart.forward*2f-point));
        }

        void Park()
        {
            if(asphalt)
            {
                kart.SetLocalPositionAndRotation(racingLine[0],Quaternion.LookRotation(racingLine[1]-racingLine[0]));
                return;
            }
            kart.SetLocalPositionAndRotation(new Vector3(10.6f,.04f,0),Quaternion.identity);
        }

        void End()
        {
            if(current!=this) return;
            current=null;
            Park();
            foreach(var rival in rivals) if(rival) rival.gameObject.SetActive(false);
            if(view) view.transform.SetLocalPositionAndRotation(cameraLocalPosition,cameraLocalRotation);
            if(weaponCamera) weaponCamera.SetActive(weaponVisible);
            if(player&&!player.IsDead) player.enabled=playerEnabled;
        }

        void OnDisable() => End();

        void OnGUI()
        {
            if(current==this)
            {
                string status=finish>0f ? $"Race complete · Position {RacePosition()} / 3 · {finish:0.00}s" :
                    $"Lap {Mathf.Clamp(1+(int)(progress/360f),1,3)} / 3 · Position {RacePosition()} / 3 · {Time.unscaledTime-started:0.0}s";
                GUI.Box(new Rect((Screen.width-495)*.5f,Screen.height-118f,495f,51f),
                    status+"\nWASD / left stick + triggers · Esc / B exit");
            }
            else if(!current && Nearby && !FieldTerminal.CapturesInput && !PhotoMode.IsActive)
                GUI.Box(new Rect((Screen.width-340f)*.5f,Screen.height-118f,340f,32f),"E / X · Start the three-lap kart race");
        }
    }
}
