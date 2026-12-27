using System.Collections.Generic;
using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class LongwaveResidents : MonoBehaviour
    {
        [SerializeField] GameObject[] marketCast;
        readonly List<Avatar> rigs = new();
        readonly List<Transform> actors = new();
        void Start()
        {
            var food = transform.Find("Food court");
            if (!food) return;
            Spawn(food, "Mira", "Ch02", new Vector3(-5.65f,0,7.15f),180);
            Spawn(food, "Tara", "Ivy · streetwear", new Vector3(5.4f,0,7.15f),180);
            var fashion = transform.Find("Fashion");
            Spawn(fashion, "Rae", "Camila · streetwear", new Vector3(-4.6f,0,8.2f),-30);
            Spawn(fashion, "Inez", "Futuristic_Girl", new Vector3(5.9f,0,8.5f),0);
            var gallery = transform.Find("Print gallery");
            Spawn(gallery, "Lena", "Isabella · streetwear", new Vector3(0,0,12.15f),180);
            Spawn(gallery, "Oren", "Native", new Vector3(-5.5f,0,11.15f),-70);
        }

        internal void StaffCart(Transform cart, int district)
        {
            Spawn(cart, district == 0 ? "Mel" : "Ren", district == 0 ? "Dahlia · streetwear" : "Ch47",
                new Vector3(0,0,-.94f),0);
        }

        internal void StreetRole(Transform patch,bool cleaner,Material finish)
        {
            var motion=Spawn(patch,cleaner?"Street sanitation":"Resting traveler",
                cleaner?"Valentina · streetwear":"Valerie · streetwear",
                new Vector3(0,cleaner?0:.03f,-.79f),0,!cleaner);
            if(!motion) return;
            motion.Sweeping=cleaner;
            motion.EquipmentMaterial=finish;
        }

        ResortHumanMotion Spawn(Transform level, string label, string model, Vector3 position, float facing, bool seated=false)
        {
            var prefab = System.Array.Find(marketCast ?? System.Array.Empty<GameObject>(), item => item && item.name.StartsWith(model))
                ?? ResortHumanMotion.ClothedModel(model);
            if (!prefab || !level || HomeCompanionImports.ReservedForStory(prefab.name)) return null;
            var actor = new GameObject(label);
            actor.transform.SetParent(level,false);
            actor.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,facing,0));
            var visual = Instantiate(prefab,actor.transform,false);
            ResortHumanMotion.PrepareVisual(visual);
            var palette = new[] { new Color(.62f,.81f,.82f), new Color(.86f,.55f,.34f),
                new Color(.61f,.69f,.46f), new Color(.76f,.64f,.89f), Color.white };
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.name.Contains("suit") || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("baseColorFactor")) continue;
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("baseColorFactor", palette[actors.Count % palette.Length]);
                renderer.SetPropertyBlock(properties);
            }
            if (!visual.TryGetComponent<Animator>(out var animator)) animator=visual.AddComponent<Animator>();
            if (!animator.isHuman)
            {
                var avatar = HelixResidentDialogue.BuildMakeHumanAvatar(visual,visual.GetComponentsInChildren<Transform>(true));
                if (avatar) rigs.Add(avatar);
                if (avatar && avatar.isValid) animator.avatar=avatar;
            }
            animator.runtimeAnimatorController = null;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion=false;
            animator.fireEvents=false;
            var motion=actor.AddComponent<ResortHumanMotion>();
            motion.Exercise=false;
            motion.Seated=seated;
            motion.NormalizeHeight=true;
            motion.Spectating=seated;
            motion.MarketGesture=true;
            motion.CounterLean=label=="Mira" || level.name.StartsWith("Beach BBQ");
            motion.Phase=actors.Count*2.7f;
            actors.Add(actor.transform);
            return motion;
        }

        void OnDestroy()
        {
            foreach(var avatar in rigs) if(avatar) Destroy(avatar);
        }
    }
}
