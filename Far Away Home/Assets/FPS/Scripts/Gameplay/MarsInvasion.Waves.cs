using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const int groundWave = 1;
        float dropBegan;
        Transform dropCarrier, groundBeacon;
        readonly Transform[] dropPods = new Transform[3];
        readonly Vector3[] waveTargets = new Vector3[3];
        bool reinforcementsIncoming;

        void ResetWaves()
        {
            reinforcementsIncoming = false;
            groundBeacon = new GameObject("Invasion objective marker").transform;
            groundBeacon.SetParent(group.transform, false);
            groundBeacon.position = raidCenter;
        }

        void BeginDropship()
        {
            reinforcementsIncoming = true;
            dropBegan = Time.time;
            var launchStrip = raidCenter + Vector3.right * 6f;
            for (int i = 0; i < waveTargets.Length; i++)
                waveTargets[i] = Ground(launchStrip + Vector3.forward * ((i - 1) * 4.6f));
            foreach (var enemy in attackers) enemy.Body.SetActive(false);
            var ship = Resources.Load<GameObject>("WorldAdditions/invasion-void-voyager");
            if (!ship) ship = Resources.Load<GameObject>("WorldAdditions/invasion-orbital-carrier");
            if (ship)
            {
                dropCarrier = Instantiate(ship, group.transform, false).transform;
                dropCarrier.name = "Earth infantry dropship";
                AddShipEngine(dropCarrier, carrierEngine, .29f);
                dropCarrier.localScale = Vector3.one * 1.65f;
                dropCarrier.SetPositionAndRotation(launchStrip + new Vector3(-31f, 29f, 0f), Quaternion.Euler(-4f,90f,-5f));
                Destroy(dropCarrier.gameObject, 7.5f);
            }
            for (int i = 0; i < dropPods.Length; i++)
            {
                dropPods[i] = MakePod(group.transform, .78f);
                dropPods[i].gameObject.SetActive(false);
            }
            Speak("norman_give_up_alt", "Earth command", "You have no chance. Give up.");
        }

        bool TickReinforcements()
        {
            float elapsed = Time.time - dropBegan;
            if (dropCarrier) dropCarrier.position = waveTargets[1] + new Vector3(Mathf.Lerp(-37f,62f,elapsed/6.5f),27.5f,0f);
            if (!reinforcementsIncoming) return false;
            for (int i = 0; i < dropPods.Length; i++)
            {
                float drop = Mathf.Clamp01((elapsed - 1.4f - i * .21f) / 2.4f);
                if (drop <= 0f) continue;
                var pod = dropPods[i];
                pod.gameObject.SetActive(true);
                pod.SetPositionAndRotation(waveTargets[i] + Vector3.up * (26.5f * (1f - drop)),
                    Quaternion.Euler(0,-90,-14f * (1f - drop)));
            }
            if (elapsed < 4.4f) return true;

            for (int i = 0; i < attackers.Length; i++)
            {
                attackers[i].Body.SetActive(true);
                attackers[i].NextShot = Time.time + .5f + i * .1f;
            }
            foreach (var pod in dropPods) if (pod) OpenImportedPod(pod);
            foreach (var position in waveTargets) PodImpact(position);
            reinforcementsIncoming = false;
            Announce("Earth infantry have landed · Protect the residents");
            return true;
        }

        internal bool TryGetIncursion(out Transform point, out string label)
        {
            point = null;
            label = null;
            if (phase != Phase.Patrol || !group || !groundBeacon) return false;
            point = groundBeacon;
            label = "Repel the Earth assault";
            return true;
        }
    }
}
