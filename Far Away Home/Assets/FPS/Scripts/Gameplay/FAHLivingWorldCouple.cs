using FarAwayHome.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.LivingWorld
{
    public sealed class FAHLivingWorldCouple : MonoBehaviour
    {
        public FAHLivingWorldAgent ResidentA;
        public FAHLivingWorldAgent ResidentB;
        public FAHLivingWorldZone ResidentialArea;
        public MarsTwoSeatRover RoverTemplate;

        enum Activity { HoldHands, Kiss, Shower, Drive }
        Activity m_Activity;
        int m_NextActivity;
        float m_NextAt;
        float m_EndsAt;
        float m_StartedAt;
        bool m_Approaching;
        bool m_Together;
        bool m_UsesImportedKiss;
        bool m_WalkA;
        bool m_WalkB;
        Vector3 m_GoalA;
        Vector3 m_GoalB;
        Transform m_Home;
        HomeCompanionShower m_Shower;
        MarsTwoSeatRover m_Rover;
        Transform m_ResidentAParent;
        Transform m_ResidentBParent;
        CompanionRinseMotion m_SecondRinse;
        ResidentHands m_HandsA, m_HandsB;
        PlayableGraph m_PoseGraph;

        internal static void InstallHelixCouple(FAHLivingWorldAgent resident)
        {
            if (resident.PersistentId != "helix-resident-01" || !resident.Home ||
                resident.GetComponent<FAHLivingWorldCouple>()) return;
            foreach (var other in FindObjectsByType<FAHLivingWorldAgent>(FindObjectsSortMode.None))
            {
                if (other.PersistentId != "helix-worker-02") continue;
                var couple = resident.gameObject.AddComponent<FAHLivingWorldCouple>();
                couple.ResidentA = resident;
                couple.ResidentB = other;
                couple.ResidentialArea = resident.Home;
                couple.RoverTemplate = FindAnyObjectByType<MarsTwoSeatRover>();
                break;
            }
        }

        void Start()
        {
            if (!ResidentA || !ResidentB || ResidentA == ResidentB || !ResidentialArea)
            {
                enabled = false;
                return;
            }
            BuildResidence();
            m_NextAt = Time.time + 19f;
        }

        void Update()
        {
            if (!m_Home || Time.timeScale <= 0f) return;
            if (!ResidentA || !ResidentB || !ResidentA.AvailableForCouple || !ResidentB.AvailableForCouple)
            {
                if (m_Together || m_Approaching) EndActivity();
                return;
            }
            if (m_Approaching)
            {
                if (Time.time >= m_EndsAt) { EndActivity(); return; }
                if (!m_WalkA) ResidentA.WalkLocallyForCouple(m_GoalA);
                if (!m_WalkB) ResidentB.WalkLocallyForCouple(m_GoalB);
                if (Reached(ResidentA, m_GoalA) && Reached(ResidentB, m_GoalB)) BeginActivity();
                return;
            }
            if (m_Together)
            {
                if (Time.time >= m_EndsAt || (m_Activity == Activity.Drive && !m_Rover.ResidentTripInProgress))
                    EndActivity();
                return;
            }
            if (Time.time < m_NextAt || (FAHLivingWorldInteraction.HasViewer &&
                (FAHLivingWorldInteraction.ViewerPosition - m_Home.position).sqrMagnitude > 100f * 100f))
                return;
            StartApproach();
        }

        void StartApproach()
        {
            m_NextAt = Time.time + 22f;
            if ((ResidentA.transform.position - m_Home.position).sqrMagnitude > 38f * 38f ||
                (ResidentB.transform.position - m_Home.position).sqrMagnitude > 38f * 38f) return;
            m_Activity = (Activity)(m_NextActivity++ % 4);
            if (m_Activity == Activity.Drive && !EnsureVehicle()) return;
            var center = m_Activity == Activity.Drive ? m_Rover.transform.position + Vector3.forward * 3f :
                m_Home.TransformPoint(new Vector3(0f, 0f, 3.12f));
            m_GoalA = center - Vector3.right * .48f;
            m_GoalB = center + Vector3.right * .48f;
            ResidentA.TakeCoupleControl(true);
            ResidentB.TakeCoupleControl(true);
            m_WalkA = ResidentA.WalkForCouple(m_GoalA);
            m_WalkB = ResidentB.WalkForCouple(m_GoalB);
            m_Approaching = true;
            m_EndsAt = Time.time + 28f;
        }

        static bool Reached(FAHLivingWorldAgent npc, Vector3 point) =>
            Vector3.ProjectOnPlane(npc.transform.position - point, Vector3.up).sqrMagnitude <= 1.1f * 1.1f;

        void BeginActivity()
        {
            if (m_Activity == Activity.Drive && (!m_Rover || !m_Rover.isActiveAndEnabled))
            {
                EndActivity();
                return;
            }
            m_Approaching = false;
            m_Together = true;
            m_StartedAt = Time.time;
            var ambience = HomeAmbienceSettings.Current;
            m_UsesImportedKiss = m_Activity == Activity.Kiss && ambience &&
                FAHClubDanceProfile.IsCompatible(ambience.ResidentKissA) && FAHClubDanceProfile.IsCompatible(ambience.ResidentKissB) &&
                Humanoid(ResidentA.ResidentAnimator) && Humanoid(ResidentB.ResidentAnimator);
            m_EndsAt = Time.time + (m_Activity == Activity.Drive ? 42f : m_Activity == Activity.Shower ? 12f : 6f);
            if (m_Activity == Activity.Drive)
            {
                m_ResidentAParent = ResidentA.transform.parent;
                m_ResidentBParent = ResidentB.transform.parent;
                PlaceInSeat(ResidentA, m_Rover.DriverSeat);
                PlaceInSeat(ResidentB, m_Rover.PassengerSeat);
                var parked = m_Rover.transform.position;
                m_Rover.StartResidentTrip(new[]
                {
                    parked + Vector3.back * 18f, parked
                }, ResidentA.transform, ResidentB.transform);
                StartPose(ambience ? ambience.ResidentSeated : null);
                return;
            }

            PlaceAtHome(0f);
            if (m_UsesImportedKiss)
            {
                m_EndsAt = Time.time + Mathf.Min(ambience.ResidentKissA.length, ambience.ResidentKissB.length);
                StartPose(ambience.ResidentKissA, ambience.ResidentKissB);
            }
            else
            {
                StartPose(ambience ? ambience.ResidentIdle : null);
            }
            if (m_Activity == Activity.HoldHands)
            {
                m_HandsA = new ResidentHands(ResidentA.ResidentAnimator, true);
                m_HandsB = new ResidentHands(ResidentB.ResidentAnimator, false);
            }
            else if (m_Activity == Activity.Shower)
            {
                m_Shower.RunWater(ResidentA.ResidentAnimator);
                var animator = ResidentB.ResidentAnimator;
                if (Humanoid(animator)) m_SecondRinse = new CompanionRinseMotion(animator);
            }
        }

        void LateUpdate()
        {
            if (!m_Together || m_Activity == Activity.Drive) return;
            if (m_Activity == Activity.Kiss)
            {
                float wave = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                    Mathf.Min(Time.time - m_StartedAt, m_EndsAt - Time.time) / 1.4f));
                PlaceAtHome(wave);
            }
            m_SecondRinse?.Tick();
            if (m_HandsA == null || m_HandsB == null) return;
            Vector3 center = (ResidentA.transform.position + ResidentB.transform.position) * .5f +
                Vector3.up * (1.00f + Mathf.Sin((Time.time - m_StartedAt) * 2f) * .045f) + m_Home.forward * .15f;
            m_HandsA.Reach(center);
            m_HandsB.Reach(center);
        }

        void PlaceAtHome(float lean)
        {
            if (m_Activity == Activity.Shower)
            {
                Vector3 center = m_Shower.StandingPoint.position;
                ResidentA.SetCouplePose(center - m_Home.right * .39f, m_Home.rotation);
                ResidentB.SetCouplePose(center + m_Home.right * .39f, m_Home.rotation);
                return;
            }
            Vector3 centerPoint = m_Home.TransformPoint(new Vector3(-.65f, 0f, .56f));
            float gap = m_Activity == Activity.Kiss ? Mathf.Lerp(.43f, .22f, lean) : .36f;
            float bend = m_UsesImportedKiss ? 0f : 6f * lean;
            Quaternion a = m_Activity == Activity.Kiss ? m_Home.rotation * Quaternion.Euler(bend, 90f, 0f) : m_Home.rotation;
            Quaternion b = m_Activity == Activity.Kiss ? m_Home.rotation * Quaternion.Euler(bend, -90f, 0f) : m_Home.rotation;
            ResidentA.SetCouplePose(centerPoint - m_Home.right * gap, a);
            ResidentB.SetCouplePose(centerPoint + m_Home.right * gap, b);
        }

        void PlaceInSeat(FAHLivingWorldAgent agent, Transform seat)
        {
            agent.SetCouplePose(seat.TransformPoint(m_Rover.CompanionSeatOffset),
                seat.rotation * Quaternion.Euler(m_Rover.CompanionSeatEuler));
            agent.transform.SetParent(seat, true);
        }

        void StartPose(AnimationClip clip, AnimationClip secondClip = null)
        {
            if (!clip || !clip.humanMotion) return;
            m_PoseGraph = PlayableGraph.Create("Resident couple activity");
            m_PoseGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            AddPose(ResidentA.ResidentAnimator, clip);
            AddPose(ResidentB.ResidentAnimator, secondClip ? secondClip : clip);
            m_PoseGraph.Play();
        }

        void AddPose(Animator animator, AnimationClip clip)
        {
            if (!Humanoid(animator)) return;
            var playable = AnimationClipPlayable.Create(m_PoseGraph, clip);
            playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(m_PoseGraph, animator.name, animator);
            output.SetSourcePlayable(playable);
        }

        void EndActivity()
        {
            if (m_PoseGraph.IsValid()) m_PoseGraph.Destroy();
            m_HandsA?.Restore();
            m_HandsB?.Restore();
            m_HandsA = m_HandsB = null;
            if (m_Together && m_Activity == Activity.Shower && m_Shower) m_Shower.StopWater();
            m_SecondRinse?.Restore();
            m_SecondRinse = null;
            if (m_Together && m_Activity == Activity.Drive && m_Rover)
            {
                m_Rover.StopResidentTrip();
                if (ResidentA) ResidentA.transform.SetParent(m_ResidentAParent, true);
                if (ResidentB) ResidentB.transform.SetParent(m_ResidentBParent, true);
                PutOnGround(ResidentA, m_Rover.transform.position - m_Rover.transform.right * 2.6f);
                PutOnGround(ResidentB, m_Rover.transform.position + m_Rover.transform.right * 2.6f);
            }
            else if (m_Together && m_Home)
            {
                PutOnGround(ResidentA, m_Home.TransformPoint(new Vector3(-.6f, 0f, 3.1f)));
                PutOnGround(ResidentB, m_Home.TransformPoint(new Vector3(.6f, 0f, 3.1f)));
            }
            if (ResidentA) ResidentA.TakeCoupleControl(false);
            if (ResidentB) ResidentB.TakeCoupleControl(false);
            m_Together = m_Approaching = false;
            m_NextAt = Time.time + 22f;
        }

        void PutOnGround(FAHLivingWorldAgent agent, Vector3 position)
        {
            if (!agent) return;
            var terrain = RoverTemplate ? RoverTemplate.TerrainCollider : null;
            if (terrain && terrain.Raycast(new Ray(position + Vector3.up * 18f, Vector3.down), out var hit, 40f))
                position.y = hit.point.y;
            agent.SetCouplePose(position, Quaternion.identity);
        }

        bool EnsureVehicle()
        {
            if (m_Rover) return m_Rover.isActiveAndEnabled;
            if (!RoverTemplate || !RoverTemplate.DriverSeat || !RoverTemplate.PassengerSeat || !RoverTemplate.TerrainCollider)
                return false;
            var staging = new GameObject("Resident rover staging");
            staging.SetActive(false);
            var clone = Instantiate(RoverTemplate, staging.transform);
            clone.name = ResidentA.DisplayLabel + " and " + ResidentB.DisplayLabel + "'s Rover";
            clone.transform.SetPositionAndRotation(m_Home.position + new Vector3(5.15f, 1.1f, 6.45f), Quaternion.Euler(0, 180, 0));
            foreach (var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour && behaviour != clone) behaviour.enabled = false;
            clone.ConfigureResidentVehicle();
            clone.transform.SetParent(m_Home, true);
            Destroy(staging);
            m_Rover = clone;
            return true;
        }

        void BuildResidence()
        {
            Vector3 position = ResidentialArea.transform.position - Vector3.forward * 10f;
            if (RoverTemplate && RoverTemplate.TerrainCollider &&
                RoverTemplate.TerrainCollider.Raycast(new Ray(position + Vector3.up * 18f, Vector3.down), out var ground, 38f))
                position.y = ground.point.y + .06f;
            m_Home = new GameObject(ResidentA.DisplayLabel + " and " + ResidentB.DisplayLabel + "'s Home").transform;
            m_Home.position = position;
            var shell = new Color(.29f, .33f, .37f);
            var floor = new Color(.41f, .39f, .36f);
            Box("Foundation", new Vector3(0f, -.10f, 0f), new Vector3(6.7f, .2f, 5.5f), floor);
            Box("Roof", new Vector3(0f, 2.88f, 0f), new Vector3(6.8f, .18f, 5.6f), shell);
            Box("West wall", new Vector3(-3.24f, 1.40f, 0f), new Vector3(.22f, 2.80f, 5.5f), shell);
            Box("East wall", new Vector3(3.24f, 1.40f, 0f), new Vector3(.22f, 2.80f, 5.5f), shell);
            Box("Back wall", new Vector3(0f, 1.40f, -2.65f), new Vector3(6.5f, 2.80f, .20f), shell);
            Box("Front west", new Vector3(-2.2f, 1.40f, 2.65f), new Vector3(2.12f, 2.8f, .20f), shell);
            Box("Front east", new Vector3(2.2f, 1.40f, 2.65f), new Vector3(2.12f, 2.8f, .20f), shell);
            Box("Door header", new Vector3(0f, 2.62f, 2.65f), new Vector3(2.28f, .37f, .20f), shell);
            Box("Bench", new Vector3(-2.40f, .34f, -1.67f), new Vector3(1.28f, .68f, .95f), new Color(.47f, .29f, .24f));
            var light = new GameObject("Residence lamp").AddComponent<Light>();
            light.transform.SetParent(m_Home, false);
            light.transform.localPosition = new Vector3(-.7f, 2.45f, .8f);
            light.type = LightType.Point;
            light.color = new Color(1f,.89f,.77f);
            light.range = 6.1f;
            light.intensity = 2.5f;
            var label = new GameObject("Residence sign").AddComponent<TextMesh>();
            label.transform.SetParent(m_Home, false);
            label.transform.localPosition = new Vector3(0f, 2.62f, 2.77f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.anchor = TextAnchor.MiddleCenter;
            label.characterSize = .075f;
            label.fontSize = 48;
            label.text = ResidentA.DisplayLabel + " & " + ResidentB.DisplayLabel;
            m_Shower = HomeCompanionShower.Create(m_Home, new Vector3(1.79f, 0f, -1.31f), "Shared shower");
            m_Shower.transform.localScale = new Vector3(1.35f, 1f, 1f);
        }

        void Box(string label, Vector3 position, Vector3 size, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(m_Home, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            part.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        static bool Humanoid(Animator animator) => animator && animator.avatar && animator.avatar.isValid && animator.isHuman;

        void OnDisable()
        {
            if (m_Together || m_Approaching) EndActivity();
        }

        void OnDestroy()
        {
            if (m_Home) Destroy(m_Home.gameObject);
        }

        sealed class ResidentHands
        {
            readonly CompanionRinseMotion.Joint m_Upper;
            readonly CompanionRinseMotion.Joint m_Lower;
            readonly Transform m_Hand;

            internal ResidentHands(Animator animator, bool right)
            {
                if (!Humanoid(animator)) return;
                m_Upper = new CompanionRinseMotion.Joint(animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm));
                m_Lower = new CompanionRinseMotion.Joint(animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm));
                m_Hand = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            }

            internal void Reach(Vector3 target)
            {
                Restore();
                if (m_Upper == null || !m_Upper.Bone || !m_Lower.Bone || !m_Hand) return;
                Vector3 elbow = Vector3.Lerp(m_Upper.Bone.position, target, .47f) - Vector3.up * .135f;
                m_Upper.Aim(m_Lower.Bone, elbow, .98f);
                m_Lower.Aim(m_Hand, target, .98f);
            }

            internal void Restore()
            {
                m_Lower?.Restore();
                m_Upper?.Restore();
            }
        }
    }
}
