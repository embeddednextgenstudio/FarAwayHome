using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Metres on a 105 x 68 pitch. Simulate independently of camera frame rate.
    internal sealed class MeridianMatch
    {
        static readonly Vector2[] Formation = {
            new(-49,0), new(-32,-23), new(-34,-8), new(-34,8), new(-32,23),
            new(-15,-22), new(-12,-7), new(-12,7), new(-15,22), new(-5,-9), new(-5,9)
        };
        internal readonly Vector2[] Pos = new Vector2[22], Velocity = new Vector2[22];
        internal readonly float[] Kick = new float[22];
        internal readonly int[] Goals = new int[2];
        internal Vector2 Ball { get; private set; }
        internal float Height { get; private set; }
        internal float Clock { get; private set; }
        internal string Event { get; private set; }
        internal int Owner { get; private set; }
        internal int StrikeSequence { get; private set; }
        internal Vector2 StrikePosition { get; private set; }
        internal float StrikeSpeed { get; private set; }
        internal int Striker { get; private set; }
        readonly System.Random random = new(1040);
        Vector2 flight;
        float hold, loose, vertical, pause, banner;
        int last, restart;
        bool half;

        internal MeridianMatch() => Kickoff(0);
        static int Direction(int i) => i < 11 ? 1 : -1;
        float Random(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());

        void Kickoff(int team)
        {
            for (int i=0;i<22;i++)
            {
                Pos[i]=Formation[i%11]*Direction(i);
                Velocity[i]=Vector2.zero;
            }
            Owner=team*11+9;
            Pos[Owner]=new Vector2(-.65f*Direction(Owner),0);
            Ball=flight=Vector2.zero;
            Height=vertical=hold=0;
        }

        void Stop(string message,int team,float duration)
        {
            Event=message;
            pause=duration;
            restart=team;
            Owner=-1;
        }

        internal void Step(float dt)
        {
            if (pause>0)
            {
                pause-=dt;
                if (pause<=0)
                {
                    if (Clock>=5400) { Goals[0]=Goals[1]=0; Clock=0; half=false; }
                    Kickoff(restart);
                    Event=null;
                }
                return;
            }
            Clock+=dt*18;
            if (!half && Clock>=2700) { half=true; Stop("HALF TIME",1,4); return; }
            if (Clock>=5400) { Stop("FULL TIME",0,7); return; }
            if ((banner-=dt)<=0) Event=null;
            for (int team=0;team<22;team+=11)
            {
                int press=Nearest(team);
                for (int i=team;i<team+11;i++)
                {
                    int d=Direction(i);
                    Vector2 aim=Formation[i%11]*d;
                    bool keeper=i==team;
                    float speed=7.6f;
                    if (i==Owner)
                    {
                        aim=new Vector2(d*51,0);
                        speed=keeper?1:6.8f;
                    }
                    else if (keeper)
                        aim=new Vector2(d*(-50+Mathf.Clamp((Ball.x*-d-32)*.22f,0,4)), Mathf.Clamp(Ball.y*.14f,-3,3));
                    else if (press==i && (Owner<0 || Direction(Owner)!=d))
                        aim=Ball+(Owner<0?flight*.14f:Velocity[Owner]*.2f);
                    else
                    {
                        bool attack=Owner>=0 && Direction(Owner)==d;
                        aim.x=d*Mathf.Clamp(aim.x*d+Ball.x*d*.64f+(attack?21:6),-46,46);
                        aim.y+=Ball.y*.22f;
                        if (!attack && i%11<=4) aim=Vector2.Lerp(aim,Ball,.19f);
                    }
                    for(int j=0;j<22;j++)
                    {
                        if (j==i || j==Owner) continue;
                        var gap=Pos[i]-Pos[j];
                        if (gap.sqrMagnitude<2.25f) aim+=gap.normalized*(1.5f-gap.magnitude);
                    }
                    Velocity[i]=Vector2.MoveTowards(Velocity[i],Vector2.ClampMagnitude((aim-Pos[i])*3,speed),dt*21);
                    Pos[i]+=Velocity[i]*dt;
                    Kick[i]=Mathf.Max(0,Kick[i]-dt);
                }
            }
            if (Owner>=0) Possession(dt);
            else Flight(dt);
        }

        int Nearest(int team)
        {
            int best=team+1;
            for(int i=team+2;i<team+11;i++)
                if ((Pos[i]-Ball).sqrMagnitude<(Pos[best]-Ball).sqrMagnitude) best=i;
            return best;
        }

        void Possession(float dt)
        {
            hold+=dt;
            int d=Direction(Owner);
            Ball=Pos[Owner]+new Vector2(d*(.54f+.14f*Mathf.Sin(hold*13)),0);
            int defender=Nearest(d==1?11:0);
            float pressure=Vector2.Distance(Pos[defender],Ball);
            if (hold>.32f && pressure<.88f)
            {
                Owner=defender;
                hold=0;
                return;
            }
            if (hold<.28f) return;
            if (Ball.x*d>28 && Mathf.Abs(Ball.y)<19)
            {
                Strike(new Vector2(53*d,Random(-4.1f,4.1f)),25,Random(4.5f,6.1f));
                return;
            }
            bool keeper=Owner%11==0;
            if (pressure>2.25f && hold<2.6f && !keeper) return;
            float best=float.MinValue;
            int target=-1, team=Owner/11*11;
            for (int i=team+1;i<team+11;i++)
            {
                float distance=Vector2.Distance(Pos[i],Ball);
                if (i==Owner || distance<5 || distance>38) continue;
                float space=9;
                for(int j=11-team;j<22-team;j++) space=Mathf.Min(space,Vector2.Distance(Pos[i],Pos[j]));
                float score=space+(Pos[i].x-Ball.x)*d*.65f-distance*.16f+Random(0,5);
                if (score>best) { best=score; target=i; }
            }
            if (target>=0 && (best>2 || keeper || pressure<2))
                Strike(Pos[target]+Velocity[target]*.48f,18,keeper?5:1.6f);
        }

        void Strike(Vector2 target,float speed,float lift)
        {
            StrikeSequence++;
            StrikePosition=Ball;
            StrikeSpeed=speed;
            Striker=Owner;
            flight=(target-Ball).normalized*speed;
            Kick[Owner]=.38f;
            last=Owner;
            Owner=-1;
            vertical=lift;
            loose=0;
        }

        void Flight(float dt)
        {
            loose+=dt;
            Ball+=flight*dt;
            flight=Vector2.MoveTowards(flight,Vector2.zero,3.8f*dt);
            vertical-=9.81f*dt;
            Height+=vertical*dt;
            if (Height<0) { Height=0; vertical*=-.32f; }
            if (Mathf.Abs(Ball.x)>52.5f)
            {
                int team=Ball.x>0?0:1;
                if (Mathf.Abs(Ball.y)<3.66f && Height<2.33f)
                {
                    Goals[team]++;
                    Stop(team==0?"GOAL   /   MERIDIAN":"GOAL   /   AURORA",1-team,3.5f);
                    return;
                }
                Owner=(1-team)*11;
                Event="GOAL KICK";
            }
            else if (Mathf.Abs(Ball.y)>34)
            {
                Owner=Nearest(last<11?11:0);
                Pos[Owner]=new Vector2(Ball.x,Mathf.Sign(Ball.y)*33.6f);
                Event="THROW IN";
            }
            else
            {
                for(int i=0;i<22;i++)
                {
                    bool keeper=i%11==0;
                    if ((i==last && loose<.4f) || Height>(keeper?2.25f:.85f)) continue;
                    if ((Pos[i]-Ball).sqrMagnitude>(keeper?1.45f:.85f)) continue;
                    Owner=i;
                    if (keeper) Event="SAVE";
                    break;
                }
            }
            if (Owner>=0) { banner=1.2f; hold=vertical=Height=0; flight=Vector2.zero; }
        }
    }
}
