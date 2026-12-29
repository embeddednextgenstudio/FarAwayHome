using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsSandboard
    {
        [Header("Red Dunes · motion")]
        [SerializeField, Range(3f,15f)] float gravity = 9.81f;
        [SerializeField, Range(.01f,.25f)] float friction = .03f;
        [SerializeField, Range(.001f,.02f)] float airDrag = .0022f;
        [SerializeField, Range(2f,20f)] float edgeGrip = 8f;
        [SerializeField, Range(2f,10f)] float ollieSpeed = 5.3f;
        [SerializeField, Range(10f,25f)] float crashSpeed = 16f;
        [SerializeField, Range(0f,1f)] float sprayStrength = .8f;
        [Header("Camera and posture")]
        [SerializeField, Range(.05f,.5f)] float cameraLag = .16f;
        [SerializeField, Range(0,12)] float cameraBank = 5f;
        [SerializeField, Range(0,1)] float cameraShake = .45f;
        [SerializeField, Range(0,1)] float bodyLean = .65f;
        float edgeAngle, slip, tuckAmount, compression, flip, airTime, spinRate, flipRate;
        float shake, roll, pitch, launchPitch, grabTime, ollieCharge, driftTime;
        bool tucked, grabbing, drifting, release, crashing;
        Vector3 chase, chaseVelocity;
        Transform spine;
        Quaternion spineRest;

        void SetStance(bool crouch,bool grab,bool drift)
        {
            release = tucked && !crouch && grounded && ollieCharge>.08f;
            tucked = crouch;
            grabbing = !grounded && !grinding && grab;
            drifting = drift && grounded;
        }

        float Grade(float x,float z) => (Surface(x,z+.6f)-Surface(x,z-.6f))/1.2f;
        float CrossSlope(float x,float z) => (Surface(x+.6f,z)-Surface(x-.6f,z))/1.2f;

        void StepRide(float dt,float steer,float throttle,bool jump)
        {
            elapsed+=dt;
            float previous=progress;
            float previousX=across;
            float oldGround=Surface(across,progress);
            float slope=Grade(across,progress);
            float cross=CrossSlope(across,progress);
            float norm=Mathf.Sqrt(1+slope*slope+cross*cross);
            tuckAmount=Mathf.MoveTowards(tuckAmount,tucked ? 1f : 0f,dt*4f);
            compression=Mathf.MoveTowards(compression,0,dt*2.7f);
            shake=Mathf.MoveTowards(shake,0,dt*3f);
            if (tucked && grounded) ollieCharge=Mathf.Min(.6f,ollieCharge+dt);
            bool pop=release || jump;
            release=false;
            if (grounded || grinding)
            {
                float targetEdge=steer*(drifting ? 55f : 33f);
                edgeAngle=Mathf.MoveTowards(edgeAngle,targetEdge,dt*105f);
                slip=drifting ? 1f : Mathf.Clamp01(Mathf.Abs(edgeAngle)*.012f);
                float resistance=gravity*friction/norm*(1f+slip*1.6f);
                float drag=airDrag*speed*speed*(1f-.52f*tuckAmount);
                float brake=Mathf.Max(0,-throttle)*5f;
                // Holding forward keeps pumping the board up to a good pace.
                float push=throttle>0 && speed<24f ? 4f*throttle : 0;
                speed=Mathf.Clamp(speed+dt*(-gravity*slope/norm-resistance-drag-brake+push),0,34f);
                // Never stall on a climb: unless braking, keep enough speed to clear every rise.
                const float cruise=10f;
                if (brake<=0f && speed<cruise)
                    speed=Mathf.MoveTowards(speed,cruise,dt*(8f+gravity*Mathf.Max(0f,slope)));
                float turn=Mathf.Sin(edgeAngle*Mathf.Deg2Rad)*speed*.76f;
                float grip=drifting ? edgeGrip*.28f : edgeGrip;
                lateral+=dt*((turn-lateral)*grip-gravity*cross/norm);
                if (grinding)
                {
                    across=lateral=0;
                    height=.63f;
                    if (progress>=RailEnd || pop) grinding=false;
                }
                if (drifting && Mathf.Abs(lateral)>4f) driftTime+=dt;
                else if (driftTime>.6f) { Award("Drift",Mathf.RoundToInt(driftTime*110)); driftTime=0; }
                else driftTime=0;
                if (pop)
                {
                    TakeOff(speed*slope+lateral*cross+ollieSpeed*(1+.5f*ollieCharge));
                    ollieCharge=0;
                    PlayContact(landing,.27f,1.48f);
                }
                else if (!tucked) ollieCharge=0;
            }
            else
            {
                speed=Mathf.Max(0,speed-dt*airDrag*speed*speed);
                // Spin only while doing a trick, so ordinary steering can't twist the landing.
                spinRate=Mathf.MoveTowards(spinRate,grabbing ? steer*305f : 0f,dt*920f);
                if (!grabbing)
                {
                    trick=Mathf.MoveTowardsAngle(trick,Mathf.Round(trick/180f)*180f,dt*300f);
                    flip=Mathf.MoveTowardsAngle(flip,0f,dt*300f);
                }
                flipRate=Mathf.MoveTowards(flipRate,grabbing ? throttle*320f : 0,dt*1000f);
                trick+=spinRate*dt;
                flip+=flipRate*dt;
                if (grabbing) grabTime+=dt;
            }
            float distance=speed*dt/Mathf.Sqrt(1+slope*slope);
            progress=Mathf.Min(Length,progress+distance);
            across=Mathf.Clamp(across+lateral*dt,-15.5f,15.5f);
            if (Mathf.Abs(across)>=15.5f) lateral=0;
            float newGround=Surface(across,progress);
            if (grounded && !grinding && distance>.001f)
            {
                float launch=slope*distance/dt+cross*(across-previousX)/dt;
                float separation=oldGround+launch*dt-.5f*gravity*dt*dt-newGround;
                if (separation>.001f && launch>1.3f && speed>7f) TakeOff(launch);
            }
            if (!grounded && !grinding)
            {
                airTime+=dt;
                height+=vertical*dt-.5f*gravity*dt*dt+oldGround-newGround;
                vertical-=gravity*dt;
                if (progress>=RailStart && progress<RailEnd && Mathf.Abs(across)<.7f && vertical<0 && height<=.63f)
                {
                    grinding=true;
                    height=.63f;
                    trick=flip=0;
                    Award("Rail",125);
                }
                else if (height<=0)
                {
                    float impact=Mathf.Max(0,(newGround-oldGround)/dt-vertical);
                    Land(impact);
                    if (crashing) return;
                }
            }
            if (progress>previous) CheckRace(previous);
        }

        void TakeOff(float velocity)
        {
            vertical=velocity;
            launchPitch=pitch;
            grounded=grinding=false;
            airTime=grabTime=spinRate=flipRate=0f;
            trick=flip=0f;
        }

        void Land(float impact)
        {
            float yawError=Mathf.Abs(Mathf.DeltaAngle(trick,Mathf.Round(trick/180f)*180f));
            float flipError=Mathf.Abs(Mathf.DeltaAngle(flip,0));
            // Only landing on your head after a flip is a fall. Hard or crooked landings just cost speed.
            if (airTime>.4f && flipError>110f)
            {
                Crash();
                return;
            }
            int spins=Mathf.RoundToInt(Mathf.Abs(trick)/180f);
            int flips=Mathf.RoundToInt(Mathf.Abs(flip)/360f);
            bool perfect=impact<9f && yawError<23f && flipError<25f;
            int value=spins*125+flips*450+(grabTime>.15f ? 160 : 0);
            if (value>0) Award(perfect ? "Perfect landing" : "Landing",value+(perfect ? 125 : 0));
            speed*=Mathf.Clamp(1f-.004f*impact-.001f*(yawError+flipError),.75f,1f);
            compression=Mathf.Clamp01(impact/9f);
            shake=compression;
            landingImpact=impact;
            grounded=true;
            grabbing=false;
            height=vertical=trick=flip=airTime=0;
        }

        void PlaceBoard(float dt)
        {
            float groundPitch=-Mathf.Atan(Grade(across,progress))*Mathf.Rad2Deg;
            float groundRoll=Mathf.Atan(CrossSlope(across,progress))*Mathf.Rad2Deg;
            float blend=1f-Mathf.Exp(-dt*18f);
            pitch=Mathf.Lerp(pitch,grounded || grinding ? groundPitch : Mathf.Lerp(launchPitch,groundPitch,Mathf.Clamp01(airTime*1.6f)),blend);
            roll=Mathf.Lerp(roll,groundRoll-edgeAngle*.38f,blend);
            Quaternion facing=Heading(progress)*Quaternion.Euler(pitch,Mathf.Atan2(lateral,speed+1f)*Mathf.Rad2Deg,roll);
            if (!grounded && !grinding) facing*=Quaternion.Euler(flip,trick,0);
            float clearance=.049f+.18f*Mathf.Abs(Mathf.Sin(roll*Mathf.Deg2Rad));
            board.SetPositionAndRotation(Point(across,progress)+Vector3.up*(height+clearance),facing);
        }

        void AnimateRider()
        {
            if (!spine)
            {
                spine=rig.GetBoneTransform(HumanBodyBones.Spine);
                if (spine) spineRest=spine.localRotation;
            }
            if (!spine) return;
            spine.localRotation=spineRest;
            spine.rotation=Quaternion.AngleAxis(-edgeAngle*bodyLean,board.forward)*
                Quaternion.AngleAxis(12f*tuckAmount+compression*9f+(grabbing ? 31f : 0),rider.right)*spine.rotation;
        }

        void FitFeet(Transform left,Transform right)
        {
            for (int i=0;i<2;i++)
            {
                var foot=i==0 ? left : right;
                var thigh=legs[i];
                var shin=legs[i+2];
                if (!thigh || !shin) continue;
                Vector3 target=board.position+board.forward*(i==0 ? .36f : -.36f)+board.up*.095f;
                var to=target-thigh.position;
                float a=Vector3.Distance(thigh.position,shin.position);
                float b=Vector3.Distance(shin.position,foot.position);
                if (a<.01f || b<.01f || to.sqrMagnitude<.001f) continue;
                float length=Mathf.Clamp(to.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                float along=(a*a+length*length-b*b)/(2*length);
                Vector3 axis=to.normalized;
                Vector3 bend=Vector3.ProjectOnPlane(rider.forward,axis).normalized;
                Vector3 knee=thigh.position+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                thigh.rotation=Quaternion.FromToRotation(shin.position-thigh.position,knee-thigh.position)*thigh.rotation;
                shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,target-shin.position)*shin.rotation;
                foot.rotation=Quaternion.LookRotation(rider.forward,board.up);
            }
        }

        void FollowBoard(Vector3 focus,Vector3 forward,Vector3 desired)
        {
            float aerial=Mathf.SmoothStep(0,1,Mathf.Clamp01(height/3f));
            desired+=Heading(progress)*Vector3.right*(aerial*1.6f);
            if (chase==Vector3.zero || Vector3.Distance(chase,desired)>12f) chase=desired;
            chase=Vector3.SmoothDamp(chase,desired,ref chaseVelocity,cameraLag,55f,Time.deltaTime);
            var vibration=Mathf.Sin(elapsed*38f)*Mathf.Clamp01(speed/30f)*.018f;
            var impulse=shake*Mathf.Sin(elapsed*26f)*.085f;
            var position=chase+Vector3.up*((vibration+impulse)*cameraShake);
            var rotation=Quaternion.LookRotation(focus+forward*(2.7f-aerial*2f)-position);
            view.transform.SetPositionAndRotation(position,rotation*Quaternion.Euler(0,0,-edgeAngle/40f*cameraBank));
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,64f+speed*.55f,1-Mathf.Exp(-6*Time.deltaTime));
        }
    }
}
