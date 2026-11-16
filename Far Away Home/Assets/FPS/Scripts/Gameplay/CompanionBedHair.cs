using System;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Keeps loose, rigged hair above the mattress during the home sleep pose.</summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(CompanionBedSleep))]
    public sealed class CompanionBedHair : MonoBehaviour
    {
        public BoxCollider Mattress;
        [Min(0f)] public float Clearance = .039f;

        CompanionBedSleep m_Companion;
        Transform[] m_HairBones;
        Vector3[] m_UnadjustedPositions;
        Vector3[] m_AdjustedPositions;
        bool[] m_WasAdjusted;
        bool m_HasAdjustments;

        void Awake()
        {
            m_Companion = GetComponent<CompanionBedSleep>();
            m_HairBones = GetComponentsInChildren<Transform>(true)
                .Where(bone => bone.name.StartsWith("Hair", StringComparison.Ordinal) ||
                               bone.name.StartsWith("Tail", StringComparison.Ordinal))
                .ToArray();
            m_UnadjustedPositions = new Vector3[m_HairBones.Length];
            m_AdjustedPositions = new Vector3[m_HairBones.Length];
            m_WasAdjusted = new bool[m_HairBones.Length];
        }

        void LateUpdate()
        {
            RestorePose();
            if (Mattress == null || !m_Companion.IsInHomeBed) return;

            Bounds bounds = Mattress.bounds;
            float surface = bounds.max.y + Clearance;
            for (int i = 0; i < m_HairBones.Length; i++)
            {
                Transform bone = m_HairBones[i];
                if (bone == null) continue;
                Vector3 point = bone.position;
                if (point.y >= surface || point.x < bounds.min.x || point.x > bounds.max.x ||
                    point.z < bounds.min.z || point.z > bounds.max.z) continue;

                m_UnadjustedPositions[i] = bone.localPosition;
                point.y = surface;
                bone.position = point;
                m_AdjustedPositions[i] = bone.localPosition;
                m_WasAdjusted[i] = true;
                m_HasAdjustments = true;
            }
        }

        void OnDisable() => RestorePose();

        void RestorePose()
        {
            if (!m_HasAdjustments) return;

            for (int i = 0; i < m_HairBones.Length; i++)
            {
                if (!m_WasAdjusted[i]) continue;
                Transform bone = m_HairBones[i];
                if (bone != null && (bone.localPosition - m_AdjustedPositions[i]).sqrMagnitude < .00000001f)
                    bone.localPosition = m_UnadjustedPositions[i];
                m_WasAdjusted[i] = false;
            }
            m_HasAdjustments = false;
        }
    }
}
