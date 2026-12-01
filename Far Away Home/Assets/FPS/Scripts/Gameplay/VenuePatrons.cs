using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class VenuePatrons : MonoBehaviour
    {
        public GameObject[] Avatars;
        public Transform[] Seats;
        public Transform ServicePath;
        public AnimationClip Walk;
        public bool CampfireConversation;
        int conversation, turn;
        float nextLine, captionUntil;
        string caption;
        static readonly string[][] CampfireLines = {
            new[]{"I never thought I would sit beside a lake on Mars.","Neither did I. My family back on Earth still thinks I live in a pressure suit.","Send them a picture of this place.","Maybe tomorrow. Tonight I just want to enjoy the fire."},
            new[]{"Anyone else love the sound of rain on the lake?","Only when I am not walking home in it.","At least the fire is keeping us warm.","We should bring something hot to drink next time."},
            new[]{"How was your shift today?","Long. I spent half of it fixing a faulty air circulation unit.","Sounds like you earned a night off.","That is exactly why I came here."},
            new[]{"Do you ever miss Earth?","Sometimes. Mostly the little things, like trees outside my window.","I miss the ocean. This lake comes pretty close, though.","Give Mars a few more years. We are building something good here."},
            new[]{"The city looks beautiful from here at night.","Funny how different it feels when you are not rushing to work.","We should make this a regular thing.","Agreed. Same place next week?"},
            new[]{"I heard the pilots have been busy lately.","I hope they all get home safely.","Everyone deserves a quiet evening once in a while.","Here is to quiet evenings."}
        };
        void TickCampfire()
        {
            if(!CampfireConversation)return;
            var camera=Camera.main;
            if(!camera || (camera.transform.position-transform.position).sqrMagnitude>144f || patrons.Count<2)
            { caption=null; nextLine=Time.unscaledTime+3f; return; }
            if(Time.unscaledTime<nextLine)return;
            var lines=CampfireLines[conversation];
            var speaker=patrons[turn%patrons.Count];
            if(!speaker.Driver){nextLine=Time.unscaledTime+2f;return;}
            string line=lines[turn];
            caption="Guest "+(turn%patrons.Count+1)+": "+line;
            float duration=Mathf.Clamp(line.Length*.065f,3.2f,8f);
            captionUntil=Time.unscaledTime+duration;
            nextLine=captionUntil+1.2f;
            if(++turn>=lines.Length){turn=0;conversation=(conversation+1)%CampfireLines.Length;nextLine+=18f;}
        }
        void OnGUI()
        {
            if(!CampfireConversation || string.IsNullOrEmpty(caption) || Time.unscaledTime>=captionUntil || MarsInvasion.CapturesInput || PhotoMode.CapturesInput || DialogueCloseUp.IsActive)return;
            var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,wordWrap=true,fontSize=16};
            float width=Mathf.Min(Screen.width*.72f,780f);
            GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height*.78f,width,54f),caption,style);
        }
        readonly List<MountedVehicleCrew> patrons=new();
        GameObject server;
        float nextCheck;
        LeisureVenue venue;

        void Awake()=>venue=GetComponentInChildren<LeisureVenue>();

        internal void BeginVisit()
        {
            if(patrons.Count==0)Spawn();
        }

        void Update()
        {
            if (Time.unscaledTime>=nextCheck)
            {
                nextCheck=Time.unscaledTime+.8f;
                var camera=Camera.main;
                float distance=camera?(camera.transform.position-transform.position).sqrMagnitude:100000f;
                bool attending=venue&&venue.InUse;
                if ((attending||distance<36f*36f) && patrons.Count==0) Spawn();
                else if (!attending && distance>47f*47f && patrons.Count>0) Release();
            }
            foreach(var crew in patrons) crew.UpdateSeating();
            TickCampfire();
        }

        void Spawn()
        {
            if(Avatars==null || Avatars.Length==0 || Seats==null) return;
            for(int i=0;i<Seats.Length;i++)
            {
                if(!Seats[i])continue;
                var crew=new MountedVehicleCrew();
                crew.Board(Avatars[i%Avatars.Length],new VehicleSeatPose
                {
                    Seat=Seats[i],LeftHand=new Vector3(-.19f,.02f,.31f),RightHand=new Vector3(.16f,.03f,.31f),
                    LeftFoot=new Vector3(-.15f,-.55f,.36f),RightFoot=new Vector3(.15f,-.55f,.38f),Lean=5f
                },default,transform.position,playerDriver:false);
                patrons.Add(crew);
            }
            if(ServicePath && Walk && Walk.isHumanMotion)
            {
                server=Instantiate(Avatars[0],ServicePath);
                server.name="Restaurant server";
                var visitor=server.AddComponent<ParkVisitor>();
                visitor.Park=ServicePath;visitor.Motion=Walk;visitor.Speed=.58f;
                visitor.PathRadii=new Vector2(1.15f,.45f);
            }
        }

        void Release()
        {
            foreach(var crew in patrons)crew.Exit(transform,transform.position);
            patrons.Clear();
            caption=null;turn=0;nextLine=Time.unscaledTime+4f;
            if(server)Destroy(server);
        }
        void OnDisable()=>Release();
    }
}
