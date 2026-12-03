using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed partial class LakeResortWorld
    {
        const string SkateResources = "HelixSkatepark/";
        const float SkateBowlDepth = .38f;
        Transform skateparkArrival;

        void BuildSkatepark()
        {
            var center = new Vector3(-114f, .64f, -105f);
            float ground = SkateGroundHeight(center);
            float lowGround = ground;
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    float sample = SkateGroundHeight(center + new Vector3(x * 8f, 0f, z * 7.5f));
                    ground = Mathf.Max(ground, sample);
                    lowGround = Mathf.Min(lowGround, sample);
                }

            center.y = ground + SkateBowlDepth + .16f;
            var park = Point("Helix Skatepark", center);
            skateparkArrival = Point("Skatepark arrival", new Vector3(14.5f, .12f, 10.5f), park);
            var concrete = Mat("Skatepark blue-gray concrete", new Color(.26f, .32f, .35f), .37f);
            var stripe = Mat("Skatepark amber markings", new Color(.92f, .46f, .13f), .27f);
            var boardPaint = Mat("Skateboard graphic", Color.white, .34f);
            boardPaint.SetTexture("_BaseMap", Resources.Load<Texture2D>(SkateResources + "lambert1_Base_Color"));

            // A continuous skating deck surrounds the sunken bowl.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Side skating deck", new Vector3(side * 11.75f, -.16f, 0), new Vector3(8.5f, .32f, 30f), concrete, park);
                Box("End skating deck", new Vector3(0, -.16f, side * 12.35f), new Vector3(15f, .32f, 5.3f), concrete, park);
                Box("Deck edge stripe", new Vector3(side * 15.92f, .012f, 0), new Vector3(.10f, .022f, 30f), stripe, park, false);
                Box("Deck edge stripe", new Vector3(0, .012f, side * 14.92f), new Vector3(31.8f, .022f, .10f), stripe, park, false);
                Box("Spectator bench", new Vector3(side * 14.85f, .49f, -7.5f), new Vector3(.45f, .22f, 2.8f), wood, park);
            }
            float foundation = center.y - lowGround + .25f;
            Box("North retaining wall", new Vector3(0f, -foundation * .5f, 14.94f), new Vector3(32f, foundation, .24f), concrete, park);
            Box("South retaining wall", new Vector3(0f, -foundation * .5f, -14.94f), new Vector3(32f, foundation, .24f), concrete, park);
            Box("East retaining wall", new Vector3(15.94f, -foundation * .5f, 0f), new Vector3(.24f, foundation, 30f), concrete, park);
            Box("West retaining wall", new Vector3(-15.94f, -foundation * .5f, 0f), new Vector3(.24f, foundation, 30f), concrete, park);

            BuildSkateApproach(park, center, Vector3.forward, 15f, concrete, stripe);
            BuildSkateApproach(park, center, Vector3.back, 15f, concrete, stripe);
            BuildSkateApproach(park, center, Vector3.left, 16f, concrete, stripe);
            BuildSkateApproach(park, center, Vector3.right, 16f, concrete, stripe);

            var laneMark = Mat("Skate lane teal markings", new Color(.07f, .67f, .61f), .38f);
            var line = Point("Skate circuit marking", Vector3.zero, park).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 64;
            line.widthMultiplier = .12f;
            line.sharedMaterial = laneMark;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * (Mathf.PI * 2f / line.positionCount);
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * 11.6f, .024f, Mathf.Sin(angle) * 11.6f));
            }

            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                {
                    Vector3 corner = new(x * 14.6f, 0f, z * 13.55f);
                    Box("Skatepark light post", corner + Vector3.up * 1.30f, new Vector3(.10f, 2.6f, .10f), metal, park);
                    Box("Skatepark light head", corner + Vector3.up * 2.62f, new Vector3(.34f, .13f, .34f), cyan, park, false);
                    var light = Point("Skatepark pool light", corner + Vector3.up * 2.5f, park).gameObject.AddComponent<Light>();
                    light.color = new Color(.58f, .83f, 1f);
                    light.range = 8f;
                    light.intensity = 1.55f;
                    light.shadows = LightShadows.None;
                }

            Label("HELIX SKATEPARK", new Vector3(0f, 2.8f, 14.6f), 1.15f, park);
            Label("Skateboard · Tiago Lopes · CC BY 4.0", new Vector3(0f, 1.14f, 14.6f), .42f, park);
            Label("SKATEPARK  ←", new Vector3(2.4f, 1.5f, 17.3f), .7f, park);

            var bowlFinish = Mat("Skate bowl smooth mineral finish", new Color(.49f, .57f, .61f), .46f);
            BuildSkateBowl(park, concrete, bowlFinish, stripe);

            var boardPrefab = Resources.Load<GameObject>(SkateResources + "skate_low");
            var ride = ActivityClipPlayback.Load(SkateResources + "Skateboarding");
            var push = ActivityClipPlayback.Load(SkateResources + "Skateboarding moving with one feet");
            var population = FindAnyObjectByType<MarsUmaPopulation>();
            for (int i = 0; i < 3; i++)
            {
                bool female = i == 1;
                var avatar = ResortHumanMotion.PopulationModel(population, female, i) ??
                    (female ? ResortHumanMotion.ClothedModel("Adventurer 1") : PlayerAvatar) ?? PlayerAvatar;
                if (!avatar) continue;
                var skater = Point("Helix skater " + (i + 1), Vector3.zero, park);
                skater.gameObject.AddComponent<HelixSkater>().Configure(avatar, boardPrefab, boardPaint,
                    wood, metal, ride, push, i);
            }
        }

        void BuildSkateApproach(Transform park, Vector3 center, Vector3 outward, float edge,
            Material concrete, Material trim)
        {
            const int segments = 16;
            const float length = 11f, width = 4.5f;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            var vertices = new Vector3[(segments + 1) * 2];
            var triangles = new int[segments * 6];
            float groundAtEnd = SkateGroundHeight(center + outward * (edge + length)) - center.y;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 point = outward * Mathf.Lerp(edge - .08f, edge + length, t);
                float left = SkateGroundHeight(center + point - side * (width * .5f)) - center.y;
                float right = SkateGroundHeight(center + point + side * (width * .5f)) - center.y;
                point.y = i == 0 ? -.003f : Mathf.Max(Mathf.Lerp(0f, groundAtEnd, t), Mathf.Max(left, right) + .05f);
                int v = i * 2;
                vertices[v] = point - side * (width * .5f);
                vertices[v + 1] = point + side * (width * .5f);
                if (i == segments) continue;
                int f = i * 6;
                triangles[f] = v;
                triangles[f + 1] = v + 2;
                triangles[f + 2] = v + 1;
                triangles[f + 3] = v + 1;
                triangles[f + 4] = v + 2;
                triangles[f + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Terrain-fitted skatepark approach", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var access = Point("Walkable skatepark approach", Vector3.zero, park).gameObject;
            access.AddComponent<MeshFilter>().sharedMesh = mesh;
            access.AddComponent<MeshRenderer>().sharedMaterial = concrete;
            access.AddComponent<MeshCollider>().sharedMesh = mesh;
            Box("Access threshold", outward * (edge - .22f) + Vector3.up * .013f,
                Mathf.Abs(outward.z) > .5f ? new Vector3(4.4f, .015f, .13f) : new Vector3(.13f, .015f, 4.4f),
                trim, park, false);
        }

        float SkateGroundHeight(Vector3 sample)
        {
            Vector3 up = transform.up;
            var origin = transform.TransformPoint(sample) + up * 12f;
            if (Physics.Raycast(origin, -up, out var hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return transform.InverseTransformPoint(hit.point).y;
            return sample.y;
        }

        void BuildSkateBowl(Transform park, Material deck, Material surface, Material copingMaterial)
        {
            const int bankRings = 16, apronRings = 5, divisions = 64;
            const float bowlWidth = 6.05f, bowlLength = 8.20f;
            var vertices = new Vector3[(bankRings + apronRings) * divisions + 1];
            var basin = new System.Collections.Generic.List<int>();
            var apron = new System.Collections.Generic.List<int>();
            vertices[0] = Vector3.down * SkateBowlDepth;

            var coping = Point("Amber bowl coping", Vector3.zero, park).gameObject.AddComponent<LineRenderer>();
            coping.useWorldSpace = false;
            coping.loop = true;
            coping.positionCount = divisions;
            coping.widthMultiplier = .085f;
            coping.sharedMaterial = copingMaterial;

            for (int ring = 1; ring <= bankRings + apronRings; ring++)
            {
                bool onApron = ring > bankRings;
                float radius = Mathf.Min(ring, bankRings) / (float)bankRings;
                var indices = onApron ? apron : basin;

                for (int segment = 0; segment < divisions; segment++)
                {
                    float angle = segment * (Mathf.PI * 2f / divisions);
                    float x = Mathf.Cos(angle);
                    float z = Mathf.Sin(angle);
                    int current = 1 + (ring - 1) * divisions + segment;
                    int next = 1 + (ring - 1) * divisions + (segment + 1) % divisions;

                    // The sides rise above the deck. Both ends stay open at deck height.
                    float sideBank = .94f * Mathf.Pow(Mathf.Abs(x), 2.8f);
                    if (onApron)
                    {
                        // Blend the raised coping back down to all four deck edges.
                        float toEdge = 1f / Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                        float runout = (ring - bankRings) / (float)apronRings;
                        vertices[current] = new Vector3(
                            x * Mathf.Lerp(bowlWidth, toEdge * 7.52f, runout),
                            Mathf.SmoothStep(sideBank, -.004f, runout),
                            z * Mathf.Lerp(bowlLength, toEdge * 9.72f, runout));
                    }
                    else
                    {
                        float height = Mathf.Lerp(-SkateBowlDepth, sideBank, Mathf.Pow(radius, 3.2f));
                        vertices[current] = new Vector3(x * radius * bowlWidth, height, z * radius * bowlLength);
                        if (ring == bankRings)
                            coping.SetPosition(segment, vertices[current] + Vector3.up * .016f);
                    }

                    if (ring == 1) indices.AddRange(new[] { 0, next, current });
                    else indices.AddRange(new[] { current - divisions, next - divisions, current,
                        next - divisions, next, current });
                }
            }

            var mesh = new Mesh { name = "Helix concrete bowl and deck apron", vertices = vertices, subMeshCount = 2 };
            mesh.SetTriangles(basin, 0);
            mesh.SetTriangles(apron, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);

            var bowl = Point("Helix concrete skate bowl", Vector3.zero, park).gameObject;
            bowl.AddComponent<MeshFilter>().sharedMesh = mesh;
            bowl.AddComponent<MeshRenderer>().sharedMaterials = new[] { surface, deck };
            bowl.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
