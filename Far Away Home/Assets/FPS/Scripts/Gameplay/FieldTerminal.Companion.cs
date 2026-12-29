using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        readonly List<CompanionBedSleep> visibleCompanions = new();
        readonly List<Mesh> previewBakedMeshes = new();
        static readonly string[] CompanionActions = { "Uniform", "Casual outfit", "Commands", "Companion designer" };
        Transform companionStudio, companionTurntable;
        Camera companionStudioCamera;
        RenderTexture companionFullBodyImage;
        int companionIndex, companionAction;
        float companionPreviewYaw, rebuildCompanionAt;
        string companionMenuMessage;
        bool companionRefreshPending;
        bool CanCallNaomi => FreeRoamSession.MissionThreeComplete &&
            FindAnyObjectByType<FreeRoamSession>() is { MoonMission: null };

        void CallNaomi()
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!CarrierCrewContact.CallNaomi(session, out companionMenuMessage)) return;
            SetPage(Page.Closed);
            session.Notify(companionMenuMessage);
        }
        CompanionBedSleep ViewedCompanion => companionIndex >= 0 && companionIndex < visibleCompanions.Count
            ? visibleCompanions[companionIndex] : null;

        internal void OpenCompanionMenu()
        {
            visibleCompanions.Clear();
            var active = CompanionBedSleep.CommandOwner;
            var nearby = NearbyAlly();
            var primary = CompanionComputer ? CompanionComputer.DefaultCompanion : null;
            Add(active);
            Add(nearby);
            Add(primary);
            foreach (var candidate in CompanionBedSleep.ActiveResidents.Where(actor => actor).OrderBy(actor => actor.CompanionName))
                Add(candidate);
            companionIndex = 0;
            companionAction = 0;
            companionPreviewYaw = 0f;
            companionMenuMessage = null;
            SetPage(Page.Companion);
            RequestCompanionPreview(0f);

            void Add(CompanionBedSleep candidate)
            {
                if (candidate && candidate.gameObject.activeInHierarchy && !candidate.IsSeparated &&
                    !visibleCompanions.Contains(candidate)) visibleCompanions.Add(candidate);
            }
        }

        void UpdateCompanionMenu()
        {
            var pad = Gamepad.current;
            var keys = Keyboard.current;
            if (CanCallNaomi && (pad?.buttonNorth.wasPressedThisFrame == true || keys?.nKey.wasPressedThisFrame == true))
            {
                CallNaomi();
                return;
            }
            if (pad?.buttonEast.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true)
            {
                SetPage(Page.Hub);
                return;
            }
            if (pad?.dpad.left.wasPressedThisFrame == true || keys?.leftArrowKey.wasPressedThisFrame == true) ChangeCompanion(-1);
            if (pad?.dpad.right.wasPressedThisFrame == true || keys?.rightArrowKey.wasPressedThisFrame == true) ChangeCompanion(1);
            int move = (pad?.dpad.down.wasPressedThisFrame == true || keys?.downArrowKey.wasPressedThisFrame == true ? 1 : 0) -
                       (pad?.dpad.up.wasPressedThisFrame == true || keys?.upArrowKey.wasPressedThisFrame == true ? 1 : 0);
            companionAction = Mathf.Clamp(companionAction + move, 0, CompanionActions.Length - 1);
            if (pad?.buttonSouth.wasPressedThisFrame == true || keys?.enterKey.wasPressedThisFrame == true)
                UseCompanionAction(companionAction);
        }

        void ChangeCompanion(int direction)
        {
            if (visibleCompanions.Count < 2) return;
            companionIndex = (companionIndex + direction + visibleCompanions.Count) % visibleCompanions.Count;
            companionMenuMessage = null;
            RequestCompanionPreview(0f);
        }

        void UseCompanionAction(int action)
        {
            var ally = ViewedCompanion;
            if (action < 2)
            {
                if (!ally) { companionMenuMessage = "No companion is available."; return; }
                if (MarsInvasion.PreventsRest(Player.transform.position))
                { companionMenuMessage = "Change outfits after combat."; return; }
                var economy = FreeRoamEconomy.Instance;
                if (action == 1 && (!economy || !economy.Data.ownAllyClothes))
                { companionMenuMessage = "Buy the casual outfit at a wardrobe shop first."; return; }
                if (!ally.ApplyPurchasedOutfit(action))
                { companionMenuMessage = "This model has no compatible outfit in that slot."; return; }
                if (economy)
                {
                    economy.Data.allyOutfit = action;
                    economy.ClearStoreAllyOutfit(ally);
                    FindAnyObjectByType<FreeRoamSession>()?.SaveNow();
                }
                companionMenuMessage = $"{ally.CompanionName} equipped {CompanionActions[action].ToLowerInvariant()}.";
                RequestCompanionPreview(.38f);
                return;
            }

            if (action == 3) { ActivateHubItem(10); return; }
            if (!ally || (ally.transform.position - Player.transform.position).sqrMagnitude > 8.5f * 8.5f)
            { companionMenuMessage = "Move closer to give commands."; return; }
            SetPage(Page.Closed);
            ally.OpenUnifiedCommands();
        }

        void DrawCompanionMenu()
        {
            var ally = ViewedCompanion;
            FillMap(new Rect(34, 98, 488, 466), new Color(.036f, .095f, .13f));
            if (companionFullBodyImage && ally)
                GUI.DrawTexture(new Rect(38, 102, 480, 458), companionFullBodyImage, ScaleMode.ScaleToFit);
            else GUI.Label(new Rect(66, 117, 430, 120), ally ? "Preparing full-body preview…" : "No active companion", body);
            if (GUI.Button(new Rect(38, 575, 65, 40), "‹", button)) ChangeCompanion(-1);
            if (GUI.Button(new Rect(457, 575, 65, 40), "›", button)) ChangeCompanion(1);
            if (GUI.Button(new Rect(173, 575, 207, 40), "Turn preview", button))
            {
                companionPreviewYaw += 32f;
                RequestCompanionPreview(0f);
            }
            GUI.Label(new Rect(557, 108, 376, 46), ally ? ally.CompanionName : "Companions", title);
            var health = ally ? ally.GetComponent<Health>() : null;
            if (health) GUI.Label(new Rect(561, 155, 389, 32), $"Health {health.CurrentHealth:0} / {health.MaxHealth:0}", body);
            GUI.Label(new Rect(561, 205, 355, 35), "OUTFITS & ACTIONS", body);
            for (int i = 0; i < CompanionActions.Length; i++)
                if (GUI.Button(new Rect(557, 245 + i * 58, 380, 49), CompanionActions[i], i == companionAction ? selected : button))
                {
                    companionAction = i;
                    UseCompanionAction(i);
                    break;
                }
            GUI.Label(new Rect(560, 494, 389, 69), companionMenuMessage ?? "Left / right · Companion\nUp / down · Options     A / Enter · Select", body);
            if (CanCallNaomi && GUI.Button(new Rect(557, 573, 380, 44), "Call Naomi    ·    N / Y", button))
                CallNaomi();
        }

        void RequestCompanionPreview(float delay)
        {
            companionRefreshPending = true;
            rebuildCompanionAt = Time.unscaledTime + delay;
        }

        void UpdateCompanionPreview()
        {
            if (page != Page.Companion || !companionRefreshPending || Time.unscaledTime < rebuildCompanionAt) return;
            var ally = ViewedCompanion;
            if (!ally) { DisposeCompanionPreview(); return; }
            if (!companionStudio)
            {
                companionStudio = new GameObject("Companion wardrobe studio").transform;
                companionStudio.SetParent(transform, true);
                companionStudio.SetPositionAndRotation(new Vector3(0, -49000f, 0), Quaternion.identity);
                companionFullBodyImage = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
                companionFullBodyImage.Create();
                companionStudioCamera = new GameObject("Companion wardrobe camera").AddComponent<Camera>();
                companionStudioCamera.transform.SetParent(companionStudio, false);
                companionStudioCamera.enabled = false;
                companionStudioCamera.clearFlags = CameraClearFlags.SolidColor;
                companionStudioCamera.backgroundColor = new Color(.036f, .095f, .13f);
                companionStudioCamera.cullingMask = 1 << PreviewLayer;
                companionStudioCamera.orthographic = true;
                companionStudioCamera.nearClipPlane = .1f;
                companionStudioCamera.farClipPlane = 9f;
                AddWardrobeLight("Key", new Vector3(28, 195, 0), 1.4f);
                AddWardrobeLight("Fill", new Vector3(22, -25, 0), .85f);
            }

            if (companionTurntable)
            {
                companionTurntable.gameObject.SetActive(false);
                Destroy(companionTurntable.gameObject);
            }
            foreach (var mesh in previewBakedMeshes) if (mesh) Destroy(mesh);
            previewBakedMeshes.Clear();
            companionTurntable = new GameObject("Current outfit snapshot").transform;
            companionTurntable.SetParent(companionStudio, false);
            var weapon = ally.GetComponent<MainHubFemaleSoldierCompanion>()?.VisibleWeapon;
            var bounds = new Bounds();
            bool hasMesh = false;
            var propertyBlock = new MaterialPropertyBlock();

            foreach (var renderer in ally.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || (weapon && renderer.transform.IsChildOf(weapon.transform))) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh)
                {
                    if (skinned.sharedMesh.bindposeCount > 0 && skinned.sharedMesh.bindposeCount != skinned.bones.Length)
                        continue;
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    previewBakedMeshes.Add(mesh);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    mesh = filter.sharedMesh;
                else continue;
                if (mesh.vertexCount == 0) continue;
                var relative = ally.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var item = new GameObject(renderer.name);
                item.layer = PreviewLayer;
                item.transform.SetParent(companionTurntable, false);
                item.transform.SetLocalPositionAndRotation(relative.GetColumn(3), relative.rotation);
                item.transform.localScale = relative.lossyScale;
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = item.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                renderer.GetPropertyBlock(propertyBlock);
                if (!propertyBlock.isEmpty) copy.SetPropertyBlock(propertyBlock);
                for (int slot = 0; slot < copy.sharedMaterials.Length; slot++)
                {
                    propertyBlock.Clear();
                    renderer.GetPropertyBlock(propertyBlock, slot);
                    if (!propertyBlock.isEmpty) copy.SetPropertyBlock(propertyBlock, slot);
                }
                if (hasMesh) bounds.Encapsulate(copy.bounds);
                else { bounds = copy.bounds; hasMesh = true; }
            }

            if (!hasMesh)
            {
                rebuildCompanionAt = Time.unscaledTime + .8f;
                return;
            }
            companionRefreshPending = false;
            Vector3 center = companionStudio.InverseTransformPoint(bounds.center);
            var spin = Quaternion.Euler(0f, companionPreviewYaw, 0f);
            companionTurntable.SetLocalPositionAndRotation(center - spin * center, spin);
            Vector3 focus = companionStudio.TransformPoint(center);
            companionStudioCamera.transform.position = focus + companionStudio.forward * 4.4f;
            companionStudioCamera.transform.LookAt(focus);
            companionStudioCamera.orthographicSize = Mathf.Max(.35f,
                Mathf.Max(bounds.extents.y, Mathf.Max(bounds.extents.x, bounds.extents.z)) * 1.13f);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = companionFullBodyImage };
            RenderPipeline.SubmitRenderRequest(companionStudioCamera, request);
        }

        void AddWardrobeLight(string label, Vector3 rotation, float intensity)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(companionStudio, false);
            lamp.transform.localRotation = Quaternion.Euler(rotation);
            lamp.type = LightType.Directional;
            lamp.cullingMask = 1 << PreviewLayer;
            lamp.intensity = intensity;
        }

        void DisposeCompanionPreview()
        {
            companionRefreshPending = false;
            foreach (var mesh in previewBakedMeshes) if (mesh) Destroy(mesh);
            previewBakedMeshes.Clear();
            if (companionStudio) Destroy(companionStudio.gameObject);
            if (companionFullBodyImage)
            {
                companionFullBodyImage.Release();
                Destroy(companionFullBodyImage);
            }
            companionFullBodyImage = null;
            companionStudio = companionTurntable = null;
            companionStudioCamera = null;
        }
    }
}
