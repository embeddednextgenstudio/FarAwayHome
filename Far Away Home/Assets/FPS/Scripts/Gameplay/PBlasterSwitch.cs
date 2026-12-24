using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Put on an empty object on the floor by a door button. A transported ally
    /// within 8 m walks to it and fires On Activated (e.g. open the door).
    /// </summary>
    public sealed class PBlasterSwitch : MonoBehaviour
    {
        public UnityEvent OnActivated = new UnityEvent();
        public bool Activated { get; private set; }

        static readonly List<PBlasterSwitch> All = new List<PBlasterSwitch>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Activate()
        {
            if (Activated) return;
            Activated = true;
            OnActivated.Invoke();
        }

        public static PBlasterSwitch Nearest(Vector3 from, float range)
        {
            PBlasterSwitch best = null;
            float bestDistance = range;
            foreach (var item in All)
            {
                float distance = Vector3.Distance(from, item.transform.position);
                if (item.Activated || distance >= bestDistance ||
                    Mathf.Abs(item.transform.position.y - from.y) > 1f) continue;
                best = item;
                bestDistance = distance;
            }
            return best;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, .4f);
        }
    }
}
