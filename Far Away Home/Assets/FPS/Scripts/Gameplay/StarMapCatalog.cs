using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [Serializable]
    public sealed class StarMapCatalog
    {
        [Serializable] public sealed class Body
        {
            public string id, name, parent, kind, color, description, environment, status;
            public float orbit, size, speed, phase;
        }

        [Serializable] public sealed class Site
        {
            public string id, body, name, description, scene;
        }

        public Body[] bodies;
        public Site[] sites;

        public static StarMapCatalog Load()
        {
            var source = Resources.Load<TextAsset>("MarsTravel/SolarSystem");
            if (!source) return null;
            try
            {
                var data = JsonUtility.FromJson<StarMapCatalog>(source.text);
                if (data != null && data.Validate(out _)) return data;
                Debug.LogError("The Vesper navigation catalogue is invalid.");
            }
            catch (ArgumentException exception)
            {
                Debug.LogError("The Vesper navigation catalogue could not be read: " + exception.Message);
            }
            return null;
        }

        public bool Validate(out string error)
        {
            error = null;
            var registered = new HashSet<string>(StringComparer.Ordinal);
            if (bodies == null || sites == null) { error = "The catalogue is incomplete."; return false; }
            foreach (var body in bodies)
            {
                if (body == null || string.IsNullOrWhiteSpace(body.id) ||
                    (!string.IsNullOrEmpty(body.parent) && !registered.Contains(body.parent)) ||
                    !registered.Add(body.id) || body.size <= 0f || body.orbit < 0f ||
                    body.status is not ("Available" or "Undiscovered" or "Locked" or "Future"))
                {
                    error = "Invalid, duplicate, or out-of-order celestial body: " + body?.id;
                    return false;
                }
            }
            if (!registered.Contains("mars")) { error = "Mars is missing."; return false; }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var site in sites)
            {
                if (site == null || string.IsNullOrWhiteSpace(site.id) || !keys.Add(site.id) ||
                    FindBody(site.body)?.status != "Available" || string.IsNullOrWhiteSpace(site.scene))
                {
                    error = "Landing site has an invalid body, scene, or identifier: " + site?.id;
                    return false;
                }
            }
            return true;
        }

        public Body FindBody(string id) => Array.Find(bodies, body => body.id == id);
        public Site FindSite(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(sites, site => site.id == id);
    }
}

