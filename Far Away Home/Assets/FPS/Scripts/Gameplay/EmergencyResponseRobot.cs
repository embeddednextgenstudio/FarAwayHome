using System;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cue = FarAwayHome.Gameplay.EmergencyRobotDialogue.Cue;

namespace FarAwayHome.Gameplay
{
    internal sealed class EmergencyResponseRobot : MonoBehaviour
    {
        Transform patient;
        Func<bool> pending;
        Action finish;
        LineRenderer beam;
        Light beacon;
        Material arc;
        TextMeshPro marker;
        RoadsideWeldingRig welder;
        VehicleIntegrity vehicleIntegrity;
        CivilianMedicalResponse medicalResponse;
        AudioSource siren, voice;
        PlayerCharacterController player;
        PlayerInputHandler playerInput;
        EmergencyRobotDialogue dialogue;
        Cue speakingCue;
        static float radioFree;
        static readonly float[] nextCue = new float[5];
        static readonly int[] variants = new int[5];
        string spokenText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRadio()
        {
            radioFree = 0;
            Array.Clear(nextCue, 0, nextCue.Length);
        }
        Bounds hullBounds;
        Matrix4x4 warningSite;
        Vector3 launch, station, approach, departure;
        float started, arriveAt, finishAt, leaveAt = -1f, leaveDuration, speakingUntil;
        bool repair, done, onFoot, servicing, playerCausedIncident, hasWarningSite;

        internal static void Dispatch(Transform target, bool vehicle, Func<bool> pending, Action service, bool playerCausedIncident = false)
        {
            if (!target || !target.gameObject.scene.isLoaded) return;
            var unit = new GameObject(vehicle ? "911 Roadside Repair Robot" : "911 Medical Response Robot");
            SceneManager.MoveGameObjectToScene(unit, target.gameObject.scene);
            unit.layer = target.gameObject.layer;
            unit.AddComponent<EmergencyResponseRobot>().Configure(target, vehicle, pending, service, playerCausedIncident);
        }

        void Configure(Transform target, bool vehicle, Func<bool> needed, Action service, bool playerCaused)
        {
            patient = target;
            repair = vehicle;
            pending = needed;
            finish = service;
            playerCausedIncident = playerCaused;
            if (repair)
            {
                vehicleIntegrity = target.GetComponent<VehicleIntegrity>();
                if (!MarsInvasion.TryGetModelBounds(target, out hullBounds))
                    hullBounds = new Bounds(Vector3.up * .45f, new Vector3(1.7f, 1f, 3f));
            }
            else medicalResponse = target.GetComponent<CivilianMedicalResponse>();
            FindApproach();
            transform.position = launch;
            Face(approach - launch, true);
            Color signal = repair ? new Color(1f, .62f, .17f) : new Color(.15f, .88f, 1f);
            var model = Resources.Load<GameObject>("CarrierHangar/ServiceRobot");
            if (model)
            {
                var visual = Instantiate(model, transform, false);
                foreach (var animator in visual.GetComponentsInChildren<Animator>()) animator.enabled = false;
                var parts = visual.GetComponentsInChildren<Renderer>();
                if (parts.Length > 0)
                {
                    var bounds = parts[0].bounds;
                    foreach (var part in parts) bounds.Encapsulate(part.bounds);
                    Vector3 pivot = new(bounds.center.x, bounds.min.y, bounds.center.z);
                    float scale = 1.65f / Mathf.Max(.1f, bounds.size.y);
                    visual.transform.localScale *= scale;
                    visual.transform.position -= (pivot - transform.position) * scale;
                }
                foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
                foreach (var child in visual.GetComponentsInChildren<Transform>()) child.gameObject.layer = gameObject.layer;
                welder = gameObject.AddComponent<RoadsideWeldingRig>();
                welder.Bind(visual.transform, repair ? patient : null);
            }

            marker = new GameObject("911 identification").AddComponent<TextMeshPro>();
            marker.gameObject.layer = gameObject.layer;
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = new Vector3(0f, 1.91f, 0f);
            marker.text = repair ? "911  REPAIR" : "911  MEDICAL";
            marker.color = signal;
            marker.fontSize = 1.55f;
            marker.alignment = TextAlignmentOptions.Center;
            marker.rectTransform.sizeDelta = new Vector2(3.6f, .55f);

            beacon = new GameObject("Emergency beacon").AddComponent<Light>();
            beacon.gameObject.layer = gameObject.layer;
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = Vector3.up * 1.65f;
            beacon.color = signal;
            beacon.range = 4f;
            beacon.shadows = LightShadows.None;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!repair && shader)
            {
                arc = new Material(shader) { color = signal };
                beam = gameObject.AddComponent<LineRenderer>();
                beam.sharedMaterial = arc;
                beam.startWidth = .032f;
                beam.endWidth = .016f;
                beam.enabled = false;
            }

            siren = CarrierSound.Emitter(gameObject, 26f);
            siren.clip = Resources.Load<AudioClip>("EmergencyResponse/Siren");
            siren.loop = true;
            siren.volume = .23f;
            if (siren.clip) siren.Play();
            if (repair || playerCausedIncident)
            {
                dialogue = new EmergencyRobotDialogue { TreatingPatient = !repair };
                voice = CarrierSound.Emitter(gameObject, 23f);
                voice.minDistance = 3.5f;
                voice.volume = .9f;
            }
            started = Time.time;
            leaveDuration = RouteDuration(launch, approach, station);
            arriveAt = started + leaveDuration;
            finishAt = arriveAt + (repair ? 8f : 3.2f);
        }

        void FindApproach()
        {
            Vector3 center = repair ? patient.TransformPoint(hullBounds.center) : patient.position;
            foreach (float angle in new[] { 0f, 180f, 28f, -28f, 152f, 208f, 90f, -90f })
            {
                Vector3 local = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
                Vector3 outward = Vector3.ProjectOnPlane(patient.TransformDirection(local), Vector3.up).normalized;
                if (outward.sqrMagnitude < .01f) continue;
                Vector3 extent = Vector3.Scale(hullBounds.extents, patient.lossyScale);
                float radius = repair ? Mathf.Abs(local.x * extent.x) + Mathf.Abs(local.z * extent.z) + 1f : 1.55f;
                Vector3 berth = center + outward * radius;
                Vector3 start = berth + outward * 6f;
                Vector3 turn = berth + outward * 1.75f;
                if (!CityStreet.LocalGround(patient, berth, 1.8f, 3.2f, out var floor) ||
                    !CityStreet.LocalGround(patient, turn, 1.8f, 3.2f, out var step) ||
                    !CityStreet.LocalGround(patient, start, 1.8f, 3.2f, out var entry) ||
                    !ClearStep(entry, step) || !ClearStep(step, floor)) continue;
                station = floor;
                approach = step;
                launch = entry;
                onFoot = true;
                return;
            }
            // Ambulance and service units can hover next to a suspended shuttle or above an obstructed shoulder.
            Vector3 side = Vector3.ProjectOnPlane(patient.right, Vector3.up).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.right;
            float offset = repair ? Mathf.Abs(hullBounds.extents.x * patient.lossyScale.x) + 1.45f : 1.65f;
            station = center + side * offset - Vector3.up * .45f;
            approach = station + side * 2.3f + Vector3.up * 1.45f;
            launch = approach + side * 6f + Vector3.up * 1.35f;
        }

        static bool ClearStep(Vector3 from, Vector3 to)
        {
            if (Mathf.Abs(from.y - to.y) > .85f) return false;
            if (Physics.CheckCapsule(to + Vector3.up * .39f, to + Vector3.up * 1.32f, .31f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            Vector3 delta = to - from;
            return !Physics.CapsuleCast(from + Vector3.up * .39f, from + Vector3.up * 1.32f, .31f,
                delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            if (!done && (!patient || !pending())) { Destroy(gameObject); return; }
            float now = Time.time;
            beacon.intensity = .48f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * 8f)), 5f) * 2.1f;
            var camera = Camera.main;
            if (camera)
                marker.transform.rotation = Quaternion.LookRotation(marker.transform.position - camera.transform.position);
            if (dialogue != null) UpdateDialogue(now);
            if (done)
            {
                if (leaveAt < 0f)
                {
                    if (now < speakingUntil)
                    {
                        if (welder) welder.FollowRoute(Vector3.zero, onFoot);
                        return;
                    }
                    leaveAt = now;
                }
                float t = Mathf.InverseLerp(leaveAt, leaveAt + leaveDuration, now);
                MoveOnRoute(departure, approach, launch, t);
                if (t >= 1f && now >= speakingUntil) Destroy(gameObject);
                return;
            }
            if (now < arriveAt)
            {
                float volume = now < speakingUntil ? .055f : .23f;
                siren.volume = Mathf.MoveTowards(siren.volume, volume, Time.deltaTime);
                float t = Mathf.InverseLerp(started, arriveAt, now);
                MoveOnRoute(launch, approach, station, t);
                return;
            }
            if (!servicing)
            {
                servicing = true;
                siren.Stop();
            }
            Face(patient.position - transform.position);
            if (welder) welder.FollowRoute(Vector3.zero, onFoot);
            float progress = Mathf.InverseLerp(arriveAt, finishAt, now);
            if (repair && welder)
            {
                float sweep = Mathf.SmoothStep(-.72f, .74f, Mathf.Clamp01((progress - .15f) / .72f));
                Vector3 aim = patient.TransformPoint(hullBounds.center + new Vector3(0f,
                    hullBounds.extents.y * (.12f + .3f * Mathf.Sin(progress * 12f)),
                    hullBounds.extents.z * sweep));
                welder.Work(aim, progress > .14f && progress < .93f && Mathf.Repeat(progress * 5f, 1f) < .82f);
                if (vehicleIntegrity) vehicleIntegrity.ShowRepairProgress(progress);
            }
            if (beam)
            {
                beam.enabled = true;
                beam.SetPosition(0, transform.position + transform.forward * .35f + Vector3.up);
                beam.SetPosition(1, medicalResponse ? medicalResponse.TreatmentPoint : patient.position + Vector3.up * .27f);
            }
            if (now < finishAt) return;
            done = true;
            if (beam) beam.enabled = false;
            departure = transform.position;
            finish?.Invoke();
        }

        float RouteDuration(Vector3 from, Vector3 via, Vector3 to) =>
            Mathf.Max(3.2f, (Vector3.Distance(from, via) + Vector3.Distance(via, to)) / (onFoot ? 1.65f : 2.55f));

        void MoveOnRoute(Vector3 from, Vector3 via, Vector3 to, float t)
        {
            Vector3 old = transform.position;
            float total = Vector3.Distance(from, via) + Vector3.Distance(via, to);
            float breakAt = Mathf.Clamp(Vector3.Distance(from, via) / Mathf.Max(.1f, total), .2f, .8f);
            float progress = Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), .24f);
            Vector3 next = progress < breakAt ? Vector3.Lerp(from, via, progress / breakAt) :
                Vector3.Lerp(via, to, (progress - breakAt) / (1f - breakAt));
            if (onFoot && CityStreet.LocalGround(transform, next, .38f, .5f, out var surface))
                next.y = Mathf.MoveTowards(old.y, surface.y, Time.deltaTime * 2.4f);
            transform.position = next;
            Vector3 motion = transform.position - old;
            Face(motion);
            if (!welder) return;
            welder.FollowRoute(motion / Mathf.Max(.001f, Time.deltaTime), onFoot);
        }

        void Face(Vector3 direction, bool snap = false)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < .00001f) return;
            var rotation = Quaternion.LookRotation(direction);
            transform.rotation = snap ? rotation : Quaternion.RotateTowards(transform.rotation, rotation, 320f * Time.deltaTime);
        }

        void OnGUI()
        {
            if (Time.time >= speakingUntil || PhotoMode.IsActive || !TryPlayerPosition(out var listener) ||
                (listener - transform.position).sqrMagnitude > 19f * 19f)
                return;
            string line = speakingCue switch
            {
                Cue.KeepBack => "Keep clear of the fire. I'm working on the vehicle.",
                Cue.KeptDistance => "I didn't expect you to listen. There might be some hope left for humans. At least on Mars.",
                Cue.Accusation => "Hey, did you do this? What a shame.",
                Cue.BeginRepair => "Oh no, not again. Who did this? I hate my job! Just joking, I love this job! Okay, let's fix this mess.",
                _ => null
            };
            ReadableGameText.DrawCompactSubtitle(spokenText ?? line, repair ? "911 Repair" : "911 Medical", .88f);
        }

        void UpdateDialogue(float now)
        {
            if (PhotoMode.IsActive) return;
            bool heard = TryPlayerPosition(out var listener);
            float robotDistance = heard ? Vector3.Distance(listener, transform.position) : float.PositiveInfinity;
            float vehicleDistance = float.PositiveInfinity;
            if (heard && (patient || hasWarningSite))
            {
                Matrix4x4 vehiclePose = hasWarningSite ? warningSite : patient.localToWorldMatrix;
                Vector3 local = vehiclePose.inverse.MultiplyPoint3x4(listener);
                vehicleDistance = Vector3.Distance(listener, vehiclePose.MultiplyPoint3x4(hullBounds.ClosestPoint(local)));
            }
            bool hazardous = !done && vehicleIntegrity && vehicleIntegrity.HasRepairFire;
            bool speaking = now < speakingUntil;
            var cue = dialogue.Evaluate(now, robotDistance, vehicleDistance, hazardous, now >= arriveAt,
                playerCausedIncident, speaking, done || now >= finishAt);
            if (cue == Cue.None) return;
            int channel = (int)cue;
            if (now < radioFree || now < nextCue[channel])
            {
                dialogue.MarkSpoken(cue, now);
                return;
            }
            if (cue == Cue.KeepBack && patient)
            {
                warningSite = patient.localToWorldMatrix;
                hasWarningSite = true;
            }
            if (speaking) dialogue.Interrupt(speakingCue);
            dialogue.MarkSpoken(cue, now);
            speakingCue = cue;
            int variant = ++variants[channel] % 4;
            spokenText = (cue, variant) switch
            {
                (Cue.KeepBack, 1) => "Step away from the battery. It could flare up again.",
                (Cue.KeepBack, 2) => "Hot debris. Give me room to work.",
                (Cue.KeepBack, 3) => "Back up, please. That smoke is toxic.",
                (Cue.KeptDistance, 1) => "Thanks. You can wait behind the barrier.",
                (Cue.KeptDistance, 2) => "That's far enough. I'll handle the rest.",
                (Cue.KeptDistance, 3) => "Clear perimeter confirmed. Thank you.",
                (Cue.Accusation, 1) => "More bullet holes. Dispatch, log the damage.",
                (Cue.Accusation, 2) => "I'm sending an incident report to patrol.",
                (Cue.Accusation, 3) => "Were you involved in this crash?",
                (Cue.BeginRepair, 1) => "Power isolated. Checking the drive unit.",
                (Cue.BeginRepair, 2) => "Dispatch, I'm on site. Starting repairs.",
                (Cue.BeginRepair, 3) => "Let's see if I can get this one moving.",
                _ => null
            };
            var clip = Resources.Load<AudioClip>("EmergencyResponse/" + cue + (variant == 0 ? "" : variant.ToString()));
            voice.Stop();
            if (clip) voice.PlayOneShot(clip);
            speakingUntil = now + (clip ? clip.length + .18f : 3f);
            radioFree = speakingUntil + 9f;
            nextCue[channel] = speakingUntil + 55f;
        }

        bool TryPlayerPosition(out Vector3 position)
        {
            if (!player)
            {
                player = FindFirstObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
                playerInput = player ? player.GetComponent<PlayerInputHandler>() : null;
            }
            position = default;
            if (!player || player.IsDead) return false;
            var mount = playerInput ? playerInput.MountedControl : null;
            if (!mount && !player.isActiveAndEnabled) return false;
            position = mount ? mount.transform.position : player.transform.position;
            return true;
        }

        void OnDestroy()
        {
            if (arc) Destroy(arc);
        }
    }
}
