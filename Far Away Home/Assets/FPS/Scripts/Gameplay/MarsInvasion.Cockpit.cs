using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        GameObject freeCockpit;
        Renderer[] freeHull;
        bool freeCockpitActive;
        float freeNear;

        void SetupFreeCockpit()
        {
            freeNear=cinema.nearClipPlane;
            freeHull=freeJet.GetComponentsInChildren<Renderer>(true);
            var prefab=Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            if (!prefab) return;
            freeCockpit=Instantiate(prefab,freeJet,false);
            freeCockpit.transform.localPosition=new Vector3(0,1.19f,.48f);
            foreach(var collider in freeCockpit.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            freeCockpit.SetActive(false);
        }

        void SetFreeCockpit(bool active)
        {
            freeCockpitActive=active && freeCockpit;
            if (freeCockpit) freeCockpit.SetActive(freeCockpitActive);
            if (freeHull!=null)
                foreach (var mesh in freeHull) if (mesh) mesh.enabled=!freeCockpitActive;
            if (cinema) cinema.nearClipPlane=freeCockpitActive ? .044f : freeNear;
        }

        void UpdateFreeCamera(Keyboard keys,Gamepad pad,Vector3 chase,Quaternion rotation)
        {
            bool toggle=keys?.vKey.wasPressedThisFrame==true || (freeInSpace ?
                pad?.dpad.left.wasPressedThisFrame==true : pad?.buttonNorth.wasPressedThisFrame==true);
            if (toggle && !carrierPiloting) SetFreeCockpit(!freeCockpitActive);
            if (freeCockpitActive && !carrierPiloting && freeCockpit)
            {
                SetRenderLayer(freeCockpit.transform,freeJet.gameObject.layer);
                cinema.transform.SetPositionAndRotation(freeCockpit.transform.position,freeJet.rotation);
                cinema.fieldOfView=Mathf.Lerp(cinema.fieldOfView,72f,1f-Mathf.Exp(-8f*Time.deltaTime));
                return;
            }
            cinema.transform.SetPositionAndRotation(chase,rotation);
        }

        readonly RaycastHit[] flightHits=new RaycastHit[48];
        readonly List<MeshRenderer> flightSurfaces=new();
        readonly List<MeshCollider> temporaryFlightColliders=new();
        Bounds flightHull;

        void CacheFlightObstacles()
        {
            ClearFlightObstacles();
            if (!TryGetModelBounds(freeJet,out flightHull)) flightHull=new Bounds(Vector3.zero,new Vector3(6,2,7));
            foreach (var surface in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (surface.transform.IsChildOf(freeJet) || surface.bounds.size.y<5f ||
                    surface.GetComponent<Collider>() || surface.GetComponentInParent<Rigidbody>()) continue;
                var name=surface.name.ToLowerInvariant();
                if (name.Contains("tower core") || name.Contains("mountain") || name.Contains("canyon") ||
                    name.Contains("cliff") || name.Contains("rock formation") || name.Contains("skyscraper") ||
                    name.Contains("building") || name.Contains("terrain") || name.StartsWith("marsdetailchunk_") ||
                    name.StartsWith("mesa") || name=="terraces" || name.Contains("sandstone") ||
                    name.Contains("plateau") || name.Contains("ridge") || name.Contains("butte") ||
                    name.Contains("spire") || name.Contains("skyscraper") || name.Contains("apartment"))
                    flightSurfaces.Add(surface);
            }
        }

        void ClearFlightObstacles()
        {
            foreach (var collider in temporaryFlightColliders) if (collider) Destroy(collider);
            temporaryFlightColliders.Clear();
            flightSurfaces.Clear();
        }

        bool SweepFlight(Transform craft,Vector3 travel,out RaycastHit obstacle)
        {
            obstacle=default;
            if (travel.sqrMagnitude<.0001f) return false;
            var center=craft.TransformPoint(flightHull.center);
            var extents=carrierPiloting ? Vector3.one*5f : Vector3.Scale(flightHull.extents,new Vector3(.84f,.72f,.88f));
            var path=new Bounds(center,Vector3.one*extents.magnitude*2f);
            path.Encapsulate(center+travel);
            path.Expand(3f);
            for(int i=flightSurfaces.Count-1;i>=0;i--)
            {
                var surface=flightSurfaces[i];
                if (!surface) { flightSurfaces.RemoveAt(i); continue; }
                if (!surface.enabled || !surface.bounds.Intersects(path) || !surface.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                flightSurfaces.RemoveAt(i);
                if (surface.GetComponent<Collider>()) continue;
                var collider=surface.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh=filter.sharedMesh;
                temporaryFlightColliders.Add(collider);
            }
            int count=Physics.BoxCastNonAlloc(center,extents,travel.normalized,flightHits,craft.rotation,
                travel.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float closest=float.PositiveInfinity;
            for (int i=0;i<count;i++)
            {
                var hit=flightHits[i];
                if (!hit.collider || hit.distance>=closest || hit.transform.IsChildOf(craft) ||
                    hit.transform.IsChildOf(player.transform)) continue;
                closest=hit.distance;
                obstacle=hit;
            }
            return obstacle.collider;
        }
        const float BoltSpeed = 210f;
        Skybox sceneSky;
        Material previousSky;
        float streetNear;
        GameObject waspCockpit;
        Renderer[] interceptorHullRenderers;
        bool cockpitView, cockpitAvailable;
        Bounds enemyFlightBounds;
        Vector3 enemyVelocity;
        float hitFlashUntil;

        void ApplyMarsSky()
        {
            // Let the surface camera use the live weather sky in both Editor and builds.
            if (cinema) cinema.clearFlags = CameraClearFlags.Skybox;
            if (player && player.PlayerCamera && player.PlayerCamera.TryGetComponent<Skybox>(out var overrideSky) &&
                (!overrideSky.material || !overrideSky.material.shader.isSupported ||
                overrideSky.material.shader.name == "Hidden/InternalErrorShader"))
                overrideSky.enabled = false;
        }

        void ApplySpaceSky()
        {
            if (!cinema) return;
            sceneSky = cinema.GetComponent<Skybox>();
            previousSky = sceneSky && sceneSky.enabled ? sceneSky.material : null;
            streetNear = cinema.nearClipPlane;
            var space = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
            if (!space) return;
            if (!sceneSky) sceneSky = cinema.gameObject.AddComponent<Skybox>();
            sceneSky.material = space;
            sceneSky.enabled = true;
            cinema.clearFlags = CameraClearFlags.Skybox;
        }

        void RestoreStreetSky()
        {
            if (cinema) cinema.nearClipPlane = streetNear;
            if (!sceneSky) return;
            sceneSky.material = previousSky;
            sceneSky.enabled = previousSky && previousSky.shader.isSupported;
        }

        void FitInterceptorView()
        {
            interceptorHullRenderers = leadJet.GetComponentsInChildren<Renderer>(true);
            var cockpitPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            cockpitAvailable = cockpitPrefab != null;
            if (cockpitAvailable)
            {
                waspCockpit = Instantiate(cockpitPrefab, leadJet, false);
                waspCockpit.transform.localPosition = new Vector3(0f, 1.19f, .48f);
                SetRenderLayer(waspCockpit.transform, urbanSortie ? leadJet.gameObject.layer : OrbitalLayer);
            }

            CacheEnemyFlightBounds();
            SetCockpitMode(false);
        }

        void SetCockpitMode(bool enabled)
        {
            cockpitView = enabled && cockpitAvailable && waspCockpit;
            if (waspCockpit) waspCockpit.SetActive(cockpitView);
            if (interceptorHullRenderers != null)
                foreach (var mesh in interceptorHullRenderers) if (mesh) mesh.enabled = !cockpitView;
            if (!cinema) return;
            cinema.fieldOfView = cockpitView ? 72f : 63f;
            cinema.nearClipPlane = cockpitView ? .044f : streetNear;
        }

        void CacheEnemyFlightBounds()
        {
            enemyFlightBounds = new Bounds(Vector3.up, Vector3.one * 5f);
            bool found = false;
            foreach (var mesh in enemyJet.GetComponentsInChildren<MeshRenderer>())
            {
                var b = mesh.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var local = enemyJet.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                    if (!found)
                    {
                        enemyFlightBounds = new Bounds(local, Vector3.zero);
                        found = true;
                    }
                    else enemyFlightBounds.Encapsulate(local);
                }
            }
        }

        Vector3 EnemyFlightCenter => enemyJet.TransformPoint(enemyFlightBounds.center);

        bool EnemyHullHit(Vector3 from, Vector3 to)
        {
            var radii = enemyFlightBounds.extents + new Vector3(.7f, .57f, .7f);
            var inverse = new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z);
            return SegmentHits(
                Vector3.Scale(enemyJet.InverseTransformPoint(from) - enemyFlightBounds.center, inverse),
                Vector3.Scale(enemyJet.InverseTransformPoint(to) - enemyFlightBounds.center, inverse),
                Vector3.zero, 1f);
        }

        Vector3 InterceptPoint(Vector3 muzzle)
        {
            var relative = EnemyFlightCenter - muzzle;
            float a = enemyVelocity.sqrMagnitude - BoltSpeed * BoltSpeed;
            float b = 2f * Vector3.Dot(relative, enemyVelocity);
            float c = relative.sqrMagnitude;
            float d = b * b - 4f * a * c;
            float t = a < -.001f && d >= 0f ? (-b - Mathf.Sqrt(d)) / (2f * a) : relative.magnitude / BoltSpeed;
            return EnemyFlightCenter + enemyVelocity * Mathf.Clamp(t, 0f, 1.5f);
        }

        Vector3 PlayerAim(Vector3 muzzle)
        {
            var ray = cinema.ViewportPointToRay(new Vector3(.5f, .5f));
            float depth = Mathf.Clamp(Vector3.Dot(EnemyFlightCenter - ray.origin, ray.direction), 22f, 235f);
            var normalShot = (ray.GetPoint(depth) - muzzle).normalized;
            var intercept = InterceptPoint(muzzle);
            var assisted = (intercept - muzzle).normalized;
            var visible = cinema.WorldToViewportPoint(intercept);
            if (visible.z <= 0f || Vector3.Angle(ray.direction, intercept - ray.origin) > 9.5f) return normalShot;
            return assisted;
        }

        void DrawFlightReticle(float w, float h)
        {
            var aim = cinema.WorldToScreenPoint(InterceptPoint(leadJet.position + leadJet.forward * 4.9f + leadJet.up * .66f));
            if (aim.z > 0f && aim.x > 20 && aim.x < w - 20 && aim.y > 70 && aim.y < h - 75)
                GUI.Label(new Rect(aim.x - 16, h - aim.y - 16, 32, 32), "◇", caption);
            GUI.Label(new Rect(w * .5f - 16, h * .5f - 16, 32, 32), Time.unscaledTime < hitFlashUntil ? "×" : "+", caption);
        }
    }
}
