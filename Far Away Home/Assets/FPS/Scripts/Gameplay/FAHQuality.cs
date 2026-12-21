using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [CreateAssetMenu(menuName="FAH AAA/Quality and cast")]
    public sealed class FAHQuality : ScriptableObject
    {
        public enum Tier { Low, Medium, High, Ultra }
        [System.Serializable] public struct Budget
        {
            public float shadows, bloom, detailRange;
            public int cascades, weatherParticles;
            public Budget(float range, int splits, int particles, float glow, float detail)
            { shadows=range; cascades=splits; weatherParticles=particles; bloom=glow; detailRange=detail; }
        }
        public Tier initial = Tier.Medium;
        public string player = "Cmdr. Maximus", companion = "Maxime";
        public static string Display(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return name;
            if (name.Equals("Maximus",System.StringComparison.OrdinalIgnoreCase)) return Current.player;
            if (name.Equals("Maxime",System.StringComparison.OrdinalIgnoreCase)) return Current.companion;
            return name;
        }
        public static string Civilian(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return "Resident";
            // Pool suffixes identify individual instances only.
            int suffix=label.LastIndexOf(' ');
            return suffix>0 && int.TryParse(label.Substring(suffix+1),out _) ?
                label.Substring(0,suffix) : Display(label);
        }
        public bool enhanced = true;
        public GameObject tree;
        public Material asphalt, paving;
        public Shader lit;
        public UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset economyPipeline, clusteredPipeline;
        public bool allowResidentDrawer;
        public Budget low = new(25,1,160,0,30), medium = new(45,1,450,.65f,55),
            high = new(65,2,900,1,85), ultra = new(90,3,1500,1.15f,120);
        static FAHQuality config;
        public static FAHQuality Current
        {
            get
            {
                if (!config)
                {
                    config = Resources.Load<FAHQuality>("FAHQuality");
                    if (!config) { config = CreateInstance<FAHQuality>(); config.hideFlags = HideFlags.HideAndDontSave; }
                    Level = config.initial;
                    Enabled = config.enhanced;
                }
                return config;
            }
        }
        public static Tier Level { get; set; }
        public static bool Enabled { get; set; }
        public Budget Limits => Level switch { Tier.Low=>low, Tier.High=>high, Tier.Ultra=>ultra, _=>medium };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDefaults() { config=null; _=Current; }
    }
}
