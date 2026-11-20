using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    public sealed class LeisureVenue : MonoBehaviour
    {
        public enum Kind { Billiards, Bowling, Tennis, Dinner, Cinema }
        public Kind Activity;
        public PlayerCharacterController Player;
        public GameObject Avatar;
        public VehicleSeatPose PlayerSeat, AllySeat;
        public Transform CameraPoint, Focus;
        public static bool IsActive { get; private set; }
        internal bool InUse => active;

        CinemaMovieScreen movie;
        void Awake()
        {
            if (Activity == Kind.Cinema)
            {
                movie = GetComponent<CinemaMovieScreen>();
                if (!movie) movie = gameObject.AddComponent<CinemaMovieScreen>();
                movie.Configure(this);
            }
        }

        VenueSports worldSport;
        readonly MountedVehicleCrew crew = new();
        readonly Vector2[] balls = new Vector2[10];
        readonly Vector2[] velocities = new Vector2[10];
        readonly bool[] pocketed = new bool[10];
        static readonly Vector2[] pockets =
        {
            new(-.98f,-.48f), new(0,-.48f), new(.98f,-.48f),
            new(-.98f,.48f), new(0,.48f), new(.98f,.48f)
        };
        Camera view;
        GameObject weaponView;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        bool weaponVisible, playerEnabled, active, allyTurn, rolling;
        float aim, force, start, progress, target, nextTurn;
        int playerScore, allyScore, round;
        Texture2D disc;

        bool Sports => (int)Activity <= (int)Kind.Tennis;
        bool Near => Player && Player.isActiveAndEnabled && (Player.transform.position-transform.position).sqrMagnitude < 10f;

        void Update()
        {
            var k=Keyboard.current;
            var g=Gamepad.current;
            if(!active)
            {
                if(IsActive || HomeArcade.IsActive || PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive || !Near ||
                    !Player.GetComponent<PlayerInputHandler>().CanProcessInput()) return;
                if((k!=null&&k.eKey.wasPressedThisFrame)||(g!=null&&g.buttonWest.wasPressedThisFrame)) Begin();
                return;
            }
            if(Player.IsDead || (k!=null&&k.escapeKey.wasPressedThisFrame) ||
                (g!=null&&g.buttonEast.wasPressedThisFrame)) { End();return; }
            if(PhotoMode.CapturesInput || !Sports || Time.timeScale<=0f) return;
            float dt=Mathf.Min(Time.deltaTime,.05f);
            float turn=k==null?0f:(k.dKey.isPressed?1f:0f)-(k.aKey.isPressed?1f:0f);
            float power=k==null?0f:(k.wKey.isPressed?1f:0f)-(k.sKey.isPressed?1f:0f);
            if(g!=null){turn+=g.leftStick.x.ReadValue();power+=g.leftStick.y.ReadValue();}
            bool shoot=(k!=null&&k.spaceKey.wasPressedThisFrame)||(g!=null&&g.buttonSouth.wasPressedThisFrame);
            if(!rolling&&!allyTurn)
            {
                aim=Activity==Kind.Billiards?Mathf.Repeat(aim+turn*dt*1.8f,2f*Mathf.PI):Mathf.Clamp(aim+turn*dt,-1f,1f);
                force=Mathf.Clamp01(force+power*dt*.8f);
            }
            if(worldSport)
            {worldSport.Tick(dt,shoot,turn,power);return;}
            switch(Activity)
            {
                case Kind.Billiards: TickBilliards(dt,shoot); break;
                case Kind.Bowling: TickBowling(dt,shoot); break;
                case Kind.Tennis: TickTennis(dt,shoot); break;
            }
        }

        void Begin()
        {
            if(IsActive||!Avatar||!CameraPoint||!Focus||!Player) return;
            view=Player.PlayerCamera;
            if(!view||!view.isActiveAndEnabled) return;
            active=IsActive=true;
            cameraPosition=view.transform.localPosition;
            cameraRotation=view.transform.localRotation;
            playerEnabled=Player.enabled;
            Player.enabled=false;
            var guns=Player.GetComponent<PlayerWeaponsManager>();
            weaponView=guns&&guns.WeaponCamera?guns.WeaponCamera.gameObject:null;
            weaponVisible=weaponView&&weaponView.activeSelf;
            if(weaponVisible)weaponView.SetActive(false);
            crew.Board(Avatar,PlayerSeat,AllySeat,Player.transform.position);
            GetComponentInParent<VenuePatrons>()?.BeginVisit();
            if((Activity==Kind.Bowling||Activity==Kind.Tennis) && TryGetComponent(out worldSport))
                worldSport.OpenSport(Activity,crew.Passenger,PlayerSeat.Seat,AllySeat.Seat);
            if (movie) movie.BeginScreening();
            start=Time.unscaledTime;
            aim=0f; force=.65f; target=.15f; progress=0f; round=1;
            playerScore=allyScore=0;
            allyTurn=rolling=false;
            if(Activity==Kind.Billiards)
            {
                balls[0]=new Vector2(-.56f,0f);
                int index=1;
                for(int row=0;row<3;row++)
                    for(int i=0;i<=row;i++) balls[index++]=new Vector2(.25f+.076f*row,(i-row*.5f)*.078f);
                for(int i=index;i<balls.Length;i++) pocketed[i]=true;
                for(int i=0;i<index;i++){pocketed[i]=false;velocities[i]=Vector2.zero;}
            }
        }

        void LateUpdate()
        {
            if(!active||PhotoMode.IsActive)return;
            crew.UpdateSeating();
            if(worldSport)worldSport.MoveRackets(crew.Driver,crew.Passenger?crew.Passenger.gameObject:null);
            view.transform.SetPositionAndRotation(CameraPoint.position,
                Quaternion.LookRotation((movie && movie.HasScreen ? movie.ScreenCenter : Focus.position)-CameraPoint.position,Vector3.up));
        }

        internal void End()
        {
            if(!active)return;
            IsActive=active=false;
            if(movie) movie.EndScreening();
            if(worldSport)worldSport.End();
            worldSport=null;
            if(Activity==Kind.Dinner&&Time.unscaledTime-start>=8f)
                Player.RecoverFromCompanionRest(2.5f,false);
            crew.Exit(transform,transform.position+transform.right*3f+transform.forward);
            if(view)view.transform.SetLocalPositionAndRotation(cameraPosition,cameraRotation);
            if(weaponVisible&&weaponView)weaponView.SetActive(true);
            if(Player)Player.enabled=playerEnabled;
        }
        void OnDisable()=>End();
        void OnDestroy(){if(disc)Destroy(disc);}

        void TickBilliards(float dt,bool shoot)
        {
            if(!rolling)
            {
                if(allyTurn&&Time.time>=nextTurn)
                {
                    int best=System.Array.FindIndex(pocketed,1,x=>!x);
                    if(best<0){BeginRack();return;}
                    var direction=(balls[best]-balls[0]).normalized;
                    velocities[0]=direction*1.6f;
                    rolling=true;
                }
                else if(!allyTurn&&shoot)
                {
                    velocities[0]=new Vector2(Mathf.Cos(aim),Mathf.Sin(aim))*(.65f+2.3f*force);
                    rolling=true;
                }
                return;
            }
            bool moving=false;
            for(int i=0;i<balls.Length;i++)
            {
                if(pocketed[i])continue;
                balls[i]+=velocities[i]*dt;
                velocities[i]=Vector2.MoveTowards(velocities[i],Vector2.zero,.8f*dt);
                foreach(var pocket in pockets)
                {
                    if((balls[i]-pocket).sqrMagnitude>.0052f)continue;
                    pocketed[i]=true;velocities[i]=Vector2.zero;
                    if(i>0){if(allyTurn)allyScore++;else playerScore++;}
                    break;
                }
                if(pocketed[i])continue;
                if(Mathf.Abs(balls[i].x)>.962f){balls[i].x=Mathf.Sign(balls[i].x)*.962f;velocities[i].x*=-.85f;}
                if(Mathf.Abs(balls[i].y)>.462f){balls[i].y=Mathf.Sign(balls[i].y)*.462f;velocities[i].y*=-.85f;}
                moving|=velocities[i].sqrMagnitude>.001f;
                for(int j=0;j<i;j++)
                {
                    if(pocketed[j])continue;
                    Vector2 delta=balls[i]-balls[j];
                    if(delta.sqrMagnitude>=.0058f||delta.sqrMagnitude<.000001f)continue;
                    Vector2 normal=delta.normalized;
                    float impulse=Vector2.Dot(velocities[j]-velocities[i],normal);
                    if(impulse>0f){velocities[i]+=normal*impulse*.95f;velocities[j]-=normal*impulse*.95f;}
                    Vector2 correction=normal*(.076f-delta.magnitude)*.5f;
                    balls[i]+=correction;balls[j]-=correction;
                }
            }
            if(moving)return;
            rolling=false;
            if(pocketed[0]){balls[0]=new Vector2(-.56f,0f);pocketed[0]=false;}
            if(System.Array.FindIndex(pocketed,1,x=>!x)<0){BeginRack();return;}
            NextTurn();
        }

        void BeginRack()
        {
            round++;
            balls[0]=new Vector2(-.56f,0f);
            int index=1;
            for(int row=0;row<3;row++)
                for(int i=0;i<=row;i++)balls[index++]=new Vector2(.25f+.076f*row,(i-row*.5f)*.078f);
            for(int i=0;i<index;i++){pocketed[i]=false;velocities[i]=Vector2.zero;}
            NextTurn();
        }

        void NextTurn(){allyTurn=crew.Passenger&&!allyTurn;nextTurn=Time.time+1.1f;}

        void TickBowling(float dt,bool shoot)
        {
            if(!rolling)
            {
                if(allyTurn&&Time.time>=nextTurn){aim=Random.Range(-.25f,.25f);force=.8f;shoot=true;}
                if(shoot){progress=0f;rolling=true;}
                return;
            }
            progress+=dt*Mathf.Lerp(.5f,1.7f,force);
            if(progress<1f)return;
            int pins=Mathf.Clamp(Mathf.RoundToInt(12f-10f*Mathf.Abs(aim)-9f*Mathf.Abs(force-.78f)),0,10);
            if(allyTurn)allyScore+=pins;else playerScore+=pins;
            if(allyTurn||!crew.Passenger)round++;
            rolling=false;
            NextTurn();
        }

        void TickTennis(float dt,bool shoot)
        {
            progress+=dt*(.56f+Mathf.Min(.45f,round*.015f));
            if(progress<.82f)return;
            if(shoot&&!allyTurn)
            {
                if(progress<1.13f&&Mathf.Abs(aim-target)<.34f){playerScore++;Serve();return;}
            }
            if(progress<1.13f)return;
            if(allyTurn)allyScore++;
            else playerScore=Mathf.Max(0,playerScore-1);
            Serve();
        }

        void Serve(){progress=0f;target=Random.Range(-.8f,.8f);round++;NextTurn();}

        void OnGUI()
        {
            if(PhotoMode.IsActive)return;
            if(!active)
            {
                if(!IsActive&&Near) GUI.Box(new Rect((Screen.width-360f)*.5f,Screen.height-118f,360f,30f),
                    "E / X · "+Activity);
                return;
            }
            if(worldSport){worldSport.Draw();return;}
            if(!Sports)
            {
                string caption=Activity==Kind.Dinner?"Dinner together · ESC / B to leave":
                    (movie ? movie.Caption : "Cinema · No film scheduled") + " · ESC / B to leave";
                GUI.Box(new Rect((Screen.width-390f)*.5f,Screen.height-95f,390f,34f),caption);
                return;
            }
            float width=Mathf.Min(Screen.width-32f,650f), height=width*.49f;
            Rect field=new Rect((Screen.width-width)*.5f,Mathf.Max(55f,Screen.height-height-114f),width,height);
            Draw(new Rect(field.x-10f,field.y-37f,field.width+20f,field.height+78f), new Color(.05f,.07f,.10f,.94f));
            GUI.Label(new Rect(field.x,field.y-30f,field.width,24f),
                $"{Activity}  ·  You {playerScore}    Ally {allyScore}    ·  {(allyTurn?"Ally's turn":"Your turn")}");
            Draw(field,Activity==Kind.Billiards?new Color(.08f,.29f,.21f):new Color(.24f,.22f,.31f));
            if(Activity==Kind.Billiards)
            {
                foreach(var pocket in pockets)Dot(field,pocket,18f,Color.black);
                for(int i=0;i<balls.Length;i++)
                    if(!pocketed[i])Dot(field,balls[i],20f,i==0?Color.white:i%2==0?new Color(.93f,.63f,.18f):new Color(.28f,.63f,.95f));
                if(!rolling&&!allyTurn)
                    for(int i=1;i<12;i++)Dot(field,balls[0]+new Vector2(Mathf.Cos(aim),Mathf.Sin(aim))*(i*.032f),3f,Color.white);
            }
            else if(Activity==Kind.Bowling)
            {
                for(int i=0;i<10;i++)Dot(field,new Vector2(.59f+(i%4)*.078f,(i/4-1)*.10f),12f,Color.white);
                Dot(field,new Vector2(Mathf.Lerp(-.84f,.78f,rolling?Mathf.Clamp01(progress):0f),aim*.40f),23f,new Color(.65f,.40f,.9f));
            }
            else
            {
                Draw(new Rect(field.center.x-1f,field.y,3f,field.height),Color.white);
                Dot(field,new Vector2(.78f,aim*.44f),21f,Color.cyan);
                Dot(field,new Vector2(Mathf.Lerp(-.87f,.91f,progress),target*.44f),10f,Color.yellow);
            }
            string hint=Activity==Kind.Tennis?"A/D or stick · Line up the racket   Space / A · Return   ESC / B · Leave":
                $"A/D or stick · Aim   W/S · Power {Mathf.RoundToInt(force*100f)}%   Space / A · Play   ESC / B · Leave";
            GUI.Label(new Rect(field.x,field.yMax+8f,field.width,26f),hint);
        }

        void Dot(Rect field,Vector2 position,float size,Color color)
        {
            if(!disc)
            {
                disc=new Texture2D(24,24,TextureFormat.RGBA32,false);
                for(int y=0;y<24;y++)for(int x=0;x<24;x++)disc.SetPixel(x,y,
                    new Color(1f,1f,1f,Mathf.Clamp01(11.5f-Vector2.Distance(new Vector2(x,y),new Vector2(11.5f,11.5f)))));
                disc.Apply();
            }
            Vector2 center=field.center+new Vector2(position.x*field.width*.5f,position.y*field.height);
            Color previous=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect(center.x-size*.5f,center.y-size*.5f,size,size),disc);
            GUI.color=previous;
        }

        static void Draw(Rect rect,Color color)
        {
            Color previous=GUI.color;GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=previous;
        }
    }
}
