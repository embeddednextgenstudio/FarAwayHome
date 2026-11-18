using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class CityDanceHologram : MonoBehaviour
    {
        public HomeCompanionComputer.ModelPreset Model;
        public FAHClubDanceProfile Dances;
        public Shader ProjectionShader;
        public float Scale=1;
        public int Seed;
        public bool IsDeveloperVariant { get; private set; }
        GameObject figure;
        HomeCompanionAppearance appearance;
        FAHClubDancePlayback playback;
        readonly Dictionary<Material,Material> projections=new();
        bool initialized;
        void Start()
        {
            if(Model==null||!Model.Model||!Model.Wardrobe||!ProjectionShader)return;
            var staging=new GameObject("Hologram setup");staging.SetActive(false);
            figure=Instantiate(Model.Model,staging.transform,false);
            foreach(var script in figure.GetComponentsInChildren<MonoBehaviour>(true))DestroyImmediate(script);
            foreach(var c in figure.GetComponentsInChildren<Collider>(true))DestroyImmediate(c);
            figure.SetActive(false);
            figure.transform.SetParent(transform,false);
            appearance=new HomeCompanionAppearance(figure.transform,Model,null);
            ApplyWardrobe();
            var animator=figure.GetComponent<Animator>();animator.fireEvents=false;
            figure.SetActive(true);
            if(FAHClubDancePlayback.CanPlay(Dances))
                playback=new FAHClubDancePlayback(animator,Dances,Seed,Time.time);
            Destroy(staging);
            initialized=true;
        }
        void ApplyWardrobe()
        {
            IsDeveloperVariant=HomeCompanionComputer.DevelopmentUnlocked;
            appearance.Apply(new HomeCompanionDesign{Height=1,Build=1,Outfit=IsDeveloperVariant?4:0},true,null);
            figure.transform.localScale*=Scale/.83f;
            foreach(var renderer in figure.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.sharedMaterials=renderer.sharedMaterials.Select(Project).ToArray();
            }
        }
        Material Project(Material source)
        {
            if(!source)return null;
            if(projections.TryGetValue(source,out var material))return material;
            material=new Material(ProjectionShader){name=source.name+" holographic projection"};
            var texture=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):
                source.HasProperty("_MainTex")?source.GetTexture("_MainTex"):null;
            if(texture)material.SetTexture("_BaseMap",texture);
            projections[source]=material;
            return material;
        }
        void Update()
        {
            if(!initialized)return;
            if(IsDeveloperVariant!=HomeCompanionComputer.DevelopmentUnlocked)ApplyWardrobe();
            playback?.Tick(Time.time);
        }
        void OnDisable(){playback?.Dispose();playback=null;}
        void OnEnable()
        {
            if(!initialized||!figure)return;
            if(FAHClubDancePlayback.CanPlay(Dances))
                playback=new FAHClubDancePlayback(figure.GetComponent<Animator>(),Dances,Seed,Time.time);
        }
        void OnDestroy()
        {
            playback?.Dispose();
            foreach(var material in projections.Values)if(material)Destroy(material);
        }
    }
}
