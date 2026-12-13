using System.Collections;
using System.Collections.Generic;
using Unity.FPS.AI;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>Optional endless FPS horde arena for Main_Scene. Enter its trigger to begin.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class MainHubHordeArena : MonoBehaviour
    {
        public EnemyController EnemyPrefab;
        public Transform SpawnPointsRoot;
        [Min(1)] public int FirstWaveEnemyCount = 4;
        [Min(1)] public int AdditionalEnemiesPerWave = 2;
        [Min(1)] public int MaximumEnemiesPerWave = 18;
        [Min(0f)] public float BreakBetweenWaves = 6f;
        [Min(0f)] public float SpawnRadius = 2f;
        [Min(0f)] public float NavMeshSampleRadius = 5f;

        bool m_Started;
        int m_CurrentWave;
        int m_AliveCount;
        string m_Status = "ENTER THE ARENA TO START";
        readonly List<EnemyController> m_WaveEnemies = new List<EnemyController>();
        GUIStyle m_HudStyle;

        void Reset()
        {
            BoxCollider trigger = GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(22f, 5f, 22f);
            trigger.center = new Vector3(0f, 2.5f, 0f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (m_Started || !other.GetComponentInParent<PlayerWeaponsManager>())
                return;

            if (!EnemyPrefab || !SpawnPointsRoot || SpawnPointsRoot.childCount == 0)
            {
                Debug.LogError("Main Hub Horde Arena needs an enemy prefab and spawn points.", this);
                return;
            }

            m_Started = true;
            StartCoroutine(RunHorde());
        }

        IEnumerator RunHorde()
        {
            while (true)
            {
                m_CurrentWave++;
                int count = Mathf.Min(MaximumEnemiesPerWave,
                    FirstWaveEnemyCount + (m_CurrentWave - 1) * AdditionalEnemiesPerWave);
                m_Status = "WAVE " + m_CurrentWave;
                m_WaveEnemies.Clear();

                for (int i = 0; i < count; i++)
                {
                    SpawnEnemy(i);
                    yield return new WaitForSeconds(0.35f);
                }

                while (CountLivingEnemies() > 0)
                {
                    m_AliveCount = CountLivingEnemies();
                    m_Status = "WAVE " + m_CurrentWave + "  |  ENEMIES " + m_AliveCount;
                    yield return new WaitForSeconds(0.25f);
                }

                m_AliveCount = 0;
                m_Status = "WAVE " + m_CurrentWave + " CLEARED";
                yield return new WaitForSeconds(BreakBetweenWaves);
            }
        }

        void SpawnEnemy(int index)
        {
            Transform spawn = SpawnPointsRoot.GetChild(index % SpawnPointsRoot.childCount);
            Vector2 offset = Random.insideUnitCircle * SpawnRadius;
            Vector3 candidate = spawn.position + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, NavMeshSampleRadius, NavMesh.AllAreas))
                candidate = hit.position;
            else if (!NavMesh.SamplePosition(spawn.position, out hit, NavMeshSampleRadius, NavMesh.AllAreas))
            {
                Debug.LogWarning("Horde spawn point is not on the NavMesh: " + spawn.name, spawn);
                return;
            }
            else
                candidate = hit.position;

            EnemyController enemy = Instantiate(EnemyPrefab, candidate, spawn.rotation);
            MainHubEnemyVariant variant = enemy.GetComponent<MainHubEnemyVariant>();
            if (!variant)
                variant = enemy.gameObject.AddComponent<MainHubEnemyVariant>();

            int archetype = (m_CurrentWave + index) % 3;
            variant.Variant = (MainHubEnemyVariant.VariantType)archetype;
            variant.HealthMultiplier = 1f + (m_CurrentWave - 1) * 0.12f;
            m_WaveEnemies.Add(enemy);
        }

        int CountLivingEnemies()
        {
            int count = 0;
            for (int i = m_WaveEnemies.Count - 1; i >= 0; i--)
            {
                if (m_WaveEnemies[i] != null)
                    count++;
                else
                    m_WaveEnemies.RemoveAt(i);
            }
            return count;
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive || FarAwayHome.Gameplay.OrbitalPrisonWalkthrough.CampaignTransportActive) return;
            if (!m_Started)
                return;

            if (m_HudStyle == null)
            {
                m_HudStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
            }

            GUI.Box(new Rect(Screen.width * 0.5f - 190f, 18f, 380f, 48f), m_Status, m_HudStyle);
        }
    }
}
