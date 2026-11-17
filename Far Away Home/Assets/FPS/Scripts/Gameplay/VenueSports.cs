using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class VenueSports : MonoBehaviour
    {
        public Transform Playfield;
        public Material BallMaterial, PinMaterial, StripeMaterial;
        public float LaneLength=18.29f;
        public float CourtLength=23.77f;
        readonly List<GameObject> objects=new();
        readonly List<Rigidbody> pins=new();
        Rigidbody bowlingBall;
        Transform tennisBall, playerMarker, allyMarker;
        Vector3 playerHome, allyHome;
        bool returning;
        float swingUntil;
        readonly RacketPose playerRacket=new(), allyRacket=new();
        LeisureVenue.Kind kind;
        int playerScore, allyScore, frame;
        bool active, ally, theirTurn, launched;
        float timer, nextTurn, aim, power, tennisTarget, tennisStart;
        Vector3 tennisFrom, tennisTo;
        string feedback;

        internal void OpenSport(LeisureVenue.Kind sport,bool withAlly,Transform playerAnchor,Transform allyAnchor)
        {
            End();
            if(!Playfield)return;
            kind=sport;ally=withAlly;active=true;frame=1;playerScore=allyScore=0;theirTurn=false;
            playerMarker=playerAnchor;allyMarker=allyAnchor;
            if(playerMarker)playerHome=playerMarker.position;
            if(allyMarker)allyHome=allyMarker.position;
            returning=false;
            if(kind==LeisureVenue.Kind.Bowling)Rack();
            else
            {
                tennisBall=Piece("Tennis ball",PrimitiveType.Sphere,Vector3.zero,new Vector3(.14f,.14f,.14f),BallMaterial).transform;
                Destroy(tennisBall.GetComponent<Collider>());
                Serve();
            }
        }

        internal void Tick(float dt,bool shoot,float horizontal,float vertical)
        {
            if(!active)return;
            if(kind==LeisureVenue.Kind.Bowling) TickBowling(dt,shoot,horizontal,vertical);
            else TickTennis(dt,shoot,horizontal);
        }

        void Rack()
        {
            foreach(var pin in pins)if(pin)Destroy(pin.gameObject);
            pins.Clear();
            if(bowlingBall)Destroy(bowlingBall.gameObject);
            for(int row=0;row<4;row++)for(int i=0;i<=row;i++)
            {
                Vector3 center=new((i-row*.5f)*.295f,.197f,LaneLength*.5f-.75f+row*.27f);
                GameObject basePin=Piece("Bowling pin",PrimitiveType.Capsule,center,new Vector3(.13f,.19f,.13f),PinMaterial);
                Rigidbody body=basePin.AddComponent<Rigidbody>();
                body.mass=1.52f;body.centerOfMass=new Vector3(0f,-.055f,0f);
                body.angularDamping=.13f;
                pins.Add(body);
                if(StripeMaterial)
                {
                    var ring=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name="Pin neck stripe";ring.transform.SetParent(basePin.transform,false);
                    ring.transform.localPosition=new Vector3(0f,.31f,0f);
                    ring.transform.localScale=new Vector3(.91f,.047f,.91f);
                    ring.GetComponent<Renderer>().sharedMaterial=StripeMaterial;
                    Destroy(ring.GetComponent<Collider>());
                }
            }
            var sphere=Piece("Bowling ball",PrimitiveType.Sphere,new Vector3(0f,.123f,-LaneLength*.5f+.45f),
                Vector3.one*.221f,BallMaterial);
            bowlingBall=sphere.AddComponent<Rigidbody>();bowlingBall.isKinematic=true;
            bowlingBall.mass=6.3f;bowlingBall.interpolation=RigidbodyInterpolation.Interpolate;
            bowlingBall.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            bowlingBall.angularDamping=.06f;
            bowlingBall.maxAngularVelocity=115f;
            aim=0f;power=.66f;launched=false;timer=0f;nextTurn=Time.time+1.1f;
        }

        void TickBowling(float dt,bool shoot,float horizontal,float vertical)
        {
            if(!bowlingBall)return;
            if(!launched)
            {
                if(theirTurn&&Time.time>=nextTurn){aim=Random.Range(-.11f,.11f);power=.77f;shoot=true;}
                if(!theirTurn)
                {
                    aim=Mathf.Clamp(aim+horizontal*dt*.92f,-1f,1f);
                    power=Mathf.Clamp01(power+vertical*dt*.7f);
                }
                bowlingBall.transform.position=Playfield.TransformPoint(new Vector3(aim*.52f,.128f,-LaneLength*.5f+.45f));
                if(!shoot)return;
                LaunchBowlingBall();
                return;
            }
            timer+=dt;
            if(timer<5.4f && Playfield.InverseTransformPoint(bowlingBall.position).z<LaneLength*.5f+2.2f &&
                bowlingBall.position.y>Playfield.position.y-1.1f)return;
            int down=0;
            foreach(var pin in pins)if(pin&&Vector3.Dot(pin.transform.up,Playfield.up)<.71f)down++;
            if(theirTurn)allyScore+=down;else playerScore+=down;
            feedback=down==10?"Strike!":down+" pins down";
            if(theirTurn||!ally)frame++;
            theirTurn=ally&&!theirTurn;
            Rack();
        }

        void LaunchBowlingBall()
        {
            if(!active||launched||!bowlingBall)return;
            launched=true;timer=0f;
            bowlingBall.isKinematic=false;
            Quaternion turn=Quaternion.AngleAxis(aim*7f,Playfield.up);
            bowlingBall.linearVelocity=turn*Playfield.forward*Mathf.Lerp(3.4f,11.7f,power);
            bowlingBall.angularVelocity=turn*Playfield.right*(bowlingBall.linearVelocity.magnitude/.1105f);
            feedback="Ball rolling";
        }

        void Serve()
        {
            timer=0f;tennisStart=Time.time;
            tennisTarget=Random.Range(-2.75f,2.75f);
            float side=theirTurn?1f:-1f;
            tennisFrom=new Vector3(Random.Range(-1.8f,1.8f),1.6f,-side*(CourtLength*.5f-1.4f));
            tennisTo=new Vector3(tennisTarget,.54f,side*(CourtLength*.5f-.9f));
        }

        void TickTennis(float dt,bool shoot,float horizontal)
        {
            if(!tennisBall)return;
            if(returning)
            {
                float phase=Mathf.Clamp01((Time.time-tennisStart)/.86f);
                Vector3 flying=Vector3.Lerp(tennisFrom,tennisTo,phase);
                flying.y+=Mathf.Sin(phase*Mathf.PI)*2.65f;
                tennisBall.position=Playfield.TransformPoint(flying);
                if(phase>=1f){returning=false;theirTurn=ally&&!theirTurn;Serve();}
                return;
            }
            if(!theirTurn)aim=Mathf.Clamp(aim+horizontal*dt*1.75f,-1f,1f);
            else aim=tennisTarget/3.3f;
            if(playerMarker&&!theirTurn)playerMarker.position=playerHome+Playfield.right*(aim*3.3f+.82f);
            if(allyMarker&&theirTurn)allyMarker.position=allyHome+Playfield.right*(aim*3.3f-.86f);
            float duration=Mathf.Max(1.09f,2.18f-frame*.022f);
            timer+=dt;
            float t=Mathf.Clamp01((Time.time-tennisStart)/duration);
            float bounce=.72f;
            Vector3 point=Vector3.Lerp(tennisFrom,tennisTo,t);
            point.y=t<bounce?Mathf.Lerp(tennisFrom.y,.13f,t/bounce)+Mathf.Sin(Mathf.PI*t/bounce)*1.08f:
                .13f+Mathf.Sin((t-bounce)/(1f-bounce)*Mathf.PI*.56f)*.82f;
            tennisBall.position=Playfield.TransformPoint(point);
            if(theirTurn&&t>.89f)shoot=true;
            if(shoot&&t>=.80f&&Mathf.Abs(aim*3.3f-tennisTarget)<.86f)
            {
                if(theirTurn)allyScore++;else playerScore++;
                feedback="Clean return";
                frame++;returning=true;tennisStart=Time.time;
                tennisFrom=point;
                tennisTo=new Vector3(Random.Range(-2.2f,2.2f),.13f,-Mathf.Sign(tennisTo.z)*(CourtLength*.5f-2f));
                swingUntil=Time.time+.32f;
            }
            else if(t>=1f)
            {
                feedback="Missed return";
                frame++;theirTurn=ally&&!theirTurn;Serve();
            }
        }

        sealed class RacketPose
        {
            public Animator Animator;
            public CompanionRinseMotion.Limb Arm;
            public Transform Racket;
            public void Reset()
            {
                Arm?.Restore();
                if(Racket)Object.Destroy(Racket.gameObject);
                Animator=null;Arm=null;Racket=null;
            }
        }

        internal void MoveRackets(GameObject player,GameObject companion)
        {
            if(!active||kind!=LeisureVenue.Kind.Tennis)return;
            MoveRacket(player,playerRacket,!theirTurn);
            MoveRacket(companion,allyRacket,theirTurn);
        }

        void MoveRacket(GameObject actor,RacketPose pose,bool hitting)
        {
            if(!actor||!actor.TryGetComponent<Animator>(out var animator)||!animator.isHuman||!animator.avatar)return;
            if(pose.Animator!=animator||!pose.Racket)
            {
                pose.Reset();pose.Animator=animator;
                pose.Arm=new CompanionRinseMotion.Limb(animator,HumanBodyBones.RightUpperArm,
                    HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
                if(!pose.Arm.End.Bone)return;
                var handle=new GameObject("Tennis racket");
                pose.Racket=handle.transform;
                pose.Racket.SetParent(pose.Arm.End.Bone,false);
                AddRacketLine(pose.Racket,"Grip",new[]{new Vector3(0,-.045f,0),new Vector3(0,.20f,0)},.043f,PinMaterial);
                var ring=new Vector3[29];
                for(int i=0;i<ring.Length;i++)
                {
                    float angle=i*Mathf.PI*2f/(ring.Length-1);
                    ring[i]=new Vector3(.137f*Mathf.Cos(angle),.374f+.176f*Mathf.Sin(angle),0f);
                }
                AddRacketLine(pose.Racket,"Racket hoop",ring,.016f,PinMaterial);
                for(int i=-3;i<=3;i++)
                {
                    float x=i*.034f;
                    float span=.16f*Mathf.Sqrt(1f-x*x/(.137f*.137f));
                    AddRacketLine(pose.Racket,"String",new[]{new Vector3(x,.374f-span,0),new Vector3(x,.374f+span,0)},.005f,StripeMaterial);
                }
                for(int i=-3;i<=3;i++)
                {
                    float y=i*.043f;
                    float span=.127f*Mathf.Sqrt(1f-y*y/(.176f*.176f));
                    AddRacketLine(pose.Racket,"Cross string",new[]{new Vector3(-span,.374f+y,0),new Vector3(span,.374f+y,0)},.005f,StripeMaterial);
                }
            }
            if(!pose.Racket||!pose.Arm.End.Bone||!pose.Arm.Upper.Bone)return;
            pose.Arm.Restore();
            float swing=hitting?Mathf.Clamp01((swingUntil-Time.time)/.32f):0f;
            Vector3 shoulder=pose.Arm.Upper.Bone.position;
            Vector3 point=shoulder+actor.transform.right*Mathf.Lerp(.18f,.48f,swing)+
                actor.transform.forward*Mathf.Lerp(.33f,.46f,swing)-Vector3.up*Mathf.Lerp(.27f,.13f,swing);
            pose.Arm.Reach(point,-Vector3.up+actor.transform.right,true);
            pose.Racket.rotation=actor.transform.rotation*Quaternion.Euler(0f,-22f+84f*swing,23f-71f*swing);
        }

        static void AddRacketLine(Transform parent,string name,Vector3[] points,float thickness,Material material)
        {
            var node=new GameObject(name);
            node.transform.SetParent(parent,false);
            var line=node.AddComponent<LineRenderer>();
            line.useWorldSpace=false;line.positionCount=points.Length;line.SetPositions(points);
            line.startWidth=line.endWidth=thickness;
            if(material)line.sharedMaterial=material;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        GameObject Piece(string name,PrimitiveType shape,Vector3 position,Vector3 scale,Material material)
        {
            var item=GameObject.CreatePrimitive(shape);item.name=name;
            item.transform.SetParent(Playfield,false);item.transform.localPosition=position;item.transform.localScale=scale;
            if(material)item.GetComponent<Renderer>().sharedMaterial=material;
            objects.Add(item);return item;
        }

        internal void Draw()
        {
            if(!active)return;
            float width=Mathf.Min(760f,Screen.width-28f);
            var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Clamp(Screen.height/43,16,25),alignment=TextAnchor.MiddleCenter};
            string controls=kind==LeisureVenue.Kind.Bowling?
                $"Frame {frame}   Aim {aim:+0.00;-0.00;0.00}   Power {Mathf.RoundToInt(power*100)}% · A/D + W/S · Space / A to roll":
                $"Rally {frame}   Racket {aim*3.3f:+0.0;-0.0;0.0} m   Ball lane {tennisTarget:+0.0;-0.0;0.0} m · A/D then Space / A after the bounce";
            GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height-117f,width,74f),
                $"{kind}   You {playerScore}   Ally {allyScore}   ·   {(theirTurn?"Ally’s turn":"Your turn")}   {feedback}\n{controls}\nEsc / B · Leave",style);
        }

        internal void End()
        {
            active=false;launched=false;bowlingBall=null;tennisBall=null;pins.Clear();feedback=null;
            if(playerMarker)playerMarker.position=playerHome;
            if(allyMarker)allyMarker.position=allyHome;
            playerMarker=null;allyMarker=null;
            playerRacket.Reset();allyRacket.Reset();
            foreach(var item in objects)if(item)Destroy(item);
            objects.Clear();
        }
        void OnDisable()=>End();
    }
}
