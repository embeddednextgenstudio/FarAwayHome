using System;
using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    internal sealed class ShipPosterCollection : MonoBehaviour
    {
        internal readonly struct Design
        {
            public readonly string Id, Title, Resource;
            public Design(string id, string title, string resource)
            {
                Id = id;
                Title = title;
                Resource = resource;
            }
        }

        internal static readonly Design[] Catalog =
        {
            new("shore-leave", "Shore Leave", "OrbitalPrisonShoreLeave"),
            new("neon-afterhours", "Neon Afterhours", "OrbitalPrisonPosters/Neon Afterhours"),
            new("rocket-racing", "Rocket Racing", "OrbitalPrisonPosters/Rocket Racing"),
            new("zero-g-cabaret", "Zero G Cabaret", "OrbitalPrisonPosters/Zero G Cabaret"),
        };

        [Serializable]
        internal sealed class State
        {
            public List<string> collected = new();
            public List<Placement> mounted = new();
        }

        [Serializable]
        internal sealed class Placement
        {
            public string id;
            public Vector3 center, normal;
        }

        const string PreviewKey = "FarAwayHome.StandalonePrison.Posters.v1";
        const float Height = .74f, Reach = 3.1f, Offset = .018f;
        readonly Dictionary<string, Transform> hung = new();
        readonly Dictionary<string, Texture2D> textures = new();
        readonly Dictionary<string, Material> paper = new();
        State data = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        PlayerInputHandler input;
        Transform ship, ghost;
        Material ghostMaterial;
        string selectedPoster;
        bool standalonePrison;

        internal State Data => data;
        internal bool OnShip => ship && ship.gameObject.scene.isLoaded;
        internal bool Has(string id) => data.collected.Contains(id);
        internal bool IsMounted(string id) => data.mounted.Exists(p => p.id == id);

        internal static ShipPosterCollection Ensure(PlayerCharacterController traveler, FreeRoamSession owner,
            bool standalone = false)
        {
            if (!traveler) return null;
            if (!traveler.TryGetComponent<ShipPosterCollection>(out var collection))
                collection = traveler.gameObject.AddComponent<ShipPosterCollection>();
            collection.player = traveler;
            if (owner) collection.session = owner;
            if (standalone && !collection.session && !collection.standalonePrison)
            {
                collection.standalonePrison = true;
                try
                {
                    if (PlayerPrefs.HasKey(PreviewKey))
                        collection.Restore(JsonUtility.FromJson<State>(PlayerPrefs.GetString(PreviewKey)));
                }
                catch (ArgumentException) { }
            }
            return collection;
        }

        internal void Restore(State saved)
        {
            data = new State();
            foreach (var id in saved?.collected ?? new List<string>())
                if (TryDesign(id, out _) && !Has(id)) data.collected.Add(id);
            foreach (var post in saved?.mounted ?? new List<Placement>())
                if (post != null && Has(post.id) && !IsMounted(post.id) && post.center.sqrMagnitude < 20000f &&
                    post.normal.sqrMagnitude > .98f && post.normal.sqrMagnitude < 1.02f &&
                    Mathf.Abs(post.normal.y) < .15f)
                    data.mounted.Add(post);
            CancelPlacement();
            RebuildMounted();
        }

        internal bool Collect(string id)
        {
            if (!TryDesign(id, out _) || Has(id)) return false;
            data.collected.Add(id);
            Persist();
            return true;
        }

        internal static bool TryDesign(string id, out Design design)
        {
            foreach (var entry in Catalog)
                if (entry.Id == id)
                {
                    design = entry;
                    return true;
                }
            design = default;
            return false;
        }

        internal Texture2D TextureFor(Design design)
        {
            if (!textures.TryGetValue(design.Id, out var texture))
            {
                texture = Resources.Load<Texture2D>(design.Resource);
                textures.Add(design.Id, texture);
            }
            return texture;
        }

        internal void Board(Transform deck)
        {
            if (!deck || ship == deck) return;
            CancelPlacement();
            ship = deck;
            input = player.GetComponent<PlayerInputHandler>();
            if (input)
                input.RegisterContextInteraction(this, transform, "Hang selected poster", Reach + 1f, 64,
                    () => TryPlacement(out _, out _), HangSelected, requiresFocus: false, useOnPress: true);
            RebuildMounted();
        }

        internal bool SelectForPlacement(string id)
        {
            if (!OnShip || !input || !Has(id) || IsMounted(id) ||
                !TryDesign(id, out var design) || !TextureFor(design)) return false;
            selectedPoster = id;
            return true;
        }

        void Update()
        {
            if (selectedPoster == null) return;
            if (!OnShip || !player || player.IsDead ||
                Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonEast.wasPressedThisFrame == true)
            {
                CancelPlacement();
                return;
            }

            if (FieldTerminal.CapturesInput || PhotoMode.IsActive || Time.timeScale <= 0 ||
                !TryPlacement(out var center, out var normal) || !TryDesign(selectedPoster, out var design))
            {
                if (ghost) ghost.gameObject.SetActive(false);
                return;
            }
            if (!ghost)
            {
                ghost = MakeQuad("Poster placement preview", ship);
                ghostMaterial = MakeMaterial("Poster placement preview", TextureFor(design), transparent: true);
                if (!ghostMaterial) { CancelPlacement(); return; }
                ghost.GetComponent<Renderer>().sharedMaterial = ghostMaterial;
            }
            ghostMaterial.mainTexture = TextureFor(design);
            ghost.localScale = new Vector3(Width(design), Height, 1f);
            ghost.SetPositionAndRotation(center + normal * (Offset + .009f), FaceRoom(normal));
            ghost.gameObject.SetActive(true);
        }

        bool TryPlacement(out Vector3 center, out Vector3 normal)
        {
            center = normal = default;
            if (!OnShip || !player || player.IsDead || !player.PlayerCamera || !TryDesign(selectedPoster, out var design) ||
                !Has(design.Id) || IsMounted(design.Id) || !TextureFor(design)) return false;
            var camera = player.PlayerCamera.transform;
            if (!Physics.Raycast(camera.position, camera.forward, out var hit, Reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !hit.collider.transform.IsChildOf(ship) || !IsDeckWall(hit.collider.transform) ||
                Mathf.Abs(hit.normal.y) > .06f) return false;

            var rotation = FaceRoom(hit.normal);
            var right = rotation * Vector3.right;
            var up = rotation * Vector3.up;
            float width = Width(design);
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                Vector3 edge = hit.point + right * (x * (width * .5f + .035f)) +
                    up * (y * (Height * .5f + .035f));
                if (!Physics.Raycast(edge + hit.normal * .075f, -hit.normal, out var corner, .15f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    corner.collider != hit.collider || Vector3.Dot(corner.normal, hit.normal) < .99f ||
                    Mathf.Abs(Vector3.Dot(corner.point - hit.point, hit.normal)) > .016f) return false;
            }
            foreach (var mounted in data.mounted)
            {
                if (!TryDesign(mounted.id, out var other)) continue;
                Vector3 delta = ship.TransformPoint(mounted.center) - hit.point;
                if (Vector3.Dot(ship.TransformDirection(mounted.normal), hit.normal) > .98f &&
                    Mathf.Abs(Vector3.Dot(delta, hit.normal)) < .06f &&
                    Mathf.Abs(Vector3.Dot(delta, right)) < (Width(other) + width) * .5f + .025f &&
                    Mathf.Abs(Vector3.Dot(delta, up)) < Height + .025f) return false;
            }

            center = hit.point;
            normal = hit.normal;
            return true;
        }

        bool IsDeckWall(Transform surface)
        {
            // The deck's rendered wall and its "Collision" object are siblings under the wall assembly.
            for (var part = surface; part && part != ship; part = part.parent)
                if (part.name is "Pressure wall" or "Aft pressure wall" or "Bridge pressure wall" or
                    "Corridor wall segment" or "Aft end bulkhead") return true;
            return false;
        }

        static Quaternion FaceRoom(Vector3 normal) => Quaternion.LookRotation(-normal, Vector3.up);

        float Width(Design design)
        {
            var texture = TextureFor(design);
            return texture ? Height * Mathf.Clamp(texture.width / (float)texture.height, .40f, 1.65f) : .49f;
        }

        void HangSelected()
        {
            if (!TryPlacement(out var center, out var normal) || !TryDesign(selectedPoster, out var design)) return;
            var mounted = new Placement
            {
                id = design.Id,
                center = ship.InverseTransformPoint(center),
                normal = ship.InverseTransformDirection(normal),
            };
            if (!ShowMounted(mounted, design)) return;
            data.mounted.Add(mounted);
            CancelPlacement();
            Persist();
        }

        void RebuildMounted()
        {
            foreach (var poster in hung.Values)
                if (poster) Destroy(poster.gameObject);
            hung.Clear();
            if (!OnShip) return;
            foreach (var mount in data.mounted)
                if (TryDesign(mount.id, out var design)) ShowMounted(mount, design);
        }

        bool ShowMounted(Placement mount, Design design)
        {
            var texture = TextureFor(design);
            if (!texture) return false;
            if (!paper.TryGetValue(design.Id, out var finish))
            {
                finish = MakeMaterial(design.Title + " poster paper", texture, transparent: false);
                if (!finish) return false;
                paper.Add(design.Id, finish);
            }
            var sheet = MakeQuad(design.Title + " · hung poster", ship);
            var normal = ship.TransformDirection(mount.normal);
            sheet.SetPositionAndRotation(ship.TransformPoint(mount.center) + normal * Offset, FaceRoom(normal));
            sheet.localScale = new Vector3(Width(design), Height, 1f);
            sheet.GetComponent<Renderer>().sharedMaterial = finish;
            hung.Add(mount.id, sheet);
            if (input)
                input.RegisterContextInteraction(sheet, sheet, "Take down " + design.Title, Reach + .7f, 62,
                    () => selectedPoster == null && LookingAt(sheet), () => TakeDown(mount, sheet),
                    requiresFocus: false, useOnPress: true);
            return true;
        }

        void TakeDown(Placement mount, Transform sheet)
        {
            if (!data.mounted.Remove(mount)) return;
            hung.Remove(mount.id);
            Destroy(sheet.gameObject);
            Persist();
        }

        bool LookingAt(Transform sheet)
        {
            if (!sheet || !OnShip || !player.PlayerCamera) return false;
            var camera = player.PlayerCamera.transform;
            var ray = new Ray(camera.position, camera.forward);
            if (Vector3.Dot(ray.direction, sheet.forward) <= 0f ||
                !new Plane(-sheet.forward, sheet.position).Raycast(ray, out float distance) || distance > Reach)
                return false;
            var local = sheet.InverseTransformPoint(ray.GetPoint(distance));
            return Mathf.Abs(local.x) <= .51f && Mathf.Abs(local.y) <= .51f &&
                !Physics.Raycast(ray, distance - .025f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        static Transform MakeQuad(string label, Transform parent)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Quad);
            item.name = label;
            item.transform.SetParent(parent, false);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = item.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return item.transform;
        }

        Material MakeMaterial(string label, Texture2D texture, bool transparent)
        {
            var shader = Shader.Find(transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (!shader) return null;
            var material = new Material(shader) { name = label, mainTexture = texture };
            if (transparent)
            {
                material.color = new Color(.86f, .95f, 1, .58f);
                material.SetFloat("_Surface", 1f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_Smoothness", .12f);
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", texture);
                material.SetColor("_EmissionColor", Color.white * .18f);
            }
            return material;
        }

        void CancelPlacement()
        {
            selectedPoster = null;
            if (ghost) Destroy(ghost.gameObject);
            if (ghostMaterial) Destroy(ghostMaterial);
            ghost = null;
            ghostMaterial = null;
        }

        void Persist()
        {
            if (session) session.SaveNow();
            else if (standalonePrison)
            {
                PlayerPrefs.SetString(PreviewKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }
        }

        void OnGUI()
        {
            if (!OnShip || !input || !player || player.IsDead || Time.timeScale <= 0 ||
                FieldTerminal.CapturesInput || PhotoMode.IsActive || !input.CanProcessInput()) return;
            string key = input.BindingName(UnifiedControl.Interact, input.UsesGamepad);
            if (selectedPoster != null)
                ReadableGameText.DrawNotice(ghost && ghost.gameObject.activeSelf
                    ? key + " · Hang poster     Esc / B · Cancel" : "Aim at a clear section of ship wall     Esc / B · Cancel", .76f);
            else
                foreach (var sheet in hung.Values)
                    if (sheet && input.OwnsContextInteraction(sheet))
                    {
                        ReadableGameText.DrawNotice(key + " · Take down poster", .76f);
                        break;
                    }
        }

        void OnDestroy()
        {
            CancelPlacement();
            foreach (var poster in hung.Values)
                if (poster) Destroy(poster.gameObject);
            foreach (var material in paper.Values)
                if (material) Destroy(material);
        }
    }
}
