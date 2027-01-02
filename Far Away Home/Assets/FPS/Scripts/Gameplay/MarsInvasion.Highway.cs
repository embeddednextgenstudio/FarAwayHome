using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform highwayBike;
        FAHMegaHighway highway;
        AudioSource turbine;
        Transform highwayPilot;
        Animator seatedRig;
        Transform seatHips;
        VehicleSeatPose pilotSeat;
        bool rideStarted;
        int contactIndex = -1, callStage;
        GUIStyle callText;

        void BeginHighwayRide()
        {
            highway = FindAnyObjectByType<FAHMegaHighway>();
            var bike = InvasionTransportAsset.LoadTandem();
            var activities = player.GetComponent<PlayerCompanionActivities>();
            var avatar = activities && activities.Avatar ? activities.Avatar : bike ? bike.MountedPlayerAvatar : null;
            if (!highway || !bike || !avatar || !bike.DriverSeat.Seat) return;

            highwayBike = InvasionTransportAsset.BuildTandemShell(bike,transform,"Maximus · XR-7 expressway ride");
            if (highway.SampleOpening(390f,out var start,out var heading))
                highwayBike.SetPositionAndRotation(start+Vector3.up*.65f,Quaternion.LookRotation(heading));
            pilotSeat = InvasionTransportAsset.CopySeat(bike,bike.DriverSeat,highwayBike);
            highwayPilot = CarrierSuiteConversation.StageMaximus(avatar,pilotSeat.Seat,
                pilotSeat.Seat.position,pilotSeat.Seat.rotation,"Maximus · seated",
                actor => FAHPlayerSpacesuit.Attach(actor,player));
        }

        bool SeatHighwayPilot()
        {
            if (!highwayPilot || !pilotSeat.Seat) return false;
            var rig = highwayPilot.GetComponentInChildren<Animator>();
            if (!rig || !rig.avatar || !rig.avatar.isValid || !rig.isHuman) return false;
            if (rig.enabled && !rig.isInitialized) return false;
            var skin = highwayPilot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh || !skin.enabled || skin.forceRenderingOff) return false;
            if (seatedRig != rig || !seatHips || rig.enabled)
            {
                if (!rig.hasTransformHierarchy) AnimatorUtility.DeoptimizeTransformHierarchy(rig.gameObject);
                if (!new MountedVehicleCrew().ApplyPose(rig,highwayPilot,pilotSeat,true)) return false;
                seatedRig = rig;
                seatHips = rig.GetBoneTransform(HumanBodyBones.Hips);
            }
            if (!seatHips) return false;
            highwayPilot.position += pilotSeat.Seat.position - seatHips.position;
            return true;
        }

        void StartHighwayRide()
        {
            rideStarted = true;
            highway.OpeningRider = highwayBike;

            // End the ride at the east exit if a clear approach exists for both characters.
            if (approachingMeridian && highway.SampleExit(out var exit) &&
                CityStreet.OpenPoint(exit,out var foot) &&
                CityStreet.OpenPoint(exit+Vector3.forward*3f,out var wing))
            {
                assaultOverlook=foot;
                assaultHeading=Quaternion.LookRotation(Vector3.right);
                MovePlayer(foot,assaultHeading);
                may.SetPositionAndRotation(wing,assaultHeading);
            }

            turbine = highwayBike.gameObject.AddComponent<AudioSource>();
            turbine.clip = HoverbikeEffects.MakeTurbine();
            turbine.spatialBlend = .6f;
            turbine.minDistance = 5f;
            turbine.maxDistance = 65f;
            turbine.loop = true;
            turbine.volume = .32f;
            turbine.Play();
        }

        void StageHighwayRide(float time)
        {
            if (!cinema) return;
            if (!highwayBike || !highway || !highway.SampleOpening(390f+time*31f,out var road,out var forward))
            {
                if (approachingMeridian)
                    cinema.transform.SetPositionAndRotation(assaultOverlook+Vector3.up*96f,
                        assaultHeading*Quaternion.Euler(22f,0f,0f));
                TickHighwayCall(time);
                return;
            }
            var side = Vector3.Cross(Vector3.up,forward).normalized;
            var up = Vector3.up;
            float steer = Mathf.Sin(time*1.6f)*.38f;
            var point = road + up*.65f + side*steer;
            highwayBike.SetPositionAndRotation(point,Quaternion.LookRotation(forward)*Quaternion.Euler(0,0,-steer*9f));
            if (!SeatHighwayPilot())
            {
                // Keep the aerial shot until the UMA build delivers a visible humanoid.
                if (turbine) turbine.mute = true;
                cinema.transform.SetPositionAndRotation(point+up*85f-side*34f,
                    Quaternion.LookRotation(forward*65f-up*66f+side*34f));
                cinema.fieldOfView = 52f;
                TickHighwayCall(time);
                return;
            }
            if (!rideStarted) StartHighwayRide();
            turbine.mute = false;
            turbine.pitch = 1.18f + .07f*Mathf.Sin(time*1.2f);
            turbine.volume = time>1f && time<15f ? .21f : .38f;

            // Establish the skyline, track the rider, then look down through the interchange.
            Vector3 eye, target;
            float lens;
            if (time<3.6f)
            {
                eye = point - forward*52f + up*78f + side*38f;
                target = point + forward*76f + up*18f;
                lens = 55f;
            }
            else if (time<7f)
            {
                eye = point + forward*3.1f - side*2.3f + up*1.3f;
                target = point + up*1.04f;
                lens = 49f;
            }
            else if (time<11f)
            {
                eye = point - forward*4.6f - side*1.55f + up*1.9f;
                target = point + forward*3f + up*1.15f;
                lens = 49f;
            }
            else if (time<14.5f)
            {
                eye = point + up*68f - forward*13f;
                target = point + forward*12f;
                lens = 62f;
            }
            else
            {
                eye = point - forward*6.2f + up*2.5f + side*1.6f;
                target = point + forward*12f + up*1.45f;
                lens = 65f;
            }
            if (time>=3.6f && Physics.Linecast(point+up,eye,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                eye = hit.point + (point+up-eye).normalized*.45f;
            cinema.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            cinema.fieldOfView = lens;
            TickHighwayCall(time);
        }

        void TickHighwayCall(float time)
        {
            if (time>=1f && callStage==0)
            {
                callStage=1;
                // The first name is isolated by a pause in Voss's existing radio take.
                var hail=Resources.Load<AudioClip>("InvasionDialogue/shadows_06");
                Speak("", "Dr. Voss", "Maximus!", recordedTake:hail);
                if (hail) dialogue.SetScheduledEndTime(AudioSettings.dspTime+1.12);
                subtitleUntil=storyCaptionUntil=Time.unscaledTime+1.35f;
            }
            if (time>=2.5f && callStage==1)
            {
                callStage=2;
                Speak("voss_meridian_alert","Dr. Voss","Earth ships are attacking Glass Meridian. The first pods are headed for the avenue.");
            }
            if (time>=7.4f && callStage==2)
            {
                callStage=3;
                Speak("voss_meridian_identification","Dr. Voss","I'm sending you their transponders. The commander's leading the first squad.");
            }
            if (time>=12.4f && callStage==3)
            {
                callStage=4;
                Speak("voss_meridian_exit","Dr. Voss","Take the east exit. Maxime's waiting for you. Get those people inside.");
            }
            if (time>=5f && time<14.5f && attackers!=null && attackers.Length>=3)
            {
                contactIndex = Mathf.Min(2,Mathf.FloorToInt((time-5f)/3.2f));
            }
            else contactIndex = -1;
        }

        void DrawHighwayComms(float time)
        {
            if (Event.current.type!=EventType.Repaint || time<1f || time>=17.5f) return;
            float h=Screen.height;
            float width=Mathf.Min(Screen.width*.38f,h*.48f);
            float left=Screen.width-width-h*.04f;
            float top=h*.14f;
            float unit=width/340f;
            var amber=new Color(1f,.68f,.32f);
            var pale=new Color(.78f,.94f,.87f);
            callText ??= new GUIStyle(GUI.skin.label) { fontStyle=FontStyle.Bold };
            void Label(string text,float x,float y,float size,Color color)
            {
                callText.normal.textColor=color;
                callText.fontSize=Mathf.Max(11,Mathf.RoundToInt(size*unit));
                GUI.Label(new Rect(left+x*unit,top+y*unit,width-x*unit,32f*unit),text,callText);
            }
            var prior=GUI.color;
            bool scan=contactIndex>=0 && time<14.5f && attackers[contactIndex].Body;
            VisorStroke(new Rect(left,top,width,(scan?178f:66f)*unit),new Color(.015f,.055f,.06f,.93f));
            VisorStroke(new Rect(left,top,width,2f*unit),amber);
            GUI.color=Color.white;
            Label("DR. VOSS     /     SECURE LINK",12,7,17,amber);
            Label("GLASS MERIDIAN   ·   ATTACK IN PROGRESS",12,34,13,pale);
            if (scan)
            {
                var contact=attackers[contactIndex];
                Label(contact.ContactId,15,80,29,amber);
                Label("ID VERIFIED",15,121,12,pale);
                Label("EARTH  /  ASSAULT FORCE",125,72,14,amber);
                Label(contact.Commander ? "FIELD COMMANDER" : "INFANTRY",125,102,15,pale);
                Label("FIRST WAVE   ·   AVENUE",125,132,13,pale);
            }
            GUI.color=prior;
        }

        void EndHighwayRide()
        {
            if (!highwayBike && callStage==0) return;
            if (highway) highway.OpeningRider=null;
            if (highwayBike)
            {
                highwayBike.gameObject.SetActive(false);
                Destroy(highwayBike.gameObject);
            }
            if (turbine && turbine.clip) Destroy(turbine.clip);
            highwayBike=null;
            highwayPilot=null;
            seatHips=null;
            seatedRig=null;
            turbine=null;
            rideStarted=false;
            contactIndex=-1;
            callStage=0;
            StopStoryDialogue();
            activeSubtitle=null;
        }
    }
}
