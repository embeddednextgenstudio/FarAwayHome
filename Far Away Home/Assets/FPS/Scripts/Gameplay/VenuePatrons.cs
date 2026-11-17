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
                },default,transform.position);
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
            if(server)Destroy(server);
        }
        void OnDisable()=>Release();
    }
}
