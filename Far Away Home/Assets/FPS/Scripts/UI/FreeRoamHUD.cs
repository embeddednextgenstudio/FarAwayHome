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
        void OnGUI()
        {
            if(MoonMission.InFlight||FarAwayHome.Gameplay.InvasionCinematicPresentation.NewYorkActive||!PresentationEnabled||!player||!health||Event.current.type!=EventType.Repaint||FarAwayHome.Gameplay.PhotoMode.CapturesInput||FieldTerminal.CapturesInput||CompanionDialogue.Current||Time.timeScale<=0)return;
            Styles();var oldMatrix=GUI.matrix;float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f);small.fontSize=Mathf.Max(16,Mathf.RoundToInt(13/scale));normal.fontSize=Mathf.Max(20,Mathf.RoundToInt(15/scale));large.fontSize=Mathf.Max(30,Mathf.RoundToInt(22/scale));float width=Screen.width/scale,height=Screen.height/scale;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float hp = health.CurrentHealth / Mathf.Max(1f, health.MaxHealth);
            float stamina = player.Stamina / Mathf.Max(1f, player.MaxStamina);
            bool showShield = shield && (shield.IsShieldActive || shield.RechargeRemaining > 0f);
            if (hp < .999f || stamina < .99f || showShield)
            {
                float y = height - 44f;
                if (stamina < .99f) Meter(38f, y, 192f, stamina, Amber);
                if (hp < .999f)
                {
                    Meter(38f, y - 10f, 192f, hp, hp < .3f ? new Color(1f, .35f, .35f) : Teal);
                    GUI.Label(new Rect(34f, y - 42f, 192f, 30f),
                        $"{Mathf.CeilToInt(health.CurrentHealth)} / {health.MaxHealth:0}", normal);
                }
                if (showShield)
                    GUI.Label(new Rect(34f, y - 68f, 192f, 28f),
                        shield.IsShieldActive ? "Shield active" : $"Shield {Mathf.CeilToInt(shield.RechargeRemaining)}s", small);
            }

            var weapon = lastWeapon;
            if (weapon && (weapons.IsAiming || weapon.IsReloading ||
                Time.time - weapons.LastFiredAt < 3f || Time.unscaledTime - weaponChangedAt < 2f))
            {
                string ammo = weapon.HasPhysicalBullets
                    ? $"{weapon.GetCurrentAmmo()} / {weapon.GetCarriedPhysicalBullets()}"
                    : $"{Mathf.RoundToInt(weapon.CurrentAmmoRatio * 100f)}%";
                string status = weapon.IsReloading ? "Reloading" :
                    !weapon.SupportsReload && weapon.MaxAmmo == 1 && weapon.GetCurrentAmmo() == 0 ? "Cycling" : ammo;
                Panel(new Rect(width - 230f, height - 87f, 196f, 50f), Teal);
                GUI.Label(new Rect(width - 218f, height - 86f, 184f, 23f), weapon.WeaponName, small);
                GUI.Label(new Rect(width - 218f, height - 64f, 184f, 26f), status, normal);
                if (weapon.IsReloading) Meter(width - 218f, height - 36f, 172f, weapon.ReloadProgress, Amber);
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
