using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class LakeFishing
    {
        GameObject[] fishModels;
        AnimationClip[] fishAnimations;
        Transform hook, catchVisual;
        LineRenderer leader;
        Mesh hookMesh;
        Material hookMaterial;
        PlayableGraph swimGraph;

        const string RodResource = "LakeHelixRod/rod06";
        const string MaterialResource = "LakeHelixRod/Rod";
        // The imported take bends down to frame 36, then lifts back to the starting pose at 76.
        const float CastEndOfTake = 35f / 75f;

        GameObject rodPrefab;
        AnimationClip castClip, reelClip, rodClip, importedTake;
        Transform rodDisplay, rodTip, rodGrip;
        Animator rodAnimator;
        PlayableGraph rodGraph;
        AnimationClipPlayable rodMotion;

        internal void ConfigureRod(GameObject prefab, AnimationClip cast, AnimationClip reel)
        {
            rodPrefab = prefab;
            castClip = cast;
            reelClip = reel;
        }

        void BuildRodDisplay()
        {
            bool useImportedRod = !rodPrefab;
            if (useImportedRod) rodPrefab = Resources.Load<GameObject>(RodResource);
            if (!rodPrefab) return;

            rodDisplay = new GameObject("Authored fishing rod").transform;
            rodDisplay.SetParent(transform, false);
            rodDisplay.gameObject.SetActive(false);
            var model = Instantiate(rodPrefab, rodDisplay, false);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (useImportedRod) FitImportedRod(model);
            else
                foreach (var point in model.GetComponentsInChildren<Transform>(true))
                {
                    if (point.name != "RodTip") continue;
                    rodTip = point;
                    break;
                }

            rodAnimator = model.GetComponentInChildren<Animator>(true);
            if (!rodAnimator && (castClip || reelClip || importedTake)) rodAnimator = model.AddComponent<Animator>();
            if (!rodAnimator) return;
            rodAnimator.applyRootMotion = false;
            rodAnimator.fireEvents = false;
            rodAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        void FitImportedRod(GameObject model)
        {
            foreach (var point in model.GetComponentsInChildren<Transform>(true))
            {
                if (point.name == "Bone001") rodGrip = point;
                else if (point.name == "Bone010") rodTip = point;
            }
            if (rodGrip && rodTip)
            {
                Vector3 axis = rodDisplay.InverseTransformVector(rodTip.position - rodGrip.position);
                axis = Vector3.ProjectOnPlane(axis, Vector3.up);
                if (axis.sqrMagnitude > .0001f)
                {
                    var modelRoot = model.transform;
                    modelRoot.localRotation = Quaternion.FromToRotation(axis, Vector3.forward) * modelRoot.localRotation;
                    modelRoot.localScale *= 1.72f / axis.magnitude;
                }
            }

            var finish = Resources.Load<Material>(MaterialResource);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                // The lake simulation draws the live line; the FBX includes a line baked to its demo motion.
                if (renderer.name is "Thread" or "Object002") renderer.enabled = false;
                else if (finish) renderer.sharedMaterial = finish;
            }

            foreach (var clip in Resources.LoadAll<AnimationClip>(RodResource))
            {
                if (clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
                importedTake = clip;
                break;
            }
        }

        Vector3 PoseRodDisplay(Vector3 grip, Vector3 fallbackTip, float elapsed)
        {
            rodDisplay.SetPositionAndRotation(grip, Quaternion.LookRotation(fallbackTip - grip));
            bool reeling = phase is Phase.Reeling or Phase.Landing or Phase.Catch;
            var clip = importedTake ? importedTake : reeling && reelClip ? reelClip : castClip;
            if (clip && rodAnimator) SampleRod(clip, elapsed);
            if (rodGrip) rodDisplay.position += grip - rodGrip.position;
            return rodTip ? rodTip.position : fallbackTip;
        }

        void SampleRod(AnimationClip clip, float elapsed)
        {

            if (!rodGraph.IsValid() || clip != rodClip)
            {
                if (rodGraph.IsValid()) rodGraph.Destroy();
                rodClip = clip;
                rodGraph = PlayableGraph.Create("Fishing rod animation");
                rodGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                rodMotion = AnimationClipPlayable.Create(rodGraph, clip);
                rodMotion.SetSpeed(0);
                AnimationPlayableOutput.Create(rodGraph, "Rod", rodAnimator).SetSourcePlayable(rodMotion);
                rodGraph.Play();
            }

            float progress;
            if (importedTake)
            {
                progress = phase switch
                {
                    Phase.Casting => Mathf.Lerp(0f, CastEndOfTake, elapsed / CastSeconds),
                    Phase.Reeling => Mathf.Lerp(CastEndOfTake, .92f, reelProgress),
                    Phase.Landing => Mathf.Lerp(.92f, 1f, elapsed / ReelSeconds),
                    Phase.Catch => 1f,
                    _ => CastEndOfTake
                };
            }
            else
            {
                progress = phase switch
                {
                    Phase.Casting => elapsed / CastSeconds,
                    Phase.Reeling when reelClip => reelProgress,
                    Phase.Landing when reelClip => 1f,
                    _ => 1f
                };
            }

            rodMotion.SetTime(Mathf.Lerp(0f, Mathf.Max(0f, clip.length - .001f), Mathf.Clamp01(progress)));
            rodGraph.Evaluate(0f);
        }

        void BuildHook()
        {
            var handle = new GameObject("Steel fishing hook");
            hook = handle.transform;
            hook.SetParent(transform, false);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            hookMaterial = lit ? new Material(lit) { color = new Color(.40f, .45f, .49f) } : new Material(material);
            if (lit)
            {
                hookMaterial.SetFloat("_Metallic", .80f);
                hookMaterial.SetFloat("_Smoothness", .78f);
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var bend = new List<Vector2> { new(-.028f, -.014f) };
            for (int i = 0; i <= 30; i++)
            {
                float angle = (180f + 206f * i / 30f) * Mathf.Deg2Rad;
                bend.Add(new Vector2(Mathf.Cos(angle) * .028f, -.072f + Mathf.Sin(angle) * .029f));
            }
            bend.Add(new Vector2(.022f, -.043f));
            AppendWire(bend, .0031f, .00035f, vertices, triangles);
            AppendWire(new[] { new Vector2(.025f, -.054f), new Vector2(.016f, -.063f) },
                .0024f, .0003f, vertices, triangles);

            var eye = new Vector2[25];
            for (int i = 0; i < eye.Length; i++)
            {
                float angle = i * 2f * Mathf.PI / (eye.Length - 1);
                eye[i] = new Vector2(-.028f + .007f * Mathf.Cos(angle), -.008f + .007f * Mathf.Sin(angle));
            }
            AppendWire(eye, .0025f, .0025f, vertices, triangles);

            hookMesh = new Mesh { name = "Smooth barbed hook" };
            hookMesh.SetVertices(vertices);
            hookMesh.SetTriangles(triangles, 0);
            hookMesh.RecalculateNormals();
            hookMesh.RecalculateBounds();
            handle.AddComponent<MeshFilter>().sharedMesh = hookMesh;
            handle.AddComponent<MeshRenderer>().sharedMaterial = hookMaterial;
            leader = MakeLine("Hook leader", 2, .003f, .003f, Color.white);
            leader.transform.SetParent(hook, false);
        }

        static void AppendWire(IReadOnlyList<Vector2> path, float radius, float endRadius,
            List<Vector3> vertices, List<int> triangles)
        {
            const int sides = 12;
            int first = vertices.Count;
            for (int i = 0; i < path.Count; i++)
            {
                Vector2 tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = new Vector3(tangent.y, -tangent.x, 0f);
                float thickness = Mathf.Lerp(radius, endRadius, Mathf.Clamp01((i - path.Count + 4f) / 3f));
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * 2f * Mathf.PI / sides;
                    vertices.Add((Vector3)path[i] + (side * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle)) * thickness);
                    if (i == path.Count - 1) continue;
                    int a = first + i * sides + j;
                    int b = first + i * sides + (j + 1) % sides;
                    triangles.Add(a);
                    triangles.Add(a + sides);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(a + sides);
                    triangles.Add(b + sides);
                }
            }
        }

        void PrepareCatchVisual()
        {
            ClearCatchVisual();
            if (fishModels == null || fishModels.Length == 0) return;
            int index = species % fishModels.Length;
            if (!fishModels[index]) index = System.Array.FindIndex(fishModels, model => model);
            if (index < 0) return;
            var prefab = fishModels[index];
            if (!prefab) return;

            catchVisual = new GameObject("Hooked Lake Helix fish").transform;
            catchVisual.SetParent(transform, false);
            var model = Instantiate(prefab, catchVisual, false);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                ClearCatchVisual();
                return;
            }

            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (size > .001f)
            {
                model.transform.position += catchVisual.position - bounds.center;
                catchVisual.localScale = Vector3.one * (Mathf.Clamp(.38f + weight * .09f, .43f, 1.05f) / size);
            }

            if (fishAnimations == null || index >= fishAnimations.Length || !fishAnimations[index]) return;
            var animator = model.GetComponentInChildren<Animator>() ?? model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            swimGraph = PlayableGraph.Create("Hooked fish");
            var swim = AnimationClipPlayable.Create(swimGraph, fishAnimations[index]);
            swim.SetSpeed(2f);
            AnimationPlayableOutput.Create(swimGraph, "Fish", animator).SetSourcePlayable(swim);
            swimGraph.Play();
        }

        void PoseCatchVisual(float elapsed)
        {
            leader.SetPosition(0, bobber.position);
            leader.SetPosition(1, hook.TransformPoint(new Vector3(-.028f, 0f, 0f)));
            if (!catchVisual) return;
            float pulse = Mathf.Sin(elapsed * 16f);
            catchVisual.SetPositionAndRotation(hook.position - Vector3.up * .19f,
                transform.rotation * Quaternion.Euler(12f * pulse, 28f * pulse, 67f + 16f * pulse));
        }

        void ClearCatchVisual()
        {
            if (swimGraph.IsValid()) swimGraph.Destroy();
            if (!catchVisual) return;
            catchVisual.gameObject.SetActive(false);
            Destroy(catchVisual.gameObject);
            catchVisual = null;
        }

        void ReleaseTackle()
        {
            ClearCatchVisual();
            if (rodGraph.IsValid()) rodGraph.Destroy();
            if (hookMesh) Destroy(hookMesh);
            if (hookMaterial) Destroy(hookMaterial);
        }
    }
}
