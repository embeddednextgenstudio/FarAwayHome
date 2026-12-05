using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(300)]
    public sealed partial class HomeArcade : MonoBehaviour
    {
        public PlayerCharacterController Player;
        public GameObject Avatar;
        public Material ScreenMaterial;
        public Renderer Display;
        public Transform CameraPoint, LookPoint, Joystick;
        public VehicleSeatPose ControlsPose;
        public static bool IsActive { get; private set; }
        const int Width=192, Height=112;
        struct Entity { public Vector2 position; public float speed; }
        readonly List<Entity> shots=new(), enemies=new();
        readonly MountedVehicleCrew crew=new();
        Texture2D texture;
        Color32[] pixels;
        Camera view;
        GameObject weapons;
        AudioSource speaker;
        GUIStyle caption;
        AudioClip shotSound, hitSound, lifeSound;
        float oldFov, zoomBlend;
        bool zoomed;
        bool active, playerEnabled, weaponVisible;
        Vector3 oldPosition;
        Quaternion oldRotation, stickRest;
        float ship, steer, nextShot, nextEnemy, nextDraw;
        int score, lives;
        CompanionRinseMotion.Limb joystickArm;
        Animator mountedAnimator;
        bool Nearby => Player && Player.isActiveAndEnabled &&
            (Player.transform.position-transform.position).sqrMagnitude<7f &&
            (!neighbor || (Player.transform.position-transform.position).sqrMagnitude <=
                (Player.transform.position-neighbor.transform.position).sqrMagnitude);

        void Awake()
        {
            if(!Display||!ScreenMaterial)return;
            texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false)
            {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,name="Stellar Run arcade screen"};
            pixels=new Color32[Width*Height];
            Display.sharedMaterial=ScreenMaterial;
            var properties=new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap",texture);
            Display.SetPropertyBlock(properties);
            if(Joystick)stickRest=Joystick.localRotation;
            speaker=gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.spatialBlend=.72f;
            speaker.minDistance=1f;
            speaker.maxDistance=7f;
            shotSound=Tone("Arcade laser",.09f,810f,265f);
            hitSound=Tone("Arcade impact",.13f,235f,69f);
            lifeSound=Tone("Arcade life lost",.31f,460f,115f);
            ResetRound();
            Draw();
        }

        void Update()
        {
            var k=Keyboard.current;
            var pad=Gamepad.current;
            if(!active)
            {
                if(!Nearby||IsActive||PhotoMode.CapturesInput||LeisureVenue.IsActive||PlayerCompanionActivities.IsActive||
                    !Player.GetComponent<PlayerInputHandler>().CanProcessInput())return;
                if((k!=null&&k.eKey.wasPressedThisFrame)||(pad!=null&&pad.buttonWest.wasPressedThisFrame))Begin();
                return;
            }
            if(Player.IsDead||(k!=null&&k.escapeKey.wasPressedThisFrame)||
                (pad!=null&&pad.buttonEast.wasPressedThisFrame)){End();return;}
            if(PhotoMode.CapturesInput||Time.timeScale<=0f)return;
            if((k!=null&&k.zKey.wasPressedThisFrame)||(pad!=null&&pad.rightShoulder.wasPressedThisFrame))ToggleZoom();
            bool fire=(k!=null&&k.spaceKey.isPressed)||(pad!=null&&pad.buttonSouth.isPressed);
            steer=k!=null?(k.dKey.isPressed?1f:0f)-(k.aKey.isPressed?1f:0f):0f;
            if(pad!=null)steer=Mathf.Clamp(steer+pad.leftStick.x.ReadValue(),-1f,1f);
            bool switchGame = k?.tabKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true;
            if (!RacingCabinet && switchGame)
            {
                dimensionShift = !dimensionShift;
                ResetRound();
                Draw();
                return;
            }
            if (dimensionShift)
            {
                if (ShiftCleared && (k?.enterKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true))
                    BeginDimensionShift();
                TickDimensionShift();
            }
            else if (RacingCabinet)
            {
                bool accelerate = (k != null && (k.wKey.isPressed || k.upArrowKey.isPressed)) ||
                    (pad != null && pad.rightTrigger.ReadValue() > .2f);
                if (!RaceFinished) TickRace(Mathf.Min(.05f, Time.deltaTime), accelerate, fire);
                else if ((k != null && k.enterKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame)) ResetRound();
            }
            else if(lives>0)Tick(Mathf.Min(.05f,Time.deltaTime),fire);
            else if((k!=null&&k.enterKey.wasPressedThisFrame)||(pad!=null&&pad.startButton.wasPressedThisFrame))ResetRound();
            if(Time.time>=nextDraw){nextDraw=Time.time+.033f;Draw();}
        }

        void ToggleZoom() => zoomed=!zoomed;

        void Begin()
        {
            if(active||!texture||!Avatar||!Player||!CameraPoint||!LookPoint)return;
            view=Player.PlayerCamera;
            if(!view||!view.isActiveAndEnabled)return;
            active=IsActive=true;
            oldPosition=view.transform.localPosition;
            oldRotation=view.transform.localRotation;
            oldFov=view.fieldOfView;
            zoomed=false;zoomBlend=0f;
            playerEnabled=Player.enabled;Player.enabled=false;
            var manager=Player.GetComponent<PlayerWeaponsManager>();
            weapons=manager&&manager.WeaponCamera?manager.WeaponCamera.gameObject:null;
            weaponVisible=weapons&&weapons.activeSelf;
            if(weaponVisible)weapons.SetActive(false);
            crew.Board(Avatar,ControlsPose,default,Player.transform.position);
            ResetRound();
        }

        void LateUpdate()
        {
            if(!active||PhotoMode.IsActive)return;
            crew.UpdateSeating();
            if(Joystick)
            {
                Joystick.localRotation=stickRest*Quaternion.Euler(0f,0f,-16f*steer);
                if(crew.Driver && crew.Driver.TryGetComponent<Animator>(out var animator)&&animator.isHuman&&animator.avatar)
                {
                    if(mountedAnimator!=animator){mountedAnimator=animator;joystickArm=new CompanionRinseMotion.Limb(animator,
                        HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand);}
                    joystickArm.Restore();
                    joystickArm.Reach(Joystick.position+Joystick.up*.055f,-ControlsPose.Seat.up-ControlsPose.Seat.right,true);
                }
            }
            zoomBlend=Mathf.MoveTowards(zoomBlend,zoomed?1f:0f,Time.unscaledDeltaTime*4.5f);
            float blend=Mathf.SmoothStep(0f,1f,zoomBlend);
            Vector3 display=Display.bounds.center;
            Vector3 size=Display.transform.lossyScale;
            float framing=Mathf.Max(Mathf.Abs(size.y),Mathf.Abs(size.x)/Mathf.Max(.75f,view.aspect));
            float distance=framing*.56f/Mathf.Tan(19f*Mathf.Deg2Rad);
            Vector3 close=display-Display.transform.forward*distance;
            Vector3 eye=Vector3.Lerp(CameraPoint.position,close,blend);
            Vector3 target=Vector3.Lerp(LookPoint.position,display,blend);
            view.fieldOfView=Mathf.Lerp(oldFov,38f,blend);
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
        }

        internal void End()
        {
            if(!active)return;
            active=IsActive=false;
            crew.Exit(transform,transform.position);
            mountedAnimator=null;joystickArm=null;
            if(Joystick)Joystick.localRotation=stickRest;
            if(view){view.transform.SetLocalPositionAndRotation(oldPosition,oldRotation);view.fieldOfView=oldFov;}
            if(speaker)speaker.Stop();
            if(weaponVisible&&weapons)weapons.SetActive(true);
            if(Player)Player.enabled=playerEnabled;
            dimensionShift = false;
            ResetRound();
            Draw();
        }

        void ResetRound(){if(dimensionShift)BeginDimensionShift();ResetRace();ship=Width*.5f;score=0;lives=3;shots.Clear();enemies.Clear();nextEnemy=Time.time+.6f;nextShot=0f;steer=0f;}

        void Tick(float dt,bool fire)
        {
            ship=Mathf.Clamp(ship+steer*dt*106f,7f,Width-8f);
            if(fire&&Time.time>=nextShot)
            {
                nextShot=Time.time+.15f;
                if(speaker)speaker.PlayOneShot(shotSound,.32f);
                shots.Add(new Entity{position=new Vector2(ship,16f),speed=132f});
            }
            if(Time.time>=nextEnemy)
            {
                nextEnemy=Time.time+Mathf.Max(.21f,.76f-score*.007f);
                enemies.Add(new Entity{position=new Vector2(Random.Range(8,Width-8),Height+4f),speed=Random.Range(19f,33f)+score*.12f});
            }
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var enemy=enemies[i];enemy.position.y-=enemy.speed*dt;enemies[i]=enemy;
                if(enemy.position.y<6f || enemy.position.y<18f&&Mathf.Abs(enemy.position.x-ship)<8f)
                {enemies.RemoveAt(i);lives--;if(speaker)speaker.PlayOneShot(lifeSound,.52f);if(lives<=0)return;}
            }
            for(int i=shots.Count-1;i>=0;i--)
            {
                var beam=shots[i];beam.position.y+=beam.speed*dt;shots[i]=beam;
                if(beam.position.y>Height){shots.RemoveAt(i);continue;}
                for(int j=enemies.Count-1;j>=0;j--)
                    if((beam.position-enemies[j].position).sqrMagnitude<34f)
                    {enemies.RemoveAt(j);shots.RemoveAt(i);score++;if(speaker)speaker.PlayOneShot(hitSound,.46f);break;}
            }
        }

        void Draw()
        {
            if(!texture)return;
            if (dimensionShift)
            {
                DrawDimensionShift();
                texture.SetPixels32(pixels);
                texture.Apply(false);
                return;
            }
            if (RacingCabinet)
            {
                DrawRace();
                texture.SetPixels32(pixels);
                texture.Apply(false);
                return;
            }
            for(int y=0;y<Height;y++)
                for(int x=0;x<Width;x++)pixels[y*Width+x]=new Color32(4,8,(byte)(19+y/13),255);
            int scroll=active?(int)(Time.time*14f):0;
            for(int i=0;i<74;i++) Pixel((i*53+11)%Width,(i*37-scroll%Height+Height)%Height,
                i%3==0?new Color32(112,176,211,255):new Color32(48,81,129,255));
            if(active)
            {
                int x=Mathf.RoundToInt(ship);
                Fill(x-5,8,11,3,new Color32(42,164,227,255));Fill(x-2,8,5,8,new Color32(119,237,246,255));
                Fill(x-1,5,3,3,new Color32(255,163,51,255));
                foreach(var e in enemies)
                {
                    int ex=(int)e.position.x,ey=(int)e.position.y;
                    Fill(ex-5,ey-2,11,4,new Color32(201,52,104,255));Fill(ex-2,ey-4,5,8,new Color32(255,102,95,255));
                    Pixel(ex,ey,new Color32(255,209,118,255));
                }
                foreach(var s in shots)Fill((int)s.position.x,(int)s.position.y,2,5,new Color32(255,228,119,255));
                for(int i=0;i<lives;i++)Fill(6+i*8,104,5,4,new Color32(100,219,247,255));
                for(int i=0;i<Mathf.Min(score,100);i++)Pixel(Width-7-i,105,new Color32(252,187,109,255));
                if(lives<=0){Fill(47,48,98,17,new Color32(85,30,64,255));Fill(62,55,68,2,new Color32(255,109,123,255));}
            }
            else
            {
                Fill(34,49,124,14,new Color32(25,56,100,255));
                Fill(46,58,100,2,new Color32(112,227,252,255));
                Fill(58,53,76,2,new Color32(112,227,252,255));
            }
            texture.SetPixels32(pixels);texture.Apply(false);
        }

        void Fill(int x,int y,int w,int h,Color32 color)
        {for(int a=x;a<x+w;a++)for(int b=y;b<y+h;b++)Pixel(a,b,color);}
        void Pixel(int x,int y,Color32 color)
        {if((uint)x<Width&&(uint)y<Height)pixels[y*Width+x]=color;}

        void OnGUI()
        {
            if(PhotoMode.IsActive)return;
            if(!active&&!Nearby)return;
            string text=RacingCabinet ? RaceCaption() : !active ? "E / X · Play Stellar Run or Dimension Shift" :
                dimensionShift ? DimensionShiftCaption() : lives<=0 ? $"Game over · Score {score} · Enter / Start Replay · Tab / Y Dimension Shift · Esc / B Leave" :
                $"Stellar Run · Score {score} · A/D or Stick Move · Space / A Fire · Z / RB Zoom\nTab / Y Dimension Shift · Esc / B Leave";
            caption??=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,wordWrap=true};
            caption.fontSize=Mathf.Clamp(Screen.height/47,15,22);
            float width=Mathf.Min(790f,Screen.width-22f);
            GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height-126f,width,47f),text,caption);
        }

        void OnDisable()=>End();
        static AudioClip Tone(string name,float duration,float from,float to)
        {
            const int rate=22050;
            var samples=new float[Mathf.CeilToInt(duration*rate)];
            float phase=0f;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)samples.Length;
                phase+=Mathf.Lerp(from,to,t)*Mathf.PI*2f/rate;
                samples[i]=(Mathf.Sin(phase)*.75f+Mathf.Sin(phase*2.03f)*.19f) *
                    Mathf.Min(1f,t*45f)*(1f-t)*(1f-t);
            }
            var audio=AudioClip.Create(name,samples.Length,1,rate,false);
            audio.SetData(samples,0);
            return audio;
        }
        void OnDestroy()
        {
            if(texture)Destroy(texture);
            if(shotSound)Destroy(shotSound);
            if(hitSound)Destroy(hitSound);
            if(lifeSound)Destroy(lifeSound);
        }
    }
}
