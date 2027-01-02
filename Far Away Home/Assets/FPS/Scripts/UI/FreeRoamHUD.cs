using System.Collections.Generic;
using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Unity.FPS.UI
{
    /// <summary>Readable free-roam telemetry. Disabling this component restores the original HUD.</summary>
    public sealed class FreeRoamHUD:MonoBehaviour
    {
        public bool PresentationEnabled=true;
        PlayerCharacterController player;PlayerWeaponsManager weapons;Health health;BotTrainingRange range;
        readonly List<CanvasGroup> groups=new();readonly List<float> alphas=new();
        MainHubPlayerShield shield;bool originalShieldHud;
        GUIStyle small,normal,large;bool initialized;float nextDiscovery;
        Image compassBackground;
        Color originalCompassColor;
        WeaponController lastWeapon;
        float weaponChangedAt = float.NegativeInfinity;
        static readonly Color Ink=new(.025f,.055f,.075f,.27f),Muted=new(.56f,.72f,.78f),Teal=new(.25f,.93f,.81f),Amber=new(1,.7f,.24f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Startup(){Install();}
        static void Loaded(Scene scene,LoadSceneMode mode){Install();}
        static void Install(){if(SceneManager.GetActiveScene().name!="Main_Scene")return;var root=GameObject.Find("GameHUD");if(root&&!root.GetComponent<FreeRoamHUD>())root.AddComponent<FreeRoamHUD>();}
        void Start()
        {
            player=FindAnyObjectByType<PlayerCharacterController>();if(!player){enabled=false;return;}
            weapons=player.GetComponent<PlayerWeaponsManager>();health=player.GetComponent<Health>();shield=player.GetComponent<MainHubPlayerShield>();if(shield)originalShieldHud=shield.ShowStatusHUD;
            foreach (var child in transform.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "PlayerHealth" || child.name == "PauseMenuInfo" || child.name == "Stance")
                    Hide(child.gameObject);
                if (child.name == "CompassBackground" && child.TryGetComponent(out Image backdrop))
                {
                    compassBackground = backdrop;
                    originalCompassColor = backdrop.color;
                }
            }
            var manager=GetComponentInChildren<WeaponHUDManager>(true);if(manager&&manager.AmmoPanel)Hide(manager.AmmoPanel.gameObject);
            lastWeapon = weapons ? weapons.GetActiveWeapon() : null;
            initialized=true;ApplyVisibility();
        }
        void Hide(GameObject target){var group=target.GetComponent<CanvasGroup>();if(!group)group=target.AddComponent<CanvasGroup>();groups.Add(group);alphas.Add(group.alpha);}
        void ApplyVisibility()
        {
            if (compassBackground)
            {
                var color = originalCompassColor;
                if (PresentationEnabled) color.a = 0f;
                compassBackground.color = color;
            }
            if(shield)shield.ShowStatusHUD=PresentationEnabled?false:originalShieldHud;for(int i=0;i<groups.Count;i++)if(groups[i])groups[i].alpha=PresentationEnabled?0:alphas[i];}
        void OnEnable(){if(initialized)ApplyVisibility();}
        void OnDisable(){if(compassBackground)compassBackground.color=originalCompassColor;if(shield)shield.ShowStatusHUD=originalShieldHud;for(int i=0;i<groups.Count;i++)if(groups[i])groups[i].alpha=alphas[i];}
        void Update()
        {
            ApplyVisibility();
            if (Time.unscaledTime >= nextDiscovery)
            {
                nextDiscovery = Time.unscaledTime + 2f;
                range = FindAnyObjectByType<BotTrainingRange>();
            }
            var equipped = weapons ? weapons.GetActiveWeapon() : null;
            if (equipped == lastWeapon) return;
            weaponChangedAt = Time.unscaledTime;
            lastWeapon = equipped;
        }
        void Styles(){if(normal!=null)return;small=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};small.normal.textColor=Muted;normal=new GUIStyle(small){fontSize=20};normal.normal.textColor=Color.white;large=new GUIStyle(normal){fontSize=30};}
        static void RectFill(Rect rect,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
        void Panel(Rect rect,Color edge){RectFill(rect,Ink);RectFill(new Rect(rect.x,rect.y,3,rect.height),edge);}
        void Meter(float x,float y,float width,float ratio,Color color){RectFill(new Rect(x,y,width,5),new Color(.12f,.22f,.26f));RectFill(new Rect(x,y,width*Mathf.Clamp01(ratio),5),color);}
        // ---- Health bar ----
        static Texture2D slant;
        GUIStyle vitalsBig, vitalsSmall;
        float shownHealth = -1f, ghostHealth, hurtAt = -9f, healAt = -9f, ghostClock;

        static Texture2D Slant()
        {
            if (slant) return slant;
            slant = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float left = y / 31f * 9f; // texture rows run bottom to top, so this leans right
                    float alpha = Mathf.Clamp01(x - left + .5f) * Mathf.Clamp01(left + 23f - x + .5f);
                    slant.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            slant.Apply();
            return slant;
        }

        static void Cell(Rect rect, Color color)
        {
            var old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Slant()); GUI.color = old;
        }

        void DrawVitals(float x, float y, float stamina, string shieldText)
        {
            float hp = Mathf.Clamp01(health.CurrentHealth / Mathf.Max(1f, health.MaxHealth));
            float now = Time.unscaledTime;
            if (shownHealth < 0f) shownHealth = ghostHealth = hp;
            if (vitalsBig == null)
            {
                vitalsBig = new GUIStyle(large) { fontSize = 38, clipping = TextClipping.Overflow };
                vitalsSmall = new GUIStyle(small) { fontSize = 21, clipping = TextClipping.Overflow, wordWrap = false };
            }
            if (hp < shownHealth - .001f) hurtAt = now;
            if (hp > shownHealth + .001f) healAt = now;
            shownHealth = hp;
            float dt = Mathf.Min(now - ghostClock, .1f);
            ghostClock = now;
            // After a hit, the lost chunk lingers in white before draining.
            if (hp >= ghostHealth) ghostHealth = hp;
            else if (now - hurtAt > .45f) ghostHealth = Mathf.MoveTowards(ghostHealth, hp, dt * .35f);

            bool critical = hp < .25f;
            float beat = critical ? Mathf.Pow(Mathf.Abs(Mathf.Sin(now * 5f)), 6f) : 0f;
            Color tone = hp > .5f ? Color.Lerp(new Color(1f, .75f, .2f), new Color(.2f, 1f, .85f), (hp - .5f) * 2f)
                : Color.Lerp(new Color(1f, .18f, .22f), new Color(1f, .75f, .2f), Mathf.Clamp01((hp - .2f) / .3f));

            float hurt = Mathf.Clamp01(1f - (now - hurtAt) / .3f);
            if (hurt > 0f) x += Mathf.Sin(now * 80f) * 6f * hurt; // jolt when hit

            RectFill(new Rect(x, y, 372f, 70f), new Color(.02f, .05f, .08f, .78f));
            RectFill(new Rect(x, y, 372f, 2f), tone);
            RectFill(new Rect(x, y, 4f, 70f), tone);
            if (critical) RectFill(new Rect(x, y, 372f, 70f), new Color(1f, .05f, .1f, beat * .28f));

            // Big number
            var oldColor = GUI.contentColor;
            GUI.contentColor = Color.Lerp(tone, Color.white, hurt);
            GUI.Label(new Rect(x + 16f, y + 6f, 110f, 40f), Mathf.CeilToInt(health.CurrentHealth).ToString(), vitalsBig);
            GUI.contentColor = oldColor;
            GUI.Label(new Rect(x + 16f, y + 44f, 110f, 24f), $"/ {health.MaxHealth:0}", vitalsSmall);

            // Heartbeat trace: quickens as health falls.
            float speed = Mathf.Lerp(2.4f, .9f, hp);
            for (int i = 0; i < 70; i++)
            {
                float phase = Mathf.Repeat(i / 45f - now * speed, 1f);
                float wave = phase < .08f ? Mathf.Sin(phase / .08f * Mathf.PI) * .25f
                    : phase > .12f && phase < .2f ? Mathf.Sin((phase - .12f) / .08f * Mathf.PI * 2f) : 0f;
                Color trace = tone; trace.a = .25f + .75f * i / 69f;
                RectFill(new Rect(x + 120f + i * 2.4f, y + 18f - wave * 11f, 2.6f, 2.6f), trace);
            }
            if (shieldText.Length > 0) GUI.Label(new Rect(x + 296f - 8f * shieldText.Length, y + 2f, 200f, 24f), shieldText, vitalsSmall);

            // Twenty slanted cells
            const int cells = 20;
            float healed = Mathf.Clamp01(1f - (now - healAt) / .5f);
            for (int i = 0; i < cells; i++)
            {
                var rect = new Rect(x + 120f + i * 11.8f, y + 32f, 16f, 26f);
                Cell(rect, new Color(.14f, .22f, .27f, .9f));
                float fill = Mathf.Clamp01(hp * cells - i), ghost = Mathf.Clamp01(ghostHealth * cells - i);
                if (ghost > fill) Cell(rect, new Color(1f, .95f, .9f, .85f));
                if (fill <= 0f) continue;
                float shimmer = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(now * 9f, 45f) - i) / 2f) * .35f;
                Color color = Color.Lerp(tone, Color.white, shimmer + healed * .6f);
                color.a = fill < 1f ? .35f + .65f * fill : 1f;
                Cell(rect, color);
            }

            // Stamina
            RectFill(new Rect(x + 120f, y + 62f, 236f, 3f), new Color(.12f, .22f, .26f));
            RectFill(new Rect(x + 120f, y + 62f, 236f * Mathf.Clamp01(stamina), 3f), Amber);
        }

        void OnGUI()
        {
            if(RoseyKissCutscene.IsActive||MoonMission.CinematicActive||MoonMission.InFlight||FarAwayHome.Gameplay.InvasionCinematicPresentation.NewYorkActive||!PresentationEnabled||!player||!health||Event.current.type!=EventType.Repaint||FarAwayHome.Gameplay.PhotoMode.CapturesInput||FieldTerminal.CapturesInput||CompanionDialogue.Current||Time.timeScale<=0)return;
            Styles();var oldMatrix=GUI.matrix;float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f);small.fontSize=Mathf.Max(16,Mathf.RoundToInt(13/scale));normal.fontSize=Mathf.Max(20,Mathf.RoundToInt(15/scale));large.fontSize=Mathf.Max(30,Mathf.RoundToInt(22/scale));float width=Screen.width/scale,height=Screen.height/scale;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float stamina = player.Stamina / Mathf.Max(1f, player.MaxStamina);
            string shieldText = shield && shield.IsShieldActive ? "SHIELD ACTIVE" :
                shield && shield.RechargeRemaining > 0f ? $"SHIELD {Mathf.CeilToInt(shield.RechargeRemaining)}s" : "";
            DrawVitals(30f, height - 86f, stamina, shieldText);

            var weapon = lastWeapon;
            if (weapon && (weapons.IsAiming || weapon.IsReloading ||
                Time.time - weapons.LastFiredAt < 3f || Time.unscaledTime - weaponChangedAt < 2f))
            {
                string ammo = weapon.HasPhysicalBullets
                    ? $"{weapon.GetCurrentAmmo()} / {weapon.GetCarriedPhysicalBullets()}"
                    : $"{Mathf.RoundToInt(weapon.CurrentAmmoRatio * 100f)}%";
                string status = weapon.IsReloading ? "Reloading" :
                    !weapon.SupportsReload && weapon.MaxAmmo == 1 && weapon.GetCurrentAmmo() == 0 ? "Cycling" : ammo;
                Panel(new Rect(width - 290f, height - 103f, 260f, 78f), Teal);
                GUI.Label(new Rect(width - 276f, height - 100f, 238f, 26f), weapon.WeaponName, small);
                GUI.Label(new Rect(width - 276f, height - 74f, 238f, 40f), status, large);
                if (weapon.IsReloading) Meter(width - 276f, height - 33f, 230f, weapon.ReloadProgress, Amber);
            }
            if (range && range.Running && range.PresentationEnabled)
            {
                Panel(new Rect(30,104,410,116),Amber);GUI.Label(new Rect(49,113,360,26),"MERIDIAN / TRAINING LINK",small);
                GUI.Label(new Rect(49,142,360,38),range.DestroyedBots+" DRONES     "+range.Remaining.ToString("00")+"s",large);GUI.Label(new Rect(49,187,360,26),"PRACTICE / NO LIVE FIRE FROM DRONES",small);
            }
            if (weapon && Time.time - Mathf.Max(weapon.LastConfirmedHitAt, weapons.LastBashHitAt) < .13f)
            {
                RectFill(new Rect(width * .5f - 9f, height * .5f - 2f, 4f, 4f), Teal);
                RectFill(new Rect(width * .5f + 5f, height * .5f - 2f, 4f, 4f), Teal);
            }
            GUI.matrix=oldMatrix;
        }
    }
}
