using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Attach to an NPC limb collider for exact, unambiguous grip classification.
    /// Animated characters require per-limb colliders to select distinct body parts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrabBodyPart : MonoBehaviour
    {
        public string PartName = "Body";
    }
}
