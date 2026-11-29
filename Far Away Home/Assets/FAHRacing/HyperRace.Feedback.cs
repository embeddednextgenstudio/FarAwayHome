using UnityEngine;
using UnityEngine.InputSystem;
using FarAwayHome.Gameplay;

namespace FAH.Racing
{
    public sealed partial class HyperRace
    {
        AudioSource raceMotor;
        bool cameraReady;
        float lastWallImpact;

        void StartRaceAudio()
        {
            var donor = FindAnyObjectByType<FAHPhoenixGTController>();
            if (!donor || !donor.EngineAudio || !donor.EngineAudio.clip || !vehicles) return;
            raceMotor = vehicles.AddComponent<AudioSource>();
            raceMotor.clip = donor.EngineAudio.clip;
            raceMotor.loop = true;
            raceMotor.spatialBlend = 0f;
            raceMotor.volume = .21f;
            raceMotor.pitch = .75f;
            raceMotor.Play();
        }

        void StepPlayerRace(Racer pilot, Circuit track, Keyboard keys, Gamepad pad, float dt)
        {
            float throttle = keys?.wKey.isPressed == true ? 1f : 0f;
            float steering = (keys?.dKey.isPressed == true ? 1f : 0f) - (keys?.aKey.isPressed == true ? 1f : 0f);
            bool braking = keys?.spaceKey.isPressed == true || keys?.sKey.isPressed == true;
            bool boost = keys?.leftShiftKey.isPressed == true || keys?.rightShiftKey.isPressed == true;
            if (pad != null)
            {
                throttle = Mathf.Max(throttle, pad.rightTrigger.ReadValue());
                steering = Mathf.Clamp(steering + pad.leftStick.x.ReadValue(), -1f, 1f);
                braking |= pad.leftTrigger.ReadValue() > .25f;
                boost |= pad.rightShoulder.isPressed;
            }
            pilot.boosting = boost && throttle > .25f && !braking && pilot.energy > .03f;
            pilot.energy = Mathf.Clamp01(pilot.energy + (pilot.boosting ? -.32f : .068f) * dt);
            Vector3 before = track.p[Segment(track, pilot.distance + 3f)];
            Vector3 middle = track.p[Segment(track, pilot.distance + 14f)];
            Vector3 after = track.p[Segment(track, pilot.distance + 28f)];
            float curve = Vector3.SignedAngle(middle - before, after - middle, Vector3.up) / 38f;
            pilot.lane += (steering * (10f + pilot.speed * .04f) - curve * pilot.speed * .068f) * dt;
            bool scraped = Mathf.Abs(pilot.lane) > 7.6f;
            pilot.lane = Mathf.Clamp(pilot.lane, -7.6f, 7.6f);
            pilot.bank = Mathf.MoveTowards(pilot.bank, -steering * 17f, dt * 85f);
            float target = braking ? 0f : throttle * (pilot.boosting ? 116f : 86f);
            if (scraped)
            {
                target = Mathf.Min(target, 49f);
                if (Time.time > lastWallImpact + .30f)
                {
                    pilot.energy = Mathf.Max(0f, pilot.energy - .048f);
                    lastWallImpact = Time.time;
                }
            }
            pilot.speed = Mathf.MoveTowards(pilot.speed, target, dt * (braking || scraped ? 48f : throttle > 0f ? 31f : 17f));
            foreach (var rival in racers)
            {
                if (rival == pilot || rival.finish >= 0 || Mathf.Abs(rival.distance - pilot.distance) > 4.4f ||
                    Mathf.Abs(rival.lane - pilot.lane) > 2.4f) continue;
                pilot.speed = Mathf.MoveTowards(pilot.speed, rival.speed * .87f, dt * 35f);
                pilot.lane = Mathf.Clamp(pilot.lane + (pilot.lane >= rival.lane ? 1f : -1f) * dt * 2.8f, -7.6f, 7.6f);
            }
        }

        static void StepRival(Racer rival, int index, float dt)
        {
            float targetLane = (index - 1.5f) * 4f + Mathf.Sin(Time.time * .6f + index) * 1.4f;
            rival.bank = Mathf.MoveTowards(rival.bank, -Mathf.Clamp(targetLane - rival.lane, -1f, 1f) * 12f, 54f * dt);
            rival.lane = Mathf.MoveTowards(rival.lane, targetLane, dt * 2.7f);
            float targetSpeed = 67f + index * 3.7f + Mathf.Sin(Time.time * .92f + index * 1.72f) * 7.5f;
            rival.speed = Mathf.MoveTowards(rival.speed, targetSpeed, dt * 28f);
        }

        void RecordSplit(Racer pilot)
        {
            float elapsed = Mathf.Max(0f, Time.time - startTime);
            pilot.lastSplit = elapsed - pilot.splitAt;
            pilot.splitAt = elapsed;
            pilot.bestSplit = pilot.bestSplit <= 0f ? pilot.lastSplit : Mathf.Min(pilot.bestSplit, pilot.lastSplit);
            pilot.energy = Mathf.Min(1f, pilot.energy + .32f);
        }

        void UpdateRaceCamera(Racer pilot)
        {
            Transform craft = pilot.craft;
            Vector3 travel = craft.forward;
            float speedRatio = Mathf.Clamp01(pilot.speed / 116f);
            UpdateCockpit(pilot);
            if (raceMotor) { raceMotor.pitch=.68f+speedRatio*1.16f; raceMotor.volume=.14f+speedRatio*.22f; }
            if(cockpit)
            {
                raceCamera.transform.SetPositionAndRotation(craft.TransformPoint(new Vector3(0,1.65f,.7f)),craft.rotation);
                raceCamera.fieldOfView=78f+speedRatio*12f+(pilot.boosting?5f:0f);
                return;
            }
            Vector3 focus = craft.position + travel * (7f + speedRatio * 7f);
            Vector3 point = craft.position - travel * (10.5f + speedRatio * 1.7f) + Vector3.up * 4.45f;
            float blend = cameraReady ? 1f - Mathf.Exp(-13f * Time.unscaledDeltaTime) : 1f;
            raceCamera.transform.position = Vector3.Lerp(raceCamera.transform.position, point, blend);
            var frame = Quaternion.LookRotation(focus - raceCamera.transform.position, Vector3.up) *
                Quaternion.Euler(0, 0, pilot.bank * .23f);
            raceCamera.transform.rotation = Quaternion.Slerp(raceCamera.transform.rotation, frame, blend);
            raceCamera.fieldOfView = Mathf.Lerp(raceCamera.fieldOfView, 67f + speedRatio * 13f + (pilot.boosting ? 7f : 0f), blend);
            cameraReady = true;
            if (raceMotor)
            {
                raceMotor.pitch = .68f + speedRatio * 1.16f + (pilot.boosting ? .14f : 0f);
                raceMotor.volume = .14f + speedRatio * .22f;
            }
        }

        void DrawRaceInstrumentation(Circuit circuit, Racer pilot)
        {
            float width = Screen.width, height = Screen.height;
            var rect = new Rect(width-224f,20f,204f,156f);
            GUI.Box(rect, "");
            GUI.Label(new Rect(rect.x + 9f, rect.y + 8f, 190f,22f), pilot.boosting ? "BOOST ACTIVE" : "BOOST ENERGY");
            SolidRect(new Rect(rect.x+10f,rect.y+34f,184f,6f), new Color(.13f,.17f,.22f));
            SolidRect(new Rect(rect.x+10f,rect.y+34f,184f*pilot.energy,6f),new Color(.18f,.89f,1f));
            string split = pilot.lastSplit > 0f ? $"Lap {pilot.lastSplit:0.00}s  ·  Best {pilot.bestSplit:0.00}s" : "Lap time pending";
            GUI.Label(new Rect(rect.x+9f, rect.y+41f,188f,24f), split);
            Vector2 Map(Vector3 p)
            {
                const float scale = .24f;
                return new Vector2(rect.center.x + (p.x-center.x)*scale, rect.y+108f +(p.z-center.z)*scale);
            }
            for(int i=0;i<N;i+=4)
                DrawLine(Map(circuit.p[i]),Map(circuit.p[(i+4)%N]),2f,new Color(.37f,.53f,.61f,.94f));
            foreach(var racer in racers)
            {
                Vector2 dot = Map(circuit.p[Segment(circuit,racer.distance)]);
                SolidRect(new Rect(dot.x-2f,dot.y-2f,5f,5f),racer==pilot ? Color.cyan : new Color(1f,.64f,.21f));
            }
            if (pilot.boosting)
            {
                float alpha = .25f + Mathf.Sin(Time.time * 52f) * .07f;
                for (int i = 0; i < 5; i++)
                {
                    float y=height*(.12f+i*.15f);
                    DrawLine(new Vector2(width*.01f,y),new Vector2(width*.14f, Mathf.Lerp(y,height*.46f,.34f)),1.8f,new Color(.5f,.92f,1f,alpha));
                    DrawLine(new Vector2(width*.99f,y),new Vector2(width*.86f, Mathf.Lerp(y,height*.46f,.34f)),1.8f,new Color(.5f,.92f,1f,alpha));
                }
            }
        }

        static void DrawLine(Vector2 a, Vector2 b, float thickness, Color color)
        {
            var frame = GUI.matrix;
            Vector2 delta = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg, a);
            SolidRect(new Rect(a.x,a.y,delta.magnitude,thickness),color);
            GUI.matrix = frame;
        }

        static void SolidRect(Rect box, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
