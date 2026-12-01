using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public static class MaximeNightmare
    {
        public static bool Play() => MarsInvasion.TryPlayNightmare();
    }

    internal sealed partial class MarsInvasion
    {
        bool nightmareActive;
        bool nightmareSkip;
        GameObject nightmareStage;
        public static bool TryPlayNightmare()
        {
            var director = FindAnyObjectByType<MarsInvasion>();
            if (!director || !director.player || !director.player.PlayerCamera ||
                director.nightmareActive || CapturesInput || director.freeJet ||
                director.phase != Phase.Patrol) return false;
            CompanionBedSleep companion = null;
            foreach (var candidate in FindObjectsByType<CompanionBedSleep>(FindObjectsSortMode.None))
                if (MaximeVoice.IsMaxime(candidate) && candidate.HomeSleepAnchor) { companion = candidate; break; }
            if (!companion) return false;
            director.nightmareActive = true;
            director.nightmareSkip = false;
            director.StartCoroutine(director.Nightmare(companion));
            return true;
        }

        IEnumerator Nightmare(CompanionBedSleep companion)
        {
            var bed = companion.HomeSleepAnchor;
            var anchor = companion.HomeActivityAnchor ? companion.HomeActivityAnchor : bed;
            var position = bed.position;
            var rotation = bed.rotation;
            var originalRenderers = companion.GetComponentsInChildren<Renderer>(true);
            var visible = new bool[originalRenderers.Length];
            for (int i=0;i<visible.Length;i++) visible[i]=originalRenderers[i].enabled;
            try
            {
                TakeCamera();
                homeFade=1f;
                nightmareStage=new GameObject("Maxime - The Nightmare");
                nightmareStage.SetActive(false);
                var actor=Instantiate(companion.gameObject,nightmareStage.transform);
                foreach(var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled=false;
                foreach(var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                foreach(var agent in actor.GetComponentsInChildren<NavMeshAgent>(true)) agent.enabled=false;
                foreach(var audio in actor.GetComponentsInChildren<AudioSource>(true)) audio.enabled=false;
                foreach(var camera in actor.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
                foreach(var listener in actor.GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
                var animator=actor.GetComponentInChildren<Animator>(true);
                if(!animator || !animator.isHuman) yield break;
                animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                for(int i=1;i<animator.layerCount;i++) animator.SetLayerWeight(i,0);
                actor.transform.SetPositionAndRotation(anchor.position,anchor.rotation);
                actor.SetActive(true);
                nightmareStage.SetActive(true);
                foreach(var renderer in originalRenderers) if(renderer)renderer.enabled=false;
                var lip=actor.GetComponent<CompanionAudioLipSync>();
                if(lip)lip.enabled=true;
                var head=animator.GetBoneTransform(HumanBodyBones.Head);
                var lightObject=new GameObject("Nightmare key light");
                lightObject.transform.SetParent(nightmareStage.transform);
                var key=lightObject.AddComponent<Light>();
                key.type=LightType.Point;key.range=3f;key.intensity=2f;key.color=new Color(.55f,.65f,1f);
                int seated=Animator.StringToHash("Home Seated Idle");
                if(animator.HasState(0,seated))animator.Play(seated,0,0);
                animator.Update(0);
                yield return NightmareShot(actor.transform,head,key,8f,1.1f,"I can still hear them. Every time I close my eyes.");
                if(nightmareSkip)yield break;
                yield return NightmareShot(actor.transform,head,key,10f,.72f,"I don't want to feel this way anymore.");
                if(nightmareSkip)yield break;
                yield return NightmareShot(actor.transform,head,key,9f,.85f,"No. I want to live. I need to hold on.");
                if(nightmareSkip)yield break;
                yield return HomeFade(1f,1.1f);
                StopStoryDialogue();
                actor.transform.SetPositionAndRotation(position,rotation);
                int sleeping=Animator.StringToHash(companion.SleepingStateName);
                if(animator.HasState(0,sleeping))animator.Play(sleeping,0,0);
                animator.Update(0);
                yield return NightmareShot(actor.transform,head,key,7f,.95f,"It was just a dream... just a dream.",true);
                if(!nightmareSkip)yield return HomeFade(1f,1.2f);
            }
            finally
            {
                for(int i=0;i<visible.Length;i++)if(originalRenderers[i])originalRenderers[i].enabled=visible[i];
                EndNightmare();
            }
        }

        IEnumerator NightmareShot(Transform actor,Transform head,Light key,float seconds,float distance,string line,bool bedShot=false)
        {
            Speak("", "Maxime", line, true, actor);
            float at=Time.unscaledTime;
            while(!nightmareSkip && Time.unscaledTime-at<seconds)
            {
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true || Gamepad.current?.buttonEast.wasPressedThisFrame==true){nightmareSkip=true;break;}
                float elapsed=Time.unscaledTime-at;
                var focus=head?head.position:actor.position+Vector3.up*1.5f;
                var offset=actor.forward*distance+actor.right*.24f+Vector3.up*(bedShot?.65f:.12f);
                if(cinema){cinema.fieldOfView=42;cinema.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));}
                if(key)key.transform.position=focus+offset*.7f+Vector3.up*.25f;
                homeFade=Mathf.MoveTowards(homeFade,0,Time.unscaledDeltaTime);
                yield return null;
            }
        }

        void EndNightmare()
        {
            if(!nightmareActive)return;
            nightmareActive=false;
            StopStoryDialogue();
            if(nightmareStage)Destroy(nightmareStage);
            nightmareStage=null;
            homeFade=0;
            ReleaseCamera();
        }
    }
}
