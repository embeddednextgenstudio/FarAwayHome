using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class HomeArcade
    {
        const int ShiftColumns = 6, ShiftRows = 4, ShiftWaves = 10;
        const int ShiftWaveSize = ShiftColumns * ShiftRows, ShiftFleetSize = ShiftWaveSize * ShiftWaves;
        const float ShiftWidth = 960f, ShiftHeight = 540f, ShiftPulseCooldown = 4f;
        static readonly Color32 ShiftCyan = new(72, 245, 255, 255);
        static readonly Color32 ShiftCoral = new(255, 99, 132, 255);

        // A fixed formation stores all active ships. Waves reuse these slots.
        readonly float[] shiftDestroyedAt = new float[ShiftWaveSize];
        bool dimensionShift;
        bool ShiftCleared => shiftKills == ShiftFleetSize;
        int shiftWave, shiftKills, shiftKillsThisWave;
        float shiftTime, shiftWaveStart, shiftNextWave, shiftNextFire, shiftNextPulse, shiftShotX;
        Vector2 shiftPlayer;

        void BeginDimensionShift()
        {
            shiftTime = shiftNextPulse = shiftNextFire = 0f;
            shiftWave = shiftKills = 0;
            shiftPlayer = new Vector2(ShiftWidth * .5f, 438f);
            StartShiftWave();
        }

        void StartShiftWave()
        {
            shiftWave++;
            shiftKillsThisWave = 0;
            shiftWaveStart = shiftTime;
            shiftNextWave = float.PositiveInfinity;
            System.Array.Fill(shiftDestroyedAt, float.NegativeInfinity);
        }

        Vector2 ShiftEnemyPosition(int index)
        {
            int row = index / ShiftColumns;
            int column = index % ShiftColumns;
            float age = shiftTime - shiftWaveStart;
            float slide = Mathf.Sin(age * (.8f + shiftWave * .055f) + row * .62f) * (37f + shiftWave * 3f);
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .75f));
            return new Vector2(140f + column * 136f + slide,
                Mathf.Lerp(-120f + row * 28f, 137f + row * 46f, drop) + Mathf.Sin(age * 2f + column) * 7f);
        }

        void TickDimensionShift()
        {
            if (ShiftCleared) return;
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            shiftTime += dt;
            if (shiftTime >= shiftNextWave) StartShiftWave();

            var keys = Keyboard.current;
            var pad = Gamepad.current;
            Vector2 steer = pad == null ? Vector2.zero : pad.leftStick.ReadValue() + pad.dpad.ReadValue();
            if (keys != null)
            {
                steer.x += (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) -
                    (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
                steer.y += (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f) -
                    (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
            }
            this.steer = Mathf.Clamp(steer.x, -1f, 1f);
            steer.y = -steer.y;
            shiftPlayer += Vector2.ClampMagnitude(steer, 1f) * (475f * dt);
            shiftPlayer.x = Mathf.Clamp(shiftPlayer.x, 40f, ShiftWidth - 40f);
            shiftPlayer.y = Mathf.Clamp(shiftPlayer.y, 350f, 472f);

            if (shiftKillsThisWave == ShiftWaveSize || shiftTime - shiftWaveStart < .55f) return;
            bool fire = keys?.spaceKey.isPressed == true || pad?.buttonSouth.isPressed == true ||
                pad?.rightTrigger.ReadValue() > .35f;
            bool pulse = keys?.qKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true;
            if (pulse && shiftTime >= shiftNextPulse)
            {
                shiftNextPulse = shiftTime + ShiftPulseCooldown;
                FireShiftWeapon(true);
                if (speaker) speaker.PlayOneShot(hitSound, .55f);
            }
            else if (fire && shiftTime >= shiftNextFire)
            {
                shiftNextFire = shiftTime + .13f;
                shiftShotX = shiftPlayer.x;
                FireShiftWeapon(false);
                if (speaker) speaker.PlayOneShot(shotSound, .3f);
            }
        }

        void FireShiftWeapon(bool pulse)
        {
            for (int i = 0; i < ShiftWaveSize; i++)
            {
                if (!float.IsNegativeInfinity(shiftDestroyedAt[i])) continue;
                if (!pulse && Mathf.Abs(ShiftEnemyPosition(i).x - shiftPlayer.x) > 68f) continue;
                shiftDestroyedAt[i] = shiftTime;
                shiftKillsThisWave++;
                shiftKills++;
            }
            if (shiftKillsThisWave == ShiftWaveSize && !ShiftCleared)
                shiftNextWave = shiftTime + .85f;
        }


        void DrawDimensionShift()
        {
            System.Array.Fill(pixels, new Color32(5, 9, 25, 255));
            int scroll = Mathf.FloorToInt(shiftTime * 14f);
            for (int i = 0; i < 72; i++)
                Pixel((i * 53 + 11) % Width, (i * 37 - scroll % Height + Height) % Height,
                    i % 3 == 0 ? new Color32(112, 176, 211, 255) : new Color32(48, 81, 129, 255));

            if (!ShiftCleared && shiftNextFire > shiftTime)
            {
                int x = ShiftPixelX(shiftShotX);
                int y = ShiftPixelY(shiftPlayer.y);
                Fill(x - 13, y, 27, Height - y - 10, new Color32(15, 50, 90, 255));
                Fill(x - 1, y, 3, Height - y - 10, ShiftCyan);
            }

            for (int i = 0; i < ShiftWaveSize; i++)
            {
                var point = ShiftEnemyPosition(i);
                int x = ShiftPixelX(point.x), y = ShiftPixelY(point.y);
                if (float.IsNegativeInfinity(shiftDestroyedAt[i]))
                {
                    Fill(x - 4, y, 9, 2, ShiftCoral);
                    Fill(x - 2, y - 3, 5, 4, ShiftCoral);
                    Pixel(x, y - 2, new Color32(255, 227, 156, 255));
                }
                else if (!ShiftCleared && shiftTime - shiftDestroyedAt[i] < .24f)
                {
                    Fill(x - 5, y, 11, 1, ShiftCyan);
                    Fill(x, y - 4, 1, 9, ShiftCyan);
                }
            }

            int playerX = ShiftPixelX(shiftPlayer.x), playerY = ShiftPixelY(shiftPlayer.y);
            Fill(playerX - 5, playerY - 2, 11, 3, ShiftCyan);
            Fill(playerX - 2, playerY, 5, 5, ShiftCyan);
            Fill(playerX - 1, playerY - 4, 3, 2, new Color32(255, 186, 90, 255));
            Fill(6, Height - 8, Width - 12, 3, new Color32(28, 54, 95, 255));
            Fill(6, Height - 8, (Width - 12) * shiftKills / ShiftFleetSize, 3, ShiftCyan);
            if (ShiftCleared)
            {
                Fill(29, 45, 134, 20, new Color32(20, 45, 79, 255));
                Fill(37, 61, 118, 2, ShiftCyan);
                Fill(56, 49, 80, 2, ShiftCyan);
            }
        }

        static int ShiftPixelX(float x) => Mathf.RoundToInt(x / ShiftWidth * (Width - 1));
        static int ShiftPixelY(float y) => Mathf.RoundToInt((1f - y / ShiftHeight) * (Height - 1));

        string DimensionShiftCaption()
        {
            if (ShiftCleared) return "Dimension Shift · Fleet cleared (240/240) · Enter / Start Replay · Tab / Y Switch game · Esc / B Leave";
            string pulse = shiftTime >= shiftNextPulse ? "Pulse ready" : $"Pulse {Mathf.CeilToInt(shiftNextPulse - shiftTime)}s";
            return $"Dimension Shift · Wave {shiftWave}/{ShiftWaves} · {shiftKills}/{ShiftFleetSize} destroyed · {pulse}\n" +
                "WASD / Stick Move · Space / A Fire · Q / LB Fleet pulse · Z / RB Zoom · Tab / Y Switch · Esc / B Leave";
        }
    }
}
