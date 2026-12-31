using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(12000)]
    public sealed class ImportedFPSWeapon : MonoBehaviour
    {
        ImportedFPSLibrary library;
        WeaponController weapon;
        GameObject model;
        Animator animator;
        Transform root, main, right, left;
        readonly List<Renderer> hidden = new();
        WeaponAnimationBlend animation;
        AnimationClip current;
        bool cooling, wasVisible;
        float motionEnd;
        bool playerWeapon;
        PlayerWeaponsManager manager;
        bool holstering;
        ImportedFPSWorldGun world;
        public GameObject ImportedModel => model ? model : world ? world.ImportedModel : null;
        public string CurrentMotion => world ? world.CurrentMotion : current ? current.name : "None";
        internal bool HasHands => model && model.activeInHierarchy && hands && hands.enabled;
        SkinnedMeshRenderer hands;

        public void Initialize(ImportedFPSLibrary source, WeaponController target)
        {
            library=source; weapon=target; root=weapon.WeaponRoot.transform;
            playerWeapon=weapon.Owner.GetComponent<PlayerWeaponsManager>();
            manager=weapon.Owner.GetComponent<PlayerWeaponsManager>();
            // Stop competing prototype hands/sway before creating the matched animated rig.
            foreach(var b in weapon.GetComponentsInChildren<MonoBehaviour>(true))
                if(b && (b.GetType().Name=="FarAwayHomeRealHands" || b.GetType().Name=="FarAwayHomeWeaponVisor" ||
                    b.GetType().Name=="FAHOwnSciFiGunAnimation")) b.enabled=false;
            if (!weapon.UsesCleanPresentation)
                foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                    if(r.enabled) { hidden.Add(r); r.enabled=false; }
            if(!playerWeapon)
            {
                world=gameObject.AddComponent<ImportedFPSWorldGun>();
                world.Initialize(source,weapon.Owner,weapon.Owner.GetComponentInChildren<Animator>(),weapon,null);
                return;
            }
            model=Instantiate(source.Model,root);
            ImportedFPSLibrary.RemoveAuthoringCameras(model);
            model.name="Far Away Home · animated weapon and hands";
            model.transform.localPosition=playerWeapon ? new Vector3(.06f,-1.54f,.18f) : new Vector3(-.06f,-1.45f,-.12f);
            model.transform.localRotation=Quaternion.identity;
            model.transform.localScale=Vector3.one;
            foreach(var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer=root.gameObject.layer;
                if(t.name=="Main_j")main=t;
                if(t.name=="RightHand")right=t;
                if(t.name=="LeftHand")left=t;
                if(t.name=="Mag2")foreach(var r in t.GetComponentsInChildren<Renderer>())r.enabled=playerWeapon;
            }
            if (weapon.UsesCleanPresentation)
            {
                hands = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!hands || !main || !left || !right || !hands.sharedMesh || !source.Idle)
                {
                    Destroy(model);
                    model = null;
                    return;
                }
                foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true)) part.enabled = false;
                hands.updateWhenOffscreen = true;
                hands.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hands.receiveShadows = false;
                model.transform.localPosition = -main.localPosition;
            }
            if(!playerWeapon) foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())r.enabled=false;
            animator=model.GetComponent<Animator>();
            if(!animator)animator=model.AddComponent<Animator>();
            animator.applyRootMotion=false;animator.fireEvents=false;
            animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            // Keep existing muzzle object and projectile logic; move it to the new barrel tip.
            if(!weapon.UsesCleanPresentation && main && weapon.WeaponMuzzle)
            {
                if (FAHArmoryPresentation.TryBuild(main, weapon.WeaponName, out var aperture))
                {
                    weapon.WeaponMuzzle.SetParent(main,false);
                    weapon.WeaponMuzzle.localPosition=aperture;
                    weapon.WeaponMuzzle.localRotation=Quaternion.identity;
                }
            }
            animation = new WeaponAnimationBlend(animator);
            weapon.OnShootProcessed+=Shot;
            Play(source.Idle,true);
        }
        void Play(AnimationClip clip, bool loop)
        {
            if (!clip || animation == null) return;
            animation.Play(clip);
            current = clip;
            motionEnd = loop ? float.PositiveInfinity : Time.time + clip.length;
        }

        void Shot()
        {
            if (weapon && !weapon.IsReloading && !(current == library.Fire && Time.time < motionEnd))
                Play(library.Fire, false);
        }
        void Update()
        {
            if(!weapon || !model)return;
            bool visible=root.gameObject.activeInHierarchy;
            if(visible&&!wasVisible)Play(library.Draw,false);
            wasVisible=visible;
            if(!visible)return;
            animation?.UpdateBlend();
            bool down=manager && manager.CurrentSwitchState==PlayerWeaponsManager.WeaponSwitchState.PutDownPrevious && manager.GetActiveWeapon()==weapon;
            if(down&&!holstering)Play(library.Holster,false);
            holstering=down;
            bool reload=weapon.IsReloading;
            if(reload&&!cooling&&!down)Play(library.Reload,false);
            cooling=reload;
            if(Time.time>=motionEnd&&!down)Play(library.Idle,true);
        }
        void LateUpdate()
        {
            if (weapon && weapon.UsesCleanPresentation && model && main && root.gameObject.activeInHierarchy)
            {
                // Keep the animated grip on the authored receiver without moving the gameplay muzzle.
                model.transform.position += root.position - main.position;
            }
            // Prototype scripts can spawn their hands in Start after this installer runs.
            foreach(var r in hidden)if(r)r.enabled=false;
        }
        void OnDisable() => animation?.Pause();
        void OnEnable() => animation?.Resume();
        void OnDestroy(){if(weapon)weapon.OnShootProcessed-=Shot;animation?.Dispose();}
    }
    internal sealed class WeaponAnimationBlend : System.IDisposable
    {
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly Dictionary<AnimationClip, int> inputs = new();
        readonly List<float> startingWeights = new();
        int active = -1;
        float changedAt;

        internal WeaponAnimationBlend(Animator animator)
        {
            graph = PlayableGraph.Create("Weapon animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph);
            var output = AnimationPlayableOutput.Create(graph, "Weapon rig", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        internal void Play(AnimationClip clip)
        {
            if (!inputs.TryGetValue(clip, out int index))
            {
                index = inputs.Count;
                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetApplyPlayableIK(false);
                mixer.SetInputCount(index + 1);
                graph.Connect(playable, 0, mixer, index);
                inputs.Add(clip, index);
                startingWeights.Add(0f);
            }

            for (int i = 0; i < inputs.Count; i++) startingWeights[i] = mixer.GetInputWeight(i);
            if (active < 0) startingWeights[index] = 1f;
            mixer.GetInput(index).SetTime(0d);
            active = index;
            changedAt = Time.time;
            UpdateBlend();
        }

        internal void UpdateBlend()
        {
            float blend = Mathf.Clamp01((Time.time - changedAt) / .085f);
            for (int i = 0; i < inputs.Count; i++)
                mixer.SetInputWeight(i, Mathf.Lerp(startingWeights[i], i == active ? 1f : 0f, blend));
        }

        internal void Pause() { if (graph.IsValid()) graph.Stop(); }
        internal void Resume() { if (graph.IsValid()) graph.Play(); }
        public void Dispose() { if (graph.IsValid()) graph.Destroy(); }
    }
}
