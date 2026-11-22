using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        int groundWave;
        float dropBegan;
        Transform dropCarrier, groundBeacon;
        Transform[] dropPods;
        Vector3[] waveTargets;
        bool reinforcementsIncoming, deliveringFirstWave;

        void ResetWaves()
        {
            groundWave = 1;
            reinforcementsIncoming = false;
            var beacon = new GameObject("Invasion objective marker").transform;
            beacon.SetParent(group.transform, false);
            beacon.position = raidCenter;
            groundBeacon = beacon;
        }

        bool BeginReinforcements()
        {
            if (groundWave >= 2) return false;
            groundWave++;
            BeginDropship(false);
            return true;
        }

        void BeginDropship(bool firstWave)
        {
            deliveringFirstWave = firstWave;
            reinforcementsIncoming = true;
            dropBegan = Time.time;
            bool meridianStreet = raidCenter.x > 750f;
            var basePoint = raidCenter + new Vector3(meridianStreet ? -4f : 5f, 0, meridianStreet ? -4f : 12f);
            waveTargets = new Vector3[3];
            for (int i = 0; i < waveTargets.Length; i++)
                waveTargets[i] = firstWave ? Ground(attackers[i].Body.transform.position + Vector3.right * 2.8f) :
                    Ground(basePoint + new Vector3((i - 1) * 4.25f, 0, i == 1 ? -2.5f : 0f));
            if (firstWave) foreach (var enemy in attackers) enemy.Body.SetActive(false);

            var ship = Resources.Load<GameObject>("WorldAdditions/invasion-void-voyager");
            if (!ship) ship = Resources.Load<GameObject>("WorldAdditions/invasion-orbital-carrier");
            if (ship)
            {
                dropCarrier = Instantiate(ship, group.transform, false).transform;
                dropCarrier.name = "Earth reinforcement dropship";
                AddShipEngine(dropCarrier, carrierEngine, .29f);
                dropCarrier.localScale = Vector3.one * 1.65f;
                dropCarrier.rotation = Quaternion.Euler(-4f, meridianStreet ? 90f : -90f, -5f);
                dropCarrier.position = basePoint + new Vector3(-31f, 29f, 0);
                Destroy(dropCarrier.gameObject, 7.5f);
            }
            dropPods = new Transform[waveTargets.Length];
            for (int i = 0; i < dropPods.Length; i++)
            {
                dropPods[i] = MakePod(group.transform, .78f);
                dropPods[i].gameObject.SetActive(false);
            }
            Announce($"Wave {groundWave} · Earth dropship inbound");
            if (firstWave)
                Speak("norman_give_up_alt", "Cyborg radio", "You have no chance. Give up.");
            else if (phase != Phase.Battle)
                Speak("norman_ants", "Cyborg radio", "You are nothing but ants.");
        }

        bool TickReinforcements()
        {
            float elapsed = Time.time - dropBegan;
            if (dropCarrier && waveTargets != null)
            {
                dropCarrier.position = waveTargets[1] + new Vector3(Mathf.Lerp(-37f, 62f, Mathf.Clamp01(elapsed / 6.5f)), 27.5f, 0);
            }
            if (!reinforcementsIncoming) return false;
            for (int i = 0; i < dropPods.Length; i++)
            {
                float drop = Mathf.Clamp01((elapsed - 1.4f - i * .21f) / 2.4f);
                if (drop <= 0f) continue;
                dropPods[i].gameObject.SetActive(true);
                dropPods[i].SetPositionAndRotation(waveTargets[i] + Vector3.up * (26.5f * (1f - drop)),
                    Quaternion.Euler(0, -90, -14f * (1f - drop)));
            }
            if (elapsed < 4.4f) return true;

            var count = waveTargets.Length;
            if (!deliveringFirstWave) attackers = new Combatant[count];
            for (int i = 0; i < count; i++)
            {
                var spot = Ground(waveTargets[i] + new Vector3(-1.3f, 0, 1.2f));
                if (deliveringFirstWave)
                {
                    attackers[i].Body.SetActive(true);
                    attackers[i].NextShot = Time.time + .6f + i * .23f;
                }
                else if (i == 0 && droneModel)
                    attackers[i] = SpawnEnemy("Earth recon drone", droneModel, spot, 108f, 1.15f, drone: true);
                else if (i == 1 && heavyModel)
                    attackers[i] = SpawnEnemy("Neurokron heavy", heavyModel, spot, 370f, 3.4f, heavy: true);
                else
                    attackers[i] = SpawnEnemy(i == 1 ? "Earth assault cyborg" : "Earth reinforcement bot",
                        i == 1 ? commanderModel : soldierModel, spot, i == 1 ? 265f : 145f, i == 1 ? 2.35f : 1.65f);
                PlayEnemySound(soldierDeath, waveTargets[i], .75f, .62f);
            }
            reinforcementsIncoming = false;
            Announce($"Wave {groundWave} · Invaders have landed");
            return true;
        }

        internal bool TryGetIncursion(out Transform point, out string label)
        {
            point = null;
            label = null;
            if (phase != Phase.Patrol || !group || !groundBeacon) return false;
            point = groundBeacon;
            label = "Repel the Earth incursion";
            return true;
        }
    }
}
