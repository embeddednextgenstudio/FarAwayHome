using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    public sealed class CommunalPool : MonoBehaviour
    {
        static readonly List<CommunalPool> pools=new();
        public Vector2 WaterSize=new(40,22);
        public float Surface=2.95f;
        public float MinimumY=-.5f;
        public LakeWaves Waves;
        public float ViewDistance=65;
        public Transform InvitationPanel,ExitPoint;
        public AudioClip WaterSound;
        internal CarrierPoolWeaponRack WeaponRack;
        bool playerGearStored;
        WaterActivityWardrobe playerWardrobe;
        readonly List<PoolActorSwimmer> guests=new();
        PlayerCharacterController player;
        Camera view;
        bool prompt;
        UniversalAdditionalCameraData cameraData;
        bool requestedTextures,oldColor,oldDepth;
        float next;
        public float WaterY=>transform.TransformPoint(Vector3.up*Surface).y;
        public static CommunalPool SwimmingAt(Vector3 position)
        {
            foreach(var pool in pools)
            {
                if(!pool||!pool.isActiveAndEnabled)continue;
                var p=pool.transform.InverseTransformPoint(position);
                float level=pool.Waves?pool.transform.InverseTransformPoint(new Vector3(position.x,pool.Waves.HeightAt(position),position.z)).y:pool.Surface;
                if(Mathf.Abs(p.x)<pool.WaterSize.x*.5f-.20f&&
                   Mathf.Abs(p.z)<pool.WaterSize.y*.5f-.20f&&p.y<level-.65f&&p.y>pool.MinimumY)
                    return pool;
            }
            return null;
        }
        void OnEnable(){if(!pools.Contains(this))pools.Add(this);}
        void OnDisable()
        {
            pools.Remove(this);
            foreach(var guest in guests.ToArray())if(guest)guest.EndSwim();
            guests.Clear();
            RestorePlayerGear();
            RestoreCamera();
        }
        void Update()
        {
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(!player)return;
            if(!view)view=player.PlayerCamera;
            if (WeaponRack)
            {
                bool swimmingHere = player.IsSwimming && SwimmingAt(player.transform.position) == this;
                if (swimmingHere && !playerGearStored)
                {
                    var weapons = player.GetComponent<PlayerWeaponsManager>();
                    var weapon = weapons ? weapons.GetActiveWeapon() : null;
                    if (weapon) WeaponRack.Store(player.transform, weapon.WeaponRoot ? weapon.WeaponRoot : weapon.gameObject);
                    playerWardrobe = WaterActivityWardrobe.Acquire(player.transform, carrierPool: true);
                    playerGearStored = true;
                }
                else if (!swimmingHere && playerGearStored) RestorePlayerGear();
            }
            if(Time.unscaledTime>=next)
            {
                next=Time.unscaledTime+.5f;
                bool near=(view.transform.position-transform.position).sqrMagnitude<ViewDistance*ViewDistance;
                if(near&&!requestedTextures)
                {
                    cameraData=view.GetComponent<UniversalAdditionalCameraData>();
                    if(cameraData)
                    {
                        oldColor=cameraData.requiresColorTexture;oldDepth=cameraData.requiresDepthTexture;
                        cameraData.requiresColorTexture=true;cameraData.requiresDepthTexture=true;
                        requestedTextures=true;
                    }
                }
                else if(!near&&requestedTextures)RestoreCamera();
            }
            prompt=InvitationPanel&&Time.timeScale>0&&
                (view.transform.position-InvitationPanel.position).sqrMagnitude<13&&
                Physics.Raycast(view.transform.position,view.transform.forward,out var hit,3.2f,~0,QueryTriggerInteraction.Ignore)&&
                hit.transform==InvitationPanel;
            if(prompt&&(Keyboard.current?.eKey.wasPressedThisFrame==true||
                Gamepad.current?.buttonWest.wasPressedThisFrame==true)){ if(guests.Any(g=>g))ReturnCompanions();else InviteCompanions(); }
        }
        void RestorePlayerGear()
        {
            if (WeaponRack && player) WeaponRack.Retrieve(player.transform);
            playerWardrobe?.Dispose();
            playerWardrobe = null;
            playerGearStored = false;
        }
        void RestoreCamera()
        {
            if(cameraData&&requestedTextures)
            {cameraData.requiresColorTexture=oldColor;cameraData.requiresDepthTexture=oldDepth;}
            requestedTextures=false;
        }
        public int InviteCompanions()
        {
            guests.RemoveAll(guest => !guest);
            int count=0;
            foreach(var ally in CompanionBedSleep.ActiveResidents.ToArray())
            {
                if(!ally||ally.GetComponent<PoseAwareResident>()||ally.GetComponent<PoolActorSwimmer>()||ally.VehicleSeated||ally.IsSeparated)continue;
                if((ally.transform.position-(InvitationPanel?InvitationPanel.position:transform.position)).sqrMagnitude>80*80)continue;
                var swimmer=ally.gameObject.AddComponent<PoolActorSwimmer>();
                swimmer.Pool=this;swimmer.Phase=.47f+guests.Count*.70f;
                swimmer.BeginCompanion(ally);guests.Add(swimmer);count++;
            }
            return count;
        }
        public void ReturnCompanions()
        {
            foreach (var guest in guests)
                if (guest) guest.SwimToDeck();
        }
        public void Swim(PlayerCharacterController actor,CharacterController body,PlayerInputHandler input)
        {
            var direction=input.GetMoveInput();
            Vector3 movement=actor.PlayerCamera.transform.forward*direction.z+actor.PlayerCamera.transform.right*direction.x;
            float speed=input.GetSprintInputHeld()?3.1f:2.1f;
            var desired=movement*speed;
            float buoyancy=Mathf.Clamp(((Waves?Waves.HeightAt(actor.transform.position):WaterY)-1.38f-actor.transform.position.y)*2.5f,-1.2f,1.7f);
            bool dive=Keyboard.current?.leftCtrlKey.isPressed==true||Gamepad.current?.buttonEast.isPressed==true;
            desired.y+=input.GetJumpInputHeld()?2.1f:dive?-2.1f:buoyancy;
            actor.CharacterVelocity=Vector3.Lerp(actor.CharacterVelocity,desired,1-Mathf.Exp(-3.7f*Time.deltaTime));
            body.Move(actor.CharacterVelocity*Time.deltaTime);
        }
        void OnGUI()
        {
            if(!player)return;
            if(player.IsSwimming && SwimmingAt(player.transform.position) == this)
                GUI.Box(new Rect((Screen.width-390)*.5f,Screen.height*.81f,390,34),"Swim   ·   Space / A surface   ·   Ctrl / B dive");
            else if(prompt)
                GUI.Box(new Rect((Screen.width-360)*.5f,Screen.height*.73f,360,34),guests.Any(g=>g)?"E / X   Return companions to the deck":"E / X   Invite nearby companions to swim");
        }
    }
}
