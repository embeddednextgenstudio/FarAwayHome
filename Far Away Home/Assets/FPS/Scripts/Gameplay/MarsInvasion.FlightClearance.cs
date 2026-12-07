using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        readonly Dictionary<Transform, Bounds> flightBounds = new();
        Transform carrierHullGuard;
        float flightObstructionUntil;

        Vector3 BlockOrbitalStructures(Vector3 from, Vector3 to)
        {
            float allowed = 1f;
            CheckStructure(freeStation, from, to, ref allowed);
            CheckStructure(miningStation, from, to, ref allowed);
            CheckStructure(carrierHullGuard, from, to, ref allowed);
            if (carrierShuttleDeck)
                CheckSweptBounds(carrierShuttleDeck, new Bounds(new Vector3(0f, 10.5f, 0f),
                    new Vector3(58f, 26f, 95f)), from, to, ref allowed);

            if (allowed >= 1f) return to;
            if (Time.unscaledTime >= flightObstructionUntil)
                SciFiSoundBank.PlayAt(freeJet, SciFiSoundBank.Cue.DoorClose, .44f, 34f);
            flightObstructionUntil = Time.unscaledTime + 1.15f;
            freeJetSpeed = Mathf.Min(freeJetSpeed, 10f);
            return Vector3.Lerp(from, to, allowed);
        }

        void CheckStructure(Transform structure, Vector3 from, Vector3 to, ref float allowed)
        {
            if (!structure) return;
            if (!flightBounds.TryGetValue(structure, out var bounds))
            {
                if (!TryGetModelBounds(structure, out bounds))
                {
                    var scale = structure.lossyScale;
                    bounds = new Bounds(Vector3.zero, new Vector3(56f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                        35f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 56f / Mathf.Max(.001f, Mathf.Abs(scale.z))));
                }
                flightBounds.Add(structure, bounds);
            }
            CheckSweptBounds(structure, bounds, from, to, ref allowed);
        }

        static void CheckSweptBounds(Transform root, Bounds bounds, Vector3 from, Vector3 to, ref float allowed)
        {
            var scale = root.lossyScale;
            const float wingClearance = 3.2f;
            bounds.Expand(new Vector3(
                wingClearance * 2f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                wingClearance * 2f / Mathf.Max(.001f, Mathf.Abs(scale.y)),
                wingClearance * 2f / Mathf.Max(.001f, Mathf.Abs(scale.z))));
            var start = root.InverseTransformPoint(from);
            var delta = root.InverseTransformPoint(to) - start;
            float length = delta.magnitude;
            if (length <= .0001f) return;

            // An auto-pilot spawn inside a conservative bound can leave it, but cannot move deeper into it.
            if (bounds.Contains(start))
            {
                Vector3 edge = bounds.extents - new Vector3(Mathf.Abs(start.x - bounds.center.x),
                    Mathf.Abs(start.y - bounds.center.y), Mathf.Abs(start.z - bounds.center.z));
                var end = start + delta;
                var endEdge = bounds.extents - new Vector3(Mathf.Abs(end.x - bounds.center.x),
                    Mathf.Abs(end.y - bounds.center.y), Mathf.Abs(end.z - bounds.center.z));
                if (Mathf.Min(endEdge.x, endEdge.y, endEdge.z) < Mathf.Min(edge.x, edge.y, edge.z)) return;
                allowed = 0f;
                return;
            }

            var ray = new Ray(start, delta / length);
            if (bounds.IntersectRay(ray, out float distance) && distance < length)
                allowed = Mathf.Min(allowed, Mathf.Max(0f, distance / length - .08f));
        }

        void ResetOrbitalClearance()
        {
            flightBounds.Clear();
            carrierHullGuard = null;
            flightObstructionUntil = 0f;
        }
    }
}
