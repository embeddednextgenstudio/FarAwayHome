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
                cinema.clearFlags=CameraClearFlags.SolidColor;
                cinema.backgroundColor=new Color(.025f,.03f,.04f);
                cinema.cullingMask=1<<31;
                cinema.nearClipPlane=.025f;
                cinema.farClipPlane=8f;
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
                foreach(var child in actor.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
                actor.SetActive(true);
                nightmareStage.SetActive(true);
                foreach(var renderer in originalRenderers) if(renderer)renderer.enabled=false;
                var lip=actor.GetComponent<CompanionAudioLipSync>();
                if(lip)lip.enabled=true;
                var head=animator.GetBoneTransform(HumanBodyBones.Head);
                var lightObject=new GameObject("Nightmare key light");
                lightObject.transform.SetParent(nightmareStage.transform);
                var key=lightObject.AddComponent<Light>();
                key.cullingMask=1<<31;
                key.type=LightType.Point;key.range=3f;key.intensity=2f;key.color=new Color(.55f,.65f,1f);
                int seated=Animator.StringToHash("Home Seated Idle");
                if(animator.HasState(0,seated))animator.Play(seated,0,0);
                animator.Update(0);
                homeFade=0f;
                yield return NightmareSnake(actor.transform,head,animator,key);
            }
            finally
            {
                for(int i=0;i<visible.Length;i++)if(originalRenderers[i])originalRenderers[i].enabled=visible[i];
                EndNightmare();
            }
        }

        IEnumerator NightmareShot(Transform actor,Transform head,Light key,float seconds,float distance,string line,bool bedShot=false)
        {
            if(!string.IsNullOrEmpty(line)) Speak("", "Maxime", line, true, actor);
            else StopStoryDialogue();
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

        IEnumerator NightmareSnake(Transform actor, Transform head, Animator animator, Light key)
        {
            if(!head)yield break;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)yield break;
            var material=new Material(shader);
            material.SetColor("_BaseColor",new Color(.19f,.29f,.12f));
            material.SetFloat("_Smoothness",.65f);
            var snake=new GameObject("Nightmare serpent");
            snake.transform.SetParent(nightmareStage.transform);
            var pieces=new Transform[25];
            var jaw=animator.GetBoneTransform(HumanBodyBones.Jaw);
            var jawRotation=jaw?jaw.localRotation:Quaternion.identity;
            try
            {
                for(int i=0;i<pieces.Length;i++)
                {
                    var part=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    part.transform.SetParent(snake.transform);
                    part.layer=31;
                    var collider=part.GetComponent<Collider>();if(collider)collider.enabled=false;
                    part.GetComponent<Renderer>().sharedMaterial=material;
                    float radius=i==0?.032f:Mathf.Lerp(.022f,.009f,i/24f);
                    part.transform.localScale=new Vector3(radius*2,radius*1.6f,radius*2.7f);
                    pieces[i]=part.transform;
                }
                float at=Time.unscaledTime;
                while(!nightmareSkip)
                {
                    if(Keyboard.current?.escapeKey.wasPressedThisFrame==true || Gamepad.current?.buttonEast.wasPressedThisFrame==true){nightmareSkip=true;break;}
                    float t=Time.unscaledTime-at;
                    var leftEye=animator.GetBoneTransform(HumanBodyBones.LeftEye);
                    var rightEye=animator.GetBoneTransform(HumanBodyBones.RightEye);
                    var right=leftEye && rightEye?(rightEye.position-leftEye.position).normalized:actor.right;
                    var forward=Vector3.Cross(right,Vector3.up).normalized;
                    if(forward.sqrMagnitude<.5f)forward=actor.forward;
                    var eyes=leftEye && rightEye?(leftEye.position+rightEye.position)*.5f:head.position+Vector3.up*.035f+forward*.08f;
                    var mouth=eyes-Vector3.up*.075f+forward*.018f;
                    if(jaw)jaw.localRotation=jawRotation*Quaternion.Euler(18f+3f*Mathf.Sin(t*5f),0,0);
                    float length=.24f;
                    for(int i=0;i<pieces.Length;i++)
                    {
                        float u=1-i/24f;
                        pieces[i].position=mouth+forward*(u*length)+right*(Mathf.Sin(u*5f)*u*.035f)-Vector3.up*(u*u*.12f);
                        pieces[i].rotation=Quaternion.LookRotation(forward);
                    }
                    var focus=mouth+Vector3.up*.065f;
                    var offset=forward*.55f;
                    NightmareGrip(animator, true, mouth+forward*.13f-Vector3.up*.04f-right*.025f);
                    NightmareGrip(animator, false, mouth+forward*.19f-Vector3.up*.075f+right*.025f);
                    if(cinema){cinema.fieldOfView=38;cinema.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));}
                    if(key)key.transform.position=focus+offset*.7f;
                    yield return null;
                }
            }
            finally
            {
                if(jaw)jaw.localRotation=jawRotation;
                if(snake)Destroy(snake);
                if(material)Destroy(material);
            }
        }

        static void NightmareGrip(Animator animator,bool left,Vector3 target)
        {
            var upper=animator.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
            var lower=animator.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
            var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
            if(!upper || !lower || !hand)return;
            for(int i=0;i<5;i++)
            {
                lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
                upper.rotation=Quaternion.FromToRotation(hand.position-upper.position,target-upper.position)*upper.rotation;
            }
        }

        void DrawNightmareExit()
        {
            var old=GUI.depth;
            GUI.depth=-1000;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            if(GUI.Button(new Rect(Screen.width-160,Screen.height-65,140,45),"Exit scene"))
                nightmareSkip=true;
            GUI.depth=old;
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
            Cursor.lockState=CursorLockMode.Locked;
            Cursor.visible=false;
        }
    }
}
