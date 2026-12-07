using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeArcade
    {
        const float LapLength = 1410f;
        const float FinishDistance = 3 * LapLength;
        static readonly Color32[] RivalColors =
        {
            new(255, 88, 111, 255), new(255, 202, 82, 255), new(179, 110, 249, 255)
        };
        readonly float[] rivalDistance = new float[3];
        HomeArcade neighbor;
        bool carrierCabinet;

        internal void ConfigureCarrierCabinet(bool racing, HomeArcade adjacent)
        {
            carrierCabinet = true;
            RacingCabinet = racing;
            neighbor = adjacent;
        }
        float distance, speed, lane, charge, raceTime, nextCollision;
        bool wasBoosting;
        internal bool RacingCabinet { get; private set; }
        bool RaceFinished => distance >= FinishDistance;
        int Place
        {
            get
            {
                int rank = 1;
                foreach (float rival in rivalDistance) if (rival > distance) rank++;
                return rank;
            }
        }

        void Start()
        {
            if (carrierCabinet || RacingCabinet || neighbor || !texture) return;
            HomeFireside.Install(this);
            var cabinet = Instantiate(gameObject, transform.parent);
            if (!transform.parent && cabinet.scene != gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cabinet, gameObject.scene);
            cabinet.name = "Redline Circuit - Home Racing Arcade";
            cabinet.transform.position = transform.position - transform.right * 1.5f;
            neighbor = cabinet.GetComponent<HomeArcade>();
            neighbor.RacingCabinet = true;
            neighbor.neighbor = this;
            neighbor.ResetRound();
            neighbor.Draw();

            var label = new GameObject("Redline Circuit marquee").AddComponent<TextMesh>();
            label.transform.SetParent(cabinet.transform, false);
            label.transform.SetPositionAndRotation(neighbor.Display.bounds.center + Vector3.up * .45f -
                neighbor.Display.transform.forward * .04f, neighbor.Display.transform.rotation);
            label.text = "REDLINE CIRCUIT";
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 42;
            label.characterSize = .025f;
            label.color = new Color(1f, .62f, .34f);
        }

        void ResetRace()
        {
            distance = speed = lane = raceTime = 0;
            nextCollision = 0;
            wasBoosting = false;
            charge = 1f;
            for (int i = 0; i < rivalDistance.Length; i++) rivalDistance[i] = 23f + i * 35f;
        }

        static float Curve(float z) => Mathf.Sin(2f * Mathf.PI * z / LapLength) * .72f +
            Mathf.Sin(4f * Mathf.PI * z / LapLength + .72f) * .30f;

        float RivalLane(int rival, float z) => (rival - 1) * .53f + Mathf.Sin(z * .011f + rival) * .16f;

        void TickRace(float dt, bool accelerate, bool boost)
        {
            raceTime += dt;
            bool boosting = accelerate && boost && charge > .025f;
            charge = Mathf.Clamp01(charge + dt * (boosting ? -.42f : .17f));
            if (boosting && !wasBoosting && speaker) speaker.PlayOneShot(shotSound, .25f);
            wasBoosting = boosting;
            lane += dt * (steer * (1.52f + speed * .011f) - Curve(distance) * speed * .008f);
            bool scraped = Mathf.Abs(lane) > 1f;
            lane = Mathf.Clamp(lane, -1.10f, 1.10f);
            speed = Mathf.MoveTowards(speed, scraped ? 48f : boosting ? 154f : accelerate ? 108f : 0f, dt * (scraped ? 95f : 46f));
            distance = Mathf.Min(FinishDistance, distance + speed * dt);
            for (int i = 0; i < rivalDistance.Length; i++)
            {
                rivalDistance[i] = Mathf.Min(FinishDistance + 1f, rivalDistance[i] + dt *
                    (82f + i * 3f + Mathf.Sin(raceTime * .44f + i * 1.6f) * 13f));
                if (raceTime < nextCollision || Mathf.Abs(rivalDistance[i] - distance) > 7f ||
                    Mathf.Abs(RivalLane(i, rivalDistance[i]) - lane) > .23f) continue;
                nextCollision = raceTime + .8f;
                speed *= .66f;
                if (speaker) speaker.PlayOneShot(hitSound, .43f);
            }
            if (RaceFinished && speaker) speaker.PlayOneShot(lifeSound, .38f);
        }

        void DrawRace()
        {
            for (int y = 0; y < Height; y++)
            {
                var sky = y < 71 ? new Color32(34, 21, 58, 255) : new Color32(18, 12, (byte)(36 + (Height - y) / 4), 255);
                for (int x = 0; x < Width; x++) pixels[y * Width + x] = sky;
            }
            for (int i = 0; i < 39; i++) Pixel((i * 53 + 11) % Width, 74 + i * 17 % 35, new Color32(190, 118, 190, 255));
            Fill(131, 76, 33, 2, new Color32(241, 116, 114, 255));
            Fill(136, 79, 23, 2, new Color32(251, 158, 123, 255));
            for (int y = 0; y < 71; y++)
            {
                float perspective = (71 - y) / 71f;
                float forward = (1f / Mathf.Max(.02f, perspective) - 1f) * 25f;
                int half = Mathf.RoundToInt(3 + perspective * 79);
                int center = TrackCenter(perspective, forward);
                bool stripe = ((int)((distance + forward) / 12f) & 1) == 0;
                Fill(center - half - 2, y, half * 2 + 4, 1, stripe ? new(254, 89, 142, 255) : new Color32(93, 232, 245, 255));
                Fill(center - half, y, half * 2, 1, stripe ? new(42, 43, 70, 255) : new Color32(49, 49, 80, 255));
                if (stripe) Fill(center, y, 1 + (int)(perspective * 2), 1, new Color32(134, 115, 160, 255));
            }
            for (int i = 0; i < rivalDistance.Length; i++)
            {
                float gap = rivalDistance[i] - distance;
                if (gap < 1 || gap > 360) continue;
                float p = 25f / (gap + 25f);
                int y = Mathf.RoundToInt(71f * (1f - p));
                int x = TrackCenter(p, gap) + Mathf.RoundToInt(RivalLane(i, rivalDistance[i]) * 75f * p);
                DrawRacer(x, y, Mathf.Max(2, (int)(p * 11)), RivalColors[i]);
            }
            DrawRacer(Width / 2, 6, 13, new Color32(108, 237, 255, 255));
            Fill(5, Height - 8, 47, 4, new Color32(33, 49, 70, 255));
            Fill(5, Height - 8, (int)(47f * charge), 4, new Color32(120, 243, 230, 255));
        }

        int TrackCenter(float perspective, float forward) => Width / 2 +
            Mathf.RoundToInt(Curve(distance + forward) * 52f * (1f - perspective) - lane * 74f * perspective);

        void DrawRacer(int x, int y, int width, Color32 body)
        {
            Fill(x - width / 2, y, width, 3, body);
            Fill(x - width / 4, y + 3, Mathf.Max(1, width / 2), 2, new Color32(228, 234, 253, 255));
            Fill(x - width / 4, y - 1, Mathf.Max(1, width / 2), 1, new Color32(255, 154, 65, 255));
        }

        string RaceCaption()
        {
            if (!active) return "E / X · Redline Circuit arcade";
            if (RaceFinished) return $"Finished {Place}/4 in {raceTime:0.0}s · Enter / Start to replay";
            return $"Redline Circuit · Lap {1 + (int)(distance / LapLength)}/3 · Place {Place}/4 · Speed {speed * 3.6f:0}   W / RT Accelerate   A/D / Stick Steer   Space / A Boost   Esc / B Leave";
        }
    }
}
