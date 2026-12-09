using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal enum ShowerCare { None, Soap, Pouf, Shampoo, Rinse }

    public sealed partial class HomeCompanionShower
    {
        Transform m_CareProps;
        Transform m_Seat;
        GameObject[] m_HandItems;
        Transform m_HairFoam;
        Transform m_SkinFoam;
        Transform m_HeadTarget;
        Transform m_ShoulderTarget;
        Animator m_FoamActor;
        ParticleSystem m_HandSpray;
        ParticleSystem m_ShampooStream;

        internal Transform Seat => m_Seat;
        internal Collider Bench { get; private set; }

        void BuildShowerSupplies()
        {
            var shelf = Panel("Shower caddy", new Vector3(.72f, 1.18f, -.40f),
                new Vector3(.26f, .055f, .69f), new Color(.24f, .32f, .37f));
            var seat = Panel("Shower bench", new Vector3(0f, .44f, -.38f),
                new Vector3(.90f, .09f, .43f), new Color(.34f, .42f, .46f));
            Bench = seat.GetComponent<Collider>();
            m_Seat = new GameObject("Seated shower point").transform;
            m_Seat.SetParent(transform, false);
            m_Seat.localPosition = seat.transform.localPosition + Vector3.up * .045f;

            m_CareProps = new GameObject("Shower care effects").transform;
            m_CareProps.SetParent(transform, false);
            m_HandItems = new GameObject[4];
            for (int i = 0; i < m_HandItems.Length; i++)
            {
                var care = (ShowerCare)(i + 1);
                m_HandItems[i] = MakeSupply(care);
                m_HandItems[i].SetActive(false);
                var display = MakeSupply(care).transform;
                display.localPosition = shelf.transform.localPosition + new Vector3(0f, .08f, -.24f + i * .16f);
                if (care == ShowerCare.Rinse) display.localRotation = Quaternion.Euler(0f, 0f, -16f);
            }
            m_HandSpray = MakeWater("Handheld rinse", Vector3.zero, Vector3.forward,
                .17f, 3.8f, .013f, .065f, 11f, 185f, true);
            m_ShampooStream = MakeWater("Pouring shampoo", Vector3.zero, Vector3.down,
                .19f, .68f, .027f, .014f, 3f, 65f, false);
            var shampooMain = m_ShampooStream.main;
            shampooMain.startColor = new Color(.9f, .68f, .96f);
            m_HairFoam = MakeFoam("Shampoo lather", .22f, .075f);
            m_SkinFoam = MakeFoam("Soap lather", .36f, .060f);
        }

        GameObject MakeSupply(ShowerCare care)
        {
            var item = new GameObject(care.ToString());
            item.transform.SetParent(m_CareProps, false);
            switch (care)
            {
                case ShowerCare.Soap:
                    Detail(item.transform, PrimitiveType.Sphere, Vector3.zero,
                        new Vector3(.118f,.042f,.076f), new Color(1f,.89f,.65f));
                    break;
                case ShowerCare.Pouf:
                    for (int i = 0; i < 12; i++)
                    {
                        float angle = i * 2.4f;
                        var offset = new Vector3(Mathf.Sin(angle), Mathf.Sin(i * 1.9f), Mathf.Cos(angle)) * .043f;
                        Detail(item.transform, PrimitiveType.Sphere, offset,
                            new Vector3(.083f,.062f,.08f), Color.Lerp(new Color(.77f,.64f,.42f), new Color(1f,.94f,.78f), (i%4)/3f));
                    }
                    break;
                case ShowerCare.Shampoo:
                    Detail(item.transform, PrimitiveType.Sphere, new Vector3(0f,.029f,0f),
                        new Vector3(.096f,.15f,.063f), new Color(.65f,.42f,.77f));
                    Detail(item.transform, PrimitiveType.Cube, new Vector3(0f,.094f,0f),
                        new Vector3(.057f,.028f,.045f), new Color(.87f,.79f,.95f));
                    break;
                case ShowerCare.Rinse:
                    Detail(item.transform, PrimitiveType.Cube, new Vector3(0f,.026f,0f),
                        new Vector3(.043f,.18f,.035f), new Color(.73f,.79f,.83f));
                    Detail(item.transform, PrimitiveType.Cube, new Vector3(0f,.10f,.019f),
                        new Vector3(.046f,.062f,.014f), new Color(.29f,.38f,.45f));
                    break;
            }
            return item;
        }

        Transform MakeFoam(string label, float width, float height)
        {
            var foam = new GameObject(label);
            foam.transform.SetParent(m_CareProps, false);
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 2.4f;
                var offset = new Vector3(Mathf.Sin(angle) * width * .45f, Mathf.Cos(i * 5f)*height, Mathf.Cos(angle) * .055f);
                float size = .045f + .012f * (i % 4);
                Detail(foam.transform, PrimitiveType.Sphere, offset, new Vector3(size, size * .7f, size),
                    new Color(.95f,.97f,1f));
            }
            foam.SetActive(false);
            return foam.transform;
        }

        void Detail(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            DestroyGenerated(collider);
            var renderer = piece.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Tint(renderer, color);
        }

        internal void FrameCareItem(ShowerCare care, Vector3 target, Vector3 forward, Vector3 side, float reach, float elapsed)
        {
            var item = m_HandItems[(int)care - 1];
            if (!item.activeSelf) item.SetActive(true);
            float scrub = Mathf.Sin(elapsed * 10f) * .036f;
            Vector3 source = target + forward * Mathf.Lerp(.32f, .105f, reach) + side * scrub;
            if (care == ShowerCare.Shampoo) source += Vector3.up * .17f;
            if (care == ShowerCare.Rinse) source += forward * .16f + Vector3.up * .10f;
            item.transform.SetPositionAndRotation(source, Quaternion.LookRotation(-forward) *
                Quaternion.Euler(care == ShowerCare.Shampoo ? 117f : -24f, 0f, 0f));
            if (care == ShowerCare.Shampoo)
            {
                Vector3 opening = source - Vector3.up * .075f;
                m_ShampooStream.transform.SetPositionAndRotation(opening, Quaternion.LookRotation(target - opening));
                if (!m_ShampooStream.isPlaying) m_ShampooStream.Play();
            }
            if (care != ShowerCare.Rinse) return;
            m_HandSpray.transform.SetPositionAndRotation(source, Quaternion.LookRotation(target - source));
            if (!m_HandSpray.isPlaying) m_HandSpray.Play();
        }

        internal void HideCareItem()
        {
            foreach (var item in m_HandItems) item.SetActive(false);
            m_HandSpray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_ShampooStream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void CompleteCare(ShowerCare care, Animator actor)
        {
            if (care == ShowerCare.Rinse)
            {
                m_HairFoam.gameObject.SetActive(false);
                m_SkinFoam.gameObject.SetActive(false);
                return;
            }
            m_FoamActor = actor;
            if (actor && actor.avatar && actor.avatar.isValid && actor.isHuman)
            {
                m_HeadTarget = actor.GetBoneTransform(HumanBodyBones.Head);
                m_ShoulderTarget = actor.GetBoneTransform(HumanBodyBones.UpperChest) ??
                    actor.GetBoneTransform(HumanBodyBones.Chest);
            }
            (care == ShowerCare.Shampoo ? m_HairFoam : m_SkinFoam).gameObject.SetActive(true);
            FollowFoam();
        }

        void FollowFoam()
        {
            if (!m_FoamActor) return;
            Vector3 forward = m_FoamActor.transform.forward;
            if (m_HairFoam.gameObject.activeSelf)
                m_HairFoam.SetPositionAndRotation((m_HeadTarget ? m_HeadTarget.position : m_FoamActor.transform.position + Vector3.up * 1.57f)
                    + Vector3.up * .10f, m_FoamActor.transform.rotation);
            if (m_SkinFoam.gameObject.activeSelf)
                m_SkinFoam.SetPositionAndRotation((m_ShoulderTarget ? m_ShoulderTarget.position : m_FoamActor.transform.position + Vector3.up * 1.31f)
                    + forward * .14f + Vector3.up * .12f, m_FoamActor.transform.rotation);
        }

        void ClearShowerCare()
        {
            HideCareItem();
            m_HairFoam.gameObject.SetActive(false);
            m_SkinFoam.gameObject.SetActive(false);
            m_FoamActor = null;
            m_HeadTarget = m_ShoulderTarget = null;
        }
    }

    public sealed partial class CompanionBedSleep
    {
        static readonly string[] ShowerOptions =
        {
            "Soap her shoulders", "Wash her arms with bath pouf", "Pour shampoo", "Rinse with handheld shower",
            "Sit on the bench", "Alternate seated pose", "Stand up", "Finish shower"
        };
        ShowerCare m_ShowerCare;

        bool CanUseShowerMenu() => m_ShowerEnd > 0f && m_Shower && m_PlayerInput != null &&
            m_Shower.IsInsideStall(m_PlayerInput.transform.position);

        void CloseShowerMenu()
        {
            if (m_MenuPage != HomeMenuPage.Shower) return;
            m_MenuPage = HomeMenuPage.Commands;
            m_MenuOpen = false;
        }

        void RunShowerCommand(int command)
        {
            if (!CanUseShowerMenu() || !CanSpendTimeTogether()) return;
            if (command == 7)
            {
                WakeUp(false);
                ShowHomeMessage(CompanionName + " finished showering.");
                return;
            }
            if (command >= 4)
            {
                if (command == 6) PlayHomeActivity("Home Standing Pose", m_Shower.StandingPoint);
                else SitInShower(command == 5);
                return;
            }

            var care = (ShowerCare)(command + 1);
            var target = care == ShowerCare.Shampoo || care == ShowerCare.Rinse ? CompanionMassageArea.Head :
                care == ShowerCare.Pouf ? CompanionMassageArea.Arms : CompanionMassageArea.Shoulders;
            if (!BeginGesture(4f, touchShoulder: false, massage: target)) return;
            m_ShowerCare = care;
            m_ShowerEnd = Mathf.Max(m_ShowerEnd, Time.time + 9f);
        }

        void SitInShower(bool alternate)
        {
            if (!PlayHomeActivity(alternate ? "Home Alternate Seated Pose" : "Home Seated Pose", m_Shower.Seat)) return;
            if (!m_Animator.isHuman || !m_Animator.avatar || !m_Animator.avatar.isValid) return;
            var hips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips)
            {
                Vector3 target = m_Shower.Seat.position + Vector3.up * SeatedPelvisClearance +
                    m_Shower.transform.forward * .18f;
                transform.position += target - hips.position;
                SetSeatedSupport(target.y);
                Transform head = m_Animator.GetBoneTransform(HumanBodyBones.Head);
                if (head)
                {
                    float depth = m_Shower.transform.InverseTransformPoint(head.position).z;
                    transform.position += m_Shower.transform.forward * Mathf.Clamp(-.64f - depth, 0f, .24f);
                }
            }
        }

        internal void FrameShowerItem(Vector3 target, Vector3 forward, Vector3 side, float reach, float elapsed)
        {
            if (m_ShowerCare != ShowerCare.None && m_Shower)
                m_Shower.FrameCareItem(m_ShowerCare, target, forward, side, reach, elapsed);
        }
    }
}
