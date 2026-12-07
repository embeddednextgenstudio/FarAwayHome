using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed class PlanetaryNavigation : MonoBehaviour
    {
        internal enum Arrival { None, Mars, Moon, Earth }
        internal const string MoonName = "Moon";
        internal const float MoonApproachRange = 470f;
        internal static readonly Vector3 MoonOffset = new(1520f, 260f, 1920f);
        internal static readonly Vector3 EarthOffset = new Vector3(-.35f, .20f, .94f).normalized * 2850f;
        static readonly string[] Names = { "Mars", "Phobos", "Deimos", "Mars Orbital Station",
            "Khepri abandoned mining outpost", "Earth", MoonName };

        int target;
        bool directLanding;
        internal bool LandingRequestPending => directLanding && armed;
        string landingNotice;
        float landingNoticeUntil;

        internal void ReportLandingUnavailable(string reason)
        {
            Disarm();
            landingNotice = reason;
            landingNoticeUntil = Time.unscaledTime + 7f;
        }

        internal Arrival NearbySurface(Vector3 position)
        {
            float mars = (position - SurfaceCenter(Arrival.Mars)).sqrMagnitude;
            float earth = (position - SurfaceCenter(Arrival.Earth)).sqrMagnitude;
            float moon = (position - SurfaceCenter(Arrival.Moon)).sqrMagnitude;
            float best = float.PositiveInfinity;
            var result = Arrival.None;
            if (mars <= 680f * 680f) { best = mars; result = Arrival.Mars; }
            if (earth <= 620f * 620f && earth < best) { best = earth; result = Arrival.Earth; }
            if (moon <= 620f * 620f && moon < best) result = Arrival.Moon;
            return result;
        }

        internal void RequestSurfaceLanding(Arrival body, bool nearby)
        {
            if (body == Arrival.None || (LandingRequestPending && SelectedArrival == body)) return;
            landingNotice = null;
            target = System.Array.IndexOf(Names, body.ToString());
            armed = true;
            directLanding = nearby;
            approachTime = 0f;
        }
        float approachTime;
        bool armed;
        internal Arrival SelectedArrival => Names[target] switch
        {
            "Mars" => Arrival.Mars,
            MoonName => Arrival.Moon,
            "Earth" => Arrival.Earth,
            _ => Arrival.None
        };
        internal Arrival PreparingSurface => armed && SelectedArrival is Arrival.Moon or Arrival.Earth
            ? SelectedArrival : Arrival.None;
        Vector3 MarsCenter => transform.TransformPoint(new Vector3(0, -650, 1150));
        internal Vector3 SurfaceCenter(Arrival body) =>
            body == Arrival.Mars ? MarsCenter : transform.TransformPoint(body == Arrival.Earth ? EarthOffset : MoonOffset);

        Vector3 Position(int index)
        {
            if (index == 0) return MarsCenter;
            if (Names[index] == MoonName) return SurfaceCenter(Arrival.Moon);
            if (Names[index] == "Earth") return SurfaceCenter(Arrival.Earth);
            var waypoint = transform.Find(Names[index]);
            return waypoint ? waypoint.position : transform.position;
        }

        internal void Disarm()
        {
            armed = false;
            directLanding = false;
            approachTime = 0f;
        }

        internal Arrival Tick(Transform jet, Keyboard keys, Gamepad pad, float dt, Arrival readySurface)
        {
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return Arrival.None;
            if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
            {
                Disarm();
                target = System.Array.IndexOf(Names, "Earth");
            }
            else if (keys?.nKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
            {
                target = (target + 1) % Names.Length;
                Disarm();
            }
            var selected = SelectedArrival;
            bool streamed = selected is Arrival.Moon or Arrival.Earth;
            if (selected != Arrival.None &&
                (keys?.lKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true))
            {
                if (LandingRequestPending)
                {
                    Disarm();
                    return Arrival.None;
                }
                armed = !armed;
                directLanding = false;
                approachTime = 0f;
            }

            if (LandingRequestPending)
            {
                if (selected != Arrival.Mars && selected != readySurface) return Arrival.None;
                Disarm();
                return selected;
            }

            Vector3 delta = Position(target) - jet.position;
            bool approach = armed && selected != Arrival.None &&
                delta.sqrMagnitude < Mathf.Pow(streamed ? MoonApproachRange : 680f, 2f) &&
                Vector3.Dot(jet.forward, delta.normalized) > .75f;
            approachTime = approach ? approachTime + dt : 0f;
            if (approachTime < 1.2f || streamed && selected != readySurface) return Arrival.None;
            Disarm();
            return selected;
        }

        internal void Draw(Transform jet, Camera view, Arrival readySurface)
        {
            Vector3 delta = Position(target) - jet.position;
            var local = jet.InverseTransformDirection(delta.normalized);
            float bearing = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float elevation = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            string status = SelectedArrival is Arrival.Moon or Arrival.Earth
                ? !armed ? "L / D-pad Up · Arm landing approach"
                    : readySurface == SelectedArrival ? $"APPROACH ARMED · Fly toward {Names[target]}" : "Loading landing area · Keep flying"
                : target == 0
                    ? armed ? "ENTRY ARMED · Approach Mars nose first" : "L / D-pad Up · Arm Mars entry"
                    : "Approach waypoint";
            var nearby = NearbySurface(jet.position);
            if (LandingRequestPending || nearby != Arrival.None || Time.unscaledTime < landingNoticeUntil)
            {
                string prompt = LandingRequestPending
                    ? $"{SelectedArrival} entry accepted · Loading landing area · L / D-pad Up to abort"
                    : Time.unscaledTime < landingNoticeUntil ? landingNotice
                    : $"E / A / X · Land on {nearby}";
                ReadableGameText.DrawNotice(prompt, .83f);
            }
            if (view && SelectedArrival != Arrival.None)
                DrawDestinationMarker(view, Position(target), Names[target].ToUpperInvariant());
            GUI.Box(new Rect(12, 155, 330, 92), $"WAYPOINT: {Names[target]} · {delta.magnitude:0} m\n" +
                $"Bearing {bearing:0}° · Elevation {elevation:0}°\n{status}\nJ / D-pad Down · Earth   N / D-pad Right · Next");
        }
        static void DrawDestinationMarker(Camera view, Vector3 position, string label)
        {
            Vector3 viewport = view.WorldToViewportPoint(position);
            if (viewport.z > 0f && viewport.x is >= .08f and <= .92f && viewport.y is >= .10f and <= .90f)
            {
                GUI.Box(new Rect(viewport.x * Screen.width - 44f,
                    (1f - viewport.y) * Screen.height + 16f, 88f, 25f), label);
                return;
            }

            var local = view.transform.InverseTransformPoint(position);
            string horizontal = Mathf.Abs(local.x) < 1f ? "" : local.x < 0f ? "LEFT" : "RIGHT";
            string vertical = Mathf.Abs(local.y) < 1f ? "" : local.y < 0f ? "DOWN" : "UP";
            string direction = local.z < 0f
                ? string.IsNullOrEmpty(horizontal) ? "TURN AROUND" : $"TURN {horizontal}"
                : Mathf.Abs(local.x) >= Mathf.Abs(local.y) ? horizontal : vertical;
            GUI.Box(new Rect(Screen.width * .5f - 115f, Screen.height * .76f, 230f, 27f),
                $"{label} · {direction}");
        }
    }
}
