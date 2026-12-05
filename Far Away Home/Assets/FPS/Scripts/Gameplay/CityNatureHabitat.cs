using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CityNatureHabitat : MonoBehaviour
    {
        Transform garden, butterfly;
        lb_BirdController flock;
        float nextCheck;

        internal static void Install(Transform parent, Vector3 origin)
        {
            var root = new GameObject("Local nature effects");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = origin;
            root.AddComponent<CityNatureHabitat>();
        }

        void Update()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + .55f;
                var camera = Camera.main;
                bool nearby = camera && (camera.transform.position - transform.position).sqrMagnitude < 48f * 48f &&
                    !MarsInvasion.FreeFlightActive;
                if (nearby && !garden) Build(camera);
                if (flock && camera) flock.ChangeCamera(camera);
                if (garden && garden.gameObject.activeSelf != nearby) garden.gameObject.SetActive(nearby);
            }

            if (butterfly && garden.gameObject.activeSelf)
            {
                float t = Time.time * .67f;
                var next = new Vector3(Mathf.Cos(t) * 2.4f, 1.35f + .38f * Mathf.Sin(t * 2.2f), Mathf.Sin(t) * 1.5f);
                Vector3 heading = next - butterfly.localPosition;
                if (heading.sqrMagnitude > .00001f)
                    butterfly.localRotation = Quaternion.LookRotation(heading, Vector3.up);
                butterfly.localPosition = next;
            }
        }

        void Build(Camera camera)
        {
            var assets = CityNatureAssets.Load();
            if (!assets || !assets.ParticleShader || !assets.ParticleShader.isSupported)
            {
                enabled = false;
                return;
            }
            garden = new GameObject("Garden wildlife and drifting foliage").transform;
            garden.SetParent(transform, false);
            assets.Spawn(assets.Bee, garden, new Vector3(-2.2f, .9f, .4f));
            var flies = assets.Spawn(assets.Fly, garden, new Vector3(3.2f, .55f, -2f));
            if (flies && flies.TryGetComponent<ParticleSystem>(out var fly))
            {
                var main = fly.main;
                main.maxParticles = 8;
            }
            assets.Spawn(assets.Leaf, garden, new Vector3(-2f, 2.9f, -1.5f));
            assets.Spawn(assets.Fluff, garden, new Vector3(2f, 1.25f, 1.8f));
            var insect = assets.Spawn(assets.Butterfly, garden, new Vector3(2f, 1.4f, 0f));
            if (insect)
            {
                butterfly = insect.transform;
                butterfly.localScale *= .6f;
            }

            var ground = new GameObject("Bird foraging area").AddComponent<BoxCollider>();
            ground.transform.SetParent(garden, false);
            ground.center = new Vector3(0f, 1f, 0f);
            ground.size = new Vector3(4.5f, 2.8f, 4.5f);
            ground.isTrigger = true;
            var perchPoints = new[] { new Vector3(-2f, 2.5f, -.4f), new Vector3(2f, 1.05f, 1.5f) };
            var perches = new Transform[perchPoints.Length];
            for (int i = 0; i < perches.Length; i++)
            {
                var perch = new GameObject("Bird perch").AddComponent<SphereCollider>();
                perch.transform.SetParent(garden, false);
                perch.transform.localPosition = perchPoints[i];
                perch.radius = .19f;
                perch.isTrigger = true;
                perches[i] = perch.transform;
            }

            var birds = new GameObject("Living Birds flock");
            birds.SetActive(false);
            birds.transform.SetParent(garden, false);
            flock = birds.AddComponent<lb_BirdController>();
            flock.currentCamera = camera;
            flock.LocalGround = ground;
            flock.LocalPerches = perches;
            flock.ConfigureBird = assets.PrepareBird;
            flock.groundLayer = Physics.DefaultRaycastLayers;
            flock.unspawnDistance = 31f;
            flock.idealNumberOfBirds = 4;
            flock.maximumNumberOfBirds = 7;
            flock.highQuality = false;
            birds.SetActive(true);
        }
    }
}
