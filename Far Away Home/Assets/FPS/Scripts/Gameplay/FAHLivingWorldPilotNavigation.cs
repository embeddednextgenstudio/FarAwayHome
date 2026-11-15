using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.LivingWorld
{
    /// <summary>Optional pilot-only NavMesh for existing Mars ground and the nightclub floor.</summary>
    [DefaultExecutionOrder(-120)]
    public sealed class FAHLivingWorldPilotNavigation : MonoBehaviour
    {
        public Transform Club;
        public Bounds ExteriorBounds = new Bounds(new Vector3(95f,-12.5f,-101f),new Vector3(100f,13f,132f));
        readonly List<NavMeshData> data = new List<NavMeshData>();
        readonly List<NavMeshDataInstance> instances = new List<NavMeshDataInstance>();
        NavMeshLinkInstance entranceLink;
        int typeId;
        public bool HasAgentType { get; private set; }
        public int AgentType => typeId;
        public bool HasEntranceLink => entranceLink.valid;

        void Awake()
        {
            if (!Club) return;
            var settings = NavMesh.CreateSettings();
            typeId = settings.agentTypeID;
            HasAgentType = true;
            settings.agentRadius = .32f;
            settings.agentHeight = 1.75f;
            settings.agentClimb = .42f;
            settings.agentSlope = 43f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .18f;
            settings.minRegionArea = .8f;

            var exterior = new List<NavMeshBuildSource>();
            foreach (var collider in Physics.OverlapBox(ExteriorBounds.center, ExteriorBounds.extents,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (collider.transform.IsChildOf(Club)) continue;
                AddSource(collider, exterior);
            }
            var door = Club.GetComponentInChildren<FAHDiscoAutomaticDoor>(true);
            if (door == null) return;
            float ground = Club.position.y;
            var inside = new List<NavMeshBuildSource>();
            foreach (var collider in Club.GetComponentsInChildren<Collider>())
            {
                if ((door.leftPanel && collider.transform.IsChildOf(door.leftPanel)) ||
                    (door.rightPanel && collider.transform.IsChildOf(door.rightPanel))) continue;
                AddSource(collider, inside);
            }
            Bake(settings, exterior, ExteriorBounds);
            var clubBounds = new Bounds(Club.position + Vector3.up * 2.4f, new Vector3(24f,7f,22f));
            Bake(settings, inside, clubBounds);

            var filter = new NavMeshQueryFilter { agentTypeID = typeId, areaMask = NavMesh.AllAreas };
            Vector3 threshold = door.transform.position;
            threshold.y = ground + .15f;
            if (NavMesh.SamplePosition(threshold - Club.forward * 1.35f, out var outside, 1.6f, filter) &&
                NavMesh.SamplePosition(threshold + Club.forward * 1.45f, out var lobby, 1.6f, filter) &&
                Vector3.Dot(outside.position - threshold, Club.forward) < -.3f &&
                Vector3.Dot(lobby.position - threshold, Club.forward) > .3f)
            {
                entranceLink = NavMesh.AddLink(new NavMeshLinkData
                {
                    agentTypeID = typeId, area = 0, bidirectional = true, width = .35f, costModifier = -1f,
                    startPosition = outside.position, endPosition = lobby.position
                });
            }
        }

        void Bake(NavMeshBuildSettings settings, List<NavMeshBuildSource> sources, Bounds bounds)
        {
            if (sources.Count == 0) return;
            var mesh = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (mesh == null) return;
            data.Add(mesh);
            instances.Add(NavMesh.AddNavMeshData(mesh));
        }

        static void AddSource(Collider collider, List<NavMeshBuildSource> sources)
        {
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody ||
                collider.GetComponentInParent<NavMeshAgent>()) return;

            if (collider is MeshCollider mesh && mesh.sharedMesh)
            {
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh.sharedMesh,
                    transform = mesh.transform.localToWorldMatrix, area = 0
                });
            }
            else if (collider is BoxCollider box)
            {
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box, size = box.size,
                    transform = box.transform.localToWorldMatrix * Matrix4x4.Translate(box.center), area = 0
                });
            }
            else if (collider is TerrainCollider terrain && terrain.terrainData)
            {
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Terrain, sourceObject = terrain.terrainData,
                    transform = terrain.transform.localToWorldMatrix, area = 0
                });
            }
        }

        void OnDestroy()
        {
            if (entranceLink.valid) entranceLink.Remove();
            foreach (var instance in instances) if (instance.valid) instance.Remove();
            foreach (var mesh in data) if (mesh) Destroy(mesh);
            if (HasAgentType) NavMesh.RemoveSettings(typeId);
        }
    }
}
