using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianStadium
    {
        readonly MeridianMatch match=new();
        readonly Transform[] squad=new Transform[22], left=new Transform[22], right=new Transform[22];
        readonly ActivityClipPlayback[] animations=new ActivityClipPlayback[22];
        // Ten occupied seats scattered among all four stands.
        static readonly (int Side, int Row, int Seat)[] FanSeats = {
            (0,7,-8), (0,7,9), (0,4,27),
            (1,3,-14), (1,8,19),
            (2,2,-23), (2,6,5), (2,10,26),
            (3,4,-17), (3,8,13)
        };
        readonly ResortHumanMotion[] fans=new ResortHumanMotion[FanSeats.Length];
        readonly AudioSource[] playerAudio = new AudioSource[22];
        readonly bool[] leftGrounded = new bool[22], rightGrounded = new bool[22];
        readonly float[] nextFootstep = new float[22];
        readonly AudioSource[] crowdAudio = new AudioSource[4];
        AudioClip crowdLoop, cheer, whistle;
        AudioClip[] kicks, footsteps, efforts;
        AudioSource pitchAudio, ballAudio;
        int lastStrikeSequence;
        readonly System.Collections.Generic.Dictionary<AudioSource, float> outsideAmbience = new();
        float nextAmbienceCheck;
        string lastMatchEvent;
        bool audioReady;
        float elapsed, animationTime;

        AudioSource SpatialSource(Transform parent, float min, float max)
        {
            var source = parent.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = min;
            source.maxDistance = max;
            source.dopplerLevel = 0;
            source.outputAudioMixerGroup = FAHRealisticSound.OutputGroup;
            return source;
        }

        static AudioClip Sound(string name) => Resources.Load<AudioClip>("StadiumAudio/" + name);

        static AudioClip[] Variations(string prefix, int count)
        {
            var sounds = new AudioClip[count];
            for (int i = 0; i < count; i++) sounds[i] = Sound(prefix + i);
            return sounds;
        }

        void PrepareAudio()
        {
            if (audioReady) return;
            audioReady = true;
            crowdLoop = Sound("CrowdLoop");
            cheer = Sound("CrowdCheer");
            whistle = Sound("Whistle");
            kicks = Variations("Kick", 3);
            footsteps = Variations("Foot", 3);
            efforts = Variations("Effort", 5);
            for (int i = 0; i < crowdAudio.Length; i++)
            {
                var point = Quaternion.Euler(0, i * 90, 0) * new Vector3(0, 7, 42);
                var source = crowdAudio[i] = SpatialSource(Node("Crowd ambience", point), 14, 105);
                source.loop = true;
                source.clip = crowdLoop;
                source.volume = .035f;
                source.pitch = .97f + i * .02f;
            }
            pitchAudio = SpatialSource(Node("Referee and match audio", Vector3.up), 12, 115);
            ballAudio = SpatialSource(Node("Ball contact audio", Vector3.up), 5, 65);
        }

        // The global wind bed is mixed in 2D. Keep a little of it in the open
        // stadium, then return it to its original level as the listener leaves.
        void UpdateOutsideAmbience(Vector3 listener)
        {
            Vector3 local = transform.InverseTransformPoint(listener);
            bool inside = Mathf.Abs(local.x) < 80 && Mathf.Abs(local.z) < 61 &&
                local.y > -1 && local.y < 24;
            if (inside && Time.unscaledTime >= nextAmbienceCheck)
            {
                nextAmbienceCheck = Time.unscaledTime + 2;
                foreach (var source in FindObjectsByType<AudioSource>())
                {
                    if (!source.clip || source.clip.name != "Wind Ambience" ||
                        outsideAmbience.ContainsKey(source)) continue;
                    outsideAmbience.Add(source, source.volume);
                }
            }
            foreach (var entry in outsideAmbience)
            {
                if (!entry.Key) continue;
                entry.Key.volume = Mathf.MoveTowards(entry.Key.volume,
                    entry.Value * (inside ? .15f : 1f), Time.unscaledDeltaTime * 2f);
            }
            if (!inside)
            {
                bool restored = true;
                foreach (var entry in outsideAmbience)
                    if (entry.Key && !Mathf.Approximately(entry.Key.volume, entry.Value)) restored = false;
                if (restored) outsideAmbience.Clear();
            }
        }

        void RestoreOutsideAmbience()
        {
            foreach (var entry in outsideAmbience)
                if (entry.Key) entry.Key.volume = entry.Value;
            outsideAmbience.Clear();
        }

        void StopCrowd()
        {
            foreach (var source in crowdAudio) if (source && source.isPlaying) source.Stop();
        }

        static void PlaySound(AudioSource source, AudioClip clip, float volume)
        {
            if (source && clip) source.PlayOneShot(clip, volume);
        }

        static AudioClip Variation(AudioClip[] sounds) => sounds[Random.Range(0, sounds.Length)];

        void MatchSounds()
        {
            PrepareAudio();
            foreach (var source in crowdAudio)
            {
                if (!source || !source.clip || source.isPlaying) continue;
                source.time = Random.Range(0f, source.clip.length);
                source.Play();
            }
            string current = match.Event;
            if (current != lastMatchEvent && current != null)
            {
                pitchAudio.transform.localPosition = PitchPoint(match.Ball) + Vector3.up;
                if (current.StartsWith("GOAL   /") || current == "SAVE")
                    foreach (var source in crowdAudio)
                        PlaySound(source, cheer, current.StartsWith("GOAL   /") ? .45f : .16f);
                if (current != "SAVE") PlaySound(pitchAudio, whistle, .58f);
            }
            lastMatchEvent = current;
        }
        int spawned;
        GameObject athlete;
        Material homeKit, awayKit, keeperKit;
        CityLocomotionProfile clips;

        string Score()
        {
            int clock=Mathf.Min((int)match.Clock,5400);
            return $"{CityName}   {match.Goals[0]}  –  {match.Goals[1]}   AURORA     {clock/60:00}:{clock%60:00}";
        }

        static Vector3 PitchPoint(Vector2 p)=>new(p.x,0,p.y);

        void Spawn(int i)
        {
            if (!athlete) athlete=Resources.Load<GameObject>("CommunityCharacters/Joy");
            if (!clips) clips=Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (!athlete || !clips) return;
            if (!homeKit)
            {
                homeKit=Finish("Meridian football kit",new Color(.025f,.52f,.76f));
                awayKit=Finish("Aurora football kit",new Color(.74f,.065f,.045f));
                keeperKit=Finish("Goalkeeper kit",new Color(.87f,.62f,.07f));
            }
            var t=squad[i]=Node((i<11?CityName:"Aurora")+"  /  "+(i%11+1),PitchPoint(match.Pos[i]));
            var visual=Instantiate(athlete,t,false);
            ResortHumanMotion.PrepareVisual(visual);
            var animator=visual.GetComponentInChildren<Animator>(true);
            ResortHumanMotion.FitStandingRig(animator,visual.transform);
            left[i]=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            right[i]=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            foreach(var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name=="top2") r.sharedMaterial=i%11==0?keeperKit:i<11?homeKit:awayKit;
                if (r.name=="bot") r.sharedMaterial=i<11?navy:white;
                if (r.name=="shoes") r.sharedMaterial=i%2==0?white:navy;
                if (r.name=="_hair1") r.sharedMaterial=(i%3) switch {0=>steel,1=>navy,_=>r.sharedMaterial};
            }
            playerAudio[i]=SpatialSource(t,1.5f,14);
            animations[i]=new ActivityClipPlayback(animator,clips.Idle,clips.Run,clips.Kick);
        }

        void Fan(int i)
        {
            var choice=FanSeats[i];
            Quaternion facing=Quaternion.Euler(0,choice.Side*90f,0);
            float edge=choice.Side%2==0?39f:59f;
            Vector3 position=facing*new Vector3(choice.Seat,1+.88f*choice.Row+.45f,-edge-1.11f*choice.Row);
            var prefab=Resources.Load<GameObject>("CommunityCharacters/"+((i%3) switch {0=>"Joy",1=>"Molly",_=>"Lili"}));
            if (!prefab) return;
            var anchor=Node("Supporter "+(i+1),position);
            anchor.localRotation=facing;
            var visual=Instantiate(prefab,anchor,false);
            ResortHumanMotion.PrepareVisual(visual);
            var motion=visual.AddComponent<ResortHumanMotion>();
            motion.NormalizeHeight=motion.Seated=motion.Spectating=true;
            motion.Exercise=false;
            motion.Phase=i*.71f;
            fans[i]=motion;
        }

        void PlayMatch()
        {
            if (Time.deltaTime<=0) { StopCrowd(); return; }
            PrepareAudio();
            // Spread avatar setup across frames as the player approaches the stadium.
            if (spawned<22) Spawn(spawned++);
            else if (spawned<22+fans.Length) Fan(spawned++-22);
            if (spawned>=22)
            {
                elapsed+=Mathf.Min(.2f,Time.deltaTime);
                while (elapsed>=1f/60)
                {
                    match.Step(1f/60);
                    if (lastStrikeSequence != match.StrikeSequence)
                    {
                        lastStrikeSequence = match.StrikeSequence;
                        ballAudio.transform.localPosition = PitchPoint(match.StrikePosition) + Vector3.up * .12f;
                        float strength = Mathf.InverseLerp(18f, 25f, match.StrikeSpeed);
                        PlaySound(ballAudio, Variation(kicks), Mathf.Lerp(.55f, .9f, strength));
                        if (strength > .8f && playerAudio[match.Striker])
                            PlaySound(playerAudio[match.Striker], Variation(efforts), .22f);
                    }
                    elapsed-=1f/60;
                }
            }
            MatchSounds();
            var point=PitchPoint(match.Ball)+Vector3.up*(match.Height+.126f);
            var roll=point-ball.localPosition;
            ball.Rotate(Vector3.Cross(Vector3.up,roll),roll.magnitude*510,Space.World);
            ball.localPosition=point;
            animationTime+=Time.deltaTime;
            for(int i=0;i<22;i++)
            {
                var t=squad[i];
                if (!t) continue;
                t.localPosition=PitchPoint(match.Pos[i]);
                var velocity=match.Velocity[i];
                Vector3 facing=PitchPoint(velocity.sqrMagnitude>1?velocity:match.Ball-match.Pos[i]);
                if (facing.sqrMagnitude>.001f)
                    t.localRotation=Quaternion.RotateTowards(t.localRotation,Quaternion.LookRotation(facing),540*Time.deltaTime);
                if (match.Kick[i]>0) animations[i].Sample(2,(.38f-match.Kick[i])*1.9f,loop:false);
                else animations[i].Sample(0,animationTime+i*.233f,1,Mathf.Clamp01(velocity.magnitude/5));
                float floor=Mathf.Min(left[i].position.y,right[i].position.y);
                bool leftContact = left[i].position.y <= floor + .035f;
                bool rightContact = right[i].position.y <= floor + .035f;
                // Footfalls follow changes in planted foot, and only carry a few
                // metres across the turf. Spectators hear ball strikes and crowd.
                if (velocity.sqrMagnitude > 4 && match.Kick[i] <= 0 &&
                    ((leftContact && !leftGrounded[i]) || (rightContact && !rightGrounded[i])) &&
                    Time.time >= nextFootstep[i] && (player.transform.position-t.position).sqrMagnitude < 12*12)
                {
                    nextFootstep[i] = Time.time + .22f;
                    PlaySound(playerAudio[i], Variation(footsteps), .18f);
                }
                leftGrounded[i] = leftContact;
                rightGrounded[i] = rightContact;
                t.position+=Vector3.up*(transform.position.y+.09f-floor);
            }
            bool goal=match.Event!=null && match.Event.StartsWith("GOAL   /");
            foreach (var fan in fans)
                if (fan) fan.SpectatorCheering=goal;
            board.text=Score()+"\n<size=60%>"+(match.Event?.Replace("MERIDIAN",CityName)??"WOMEN'S PREMIER LEAGUE")+"</size>";
        }
    }
}
