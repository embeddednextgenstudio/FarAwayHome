using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class RoadsideWeldingRig : MonoBehaviour
    {
        static readonly Color Spark = new(1f, .53f, .17f);
        readonly Vector3[] arcPoints = new Vector3[5];
        Transform hand, arm, leftArm, tool, vehicleRoot;
        Quaternion armRest, leftArmRest;
        ServiceRobotGait gait;
        Material arcMaterial, toolMaterial;
        LineRenderer arc;
        Light contactLight;
        AudioSource weldAudio;
        Collider[] hull;
        float nextSpark;

        internal void Bind(Transform figure, Transform vehicle)
        {
            vehicleRoot = vehicle;
            Transform leftThigh = null, rightThigh = null, leftShin = null, rightShin = null, leftAnkle = null, rightAnkle = null;
            foreach (var joint in figure.GetComponentsInChildren<Transform>())
                switch (joint.name)
                {
                    case "Hand0.R": hand = joint; break;
                    case "Arm0.R": arm = joint; armRest = joint.localRotation; break;
                    case "Arm0.L": leftArm = joint; leftArmRest = joint.localRotation; break;
                    case "Leg1.L": leftThigh = joint; break;
                    case "Leg1.R": rightThigh = joint; break;
                    case "Leg2.L": leftShin = joint; break;
                    case "Leg2.R": rightShin = joint; break;
                    case "Foot0.L": leftAnkle = joint; break;
                    case "Foot0.R": rightAnkle = joint; break;
                }
            if (leftThigh && rightThigh && leftShin && rightShin && leftAnkle && rightAnkle)
                gait = new ServiceRobotGait(transform, leftThigh, leftShin, leftAnkle, rightThigh, rightShin, rightAnkle);
            if (!vehicle) return;
            hull = vehicle.GetComponentsInChildren<Collider>();

            var metal = Shader.Find("Universal Render Pipeline/Lit");
            if (metal)
            {
                toolMaterial = new Material(metal) { color = new Color(.20f, .30f, .36f) };
                tool = new GameObject("Handheld phase welder").transform;
                tool.SetParent(transform, false);
                ToolPart("Insulated grip", new Vector3(0f, 0f, -.07f), new Vector3(.105f, .135f, .17f));
                ToolPart("Arc barrel", new Vector3(0f, .025f, .09f), new Vector3(.065f, .07f, .20f));
                ToolPart("Heat shield", new Vector3(0f, .025f, .165f), new Vector3(.11f, .10f, .034f));
                tool.gameObject.SetActive(false);
            }

            var shader = Resources.Load<Shader>("FAHWeldingArc");
            if (shader)
            {
                arcMaterial = new Material(shader);
                arc = new GameObject("Pulsed welding arc").AddComponent<LineRenderer>();
                arc.gameObject.layer = gameObject.layer;
                arc.transform.SetParent(transform, false);
                arc.positionCount = arcPoints.Length;
                arc.startWidth = .075f;
                arc.endWidth = .034f;
                arc.sharedMaterial = arcMaterial;
                arc.shadowCastingMode = ShadowCastingMode.Off;
                arc.enabled = false;
            }
            contactLight = new GameObject("Weld contact light").AddComponent<Light>();
            contactLight.gameObject.layer = gameObject.layer;
            contactLight.transform.SetParent(transform, false);
            contactLight.color = new Color(.27f, .75f, 1f);
            contactLight.range = 2.2f;
            contactLight.shadows = LightShadows.None;
            contactLight.enabled = false;
            weldAudio = CarrierSound.Emitter(contactLight.gameObject, 19f);
            weldAudio.clip = CarrierSound.Weld;
            weldAudio.loop = true;
            weldAudio.volume = .27f;
        }

        void ToolPart(string label, Vector3 position, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.layer = gameObject.layer;
            part.transform.SetParent(tool, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = toolMaterial;
        }

        internal void FollowRoute(Vector3 velocity, bool grounded)
        {
            float swing = gait?.Update(velocity, grounded) ?? 0f;
            Pose(swing);
        }

        void Pose(float swing, Vector3? aim = null)
        {
            if (leftArm) leftArm.localRotation = leftArmRest * Quaternion.Euler(swing, 0f, 0f);
            if (arm)
            {
                arm.localRotation = armRest * Quaternion.Euler(-swing, 0f, 0f);
                if (aim.HasValue && hand)
                {
                    var from = hand.position - arm.position;
                    var to = aim.Value - arm.position;
                    if (from.sqrMagnitude > .001f && to.sqrMagnitude > .001f)
                        arm.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(from, to), 76f) * arm.rotation;
                }
            }
            if (!aim.HasValue)
            {
                if (tool) tool.gameObject.SetActive(false);
                StopArc();
            }
        }

        internal void Work(Vector3 aim, bool welding)
        {
            Pose(0f, aim);
            Vector3 grip = hand ? hand.position : transform.TransformPoint(new Vector3(.24f, 1.05f, .35f));
            Vector3 forward = (aim - grip).normalized;
            if (forward.sqrMagnitude < .01f) { StopArc(); return; }
            // End the arc on the nearest visible hull surface along the tool's aim.
            Vector3 muzzle = grip + forward * .22f;
            if (tool)
            {
                tool.SetPositionAndRotation(grip, Quaternion.LookRotation(forward));
                tool.gameObject.SetActive(true);
            }
            var ray = new Ray(muzzle, forward);
            RaycastHit nearest = default;
            float distance = 6f;
            foreach (var collider in hull)
            {
                if (!collider || !collider.enabled || !collider.Raycast(ray, out var hit, distance)) continue;
                nearest = hit;
                distance = hit.distance;
            }
            if (!welding || !nearest.collider ||
                Physics.Raycast(ray, out var obstruction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !obstruction.transform.IsChildOf(vehicleRoot))
            {
                StopArc();
                return;
            }
            Vector3 point = nearest.point + nearest.normal * .012f;
            if (arc)
            {
                arcPoints[0] = muzzle;
                arcPoints[4] = point;
                Vector3 side = Vector3.Cross(forward, Vector3.up).normalized;
                for (int i = 1; i < 4; i++)
                    arcPoints[i] = Vector3.Lerp(muzzle, point, i * .25f) +
                        side * (Mathf.Sin(Time.time * 118f + i * 2.7f) * .029f);
                arc.SetPositions(arcPoints);
                arc.enabled = true;
            }
            contactLight.transform.position = point + nearest.normal * .065f;
            contactLight.intensity = 3.2f + Mathf.PerlinNoise(Time.time * 38f, 3f) * 2.7f;
            contactLight.enabled = true;
            if (!weldAudio.isPlaying) weldAudio.Play();
            if (Time.time < nextSpark) return;
            nextSpark = Time.time + Random.Range(.072f, .125f);
            FAHProceduralCombatFX.EmitSparks(point, (nearest.normal + Vector3.up * .32f).normalized, Spark,
                Random.Range(4, 9), Random.Range(2.4f, 4.1f));
        }

        void StopArc()
        {
            if (arc) arc.enabled = false;
            if (contactLight) contactLight.enabled = false;
            if (weldAudio && weldAudio.isPlaying) weldAudio.Stop();
        }

        void OnDestroy()
        {
            if (arcMaterial) Destroy(arcMaterial);
            if (toolMaterial) Destroy(toolMaterial);
        }
    }
}
