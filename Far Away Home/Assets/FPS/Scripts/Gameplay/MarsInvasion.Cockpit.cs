using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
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

        void ApplyEditorMarsSky()
        {
#if UNITY_EDITOR
            const string path = "Assets/ThirdParty/WorldAdditions/Editor/NonCommercialReferences/perseverance-mars-panorama/Perseverance Editor Sky.mat";
            var mars = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mars && cinema)
            {
                sceneSky = cinema.gameObject.AddComponent<Skybox>();
                sceneSky.material = mars;
                cinema.clearFlags = CameraClearFlags.Skybox;
            }
#endif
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
            sceneSky.enabled = previousSky != null;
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
