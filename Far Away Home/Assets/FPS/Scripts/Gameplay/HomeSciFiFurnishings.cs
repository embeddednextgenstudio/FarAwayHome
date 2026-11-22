using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace FarAwayHome.Gameplay
{
    // Render-only upgrade: retain the authored navigation, mattress colliders and activity anchors.
    public sealed class HomeSciFiFurnishings:MonoBehaviour
    {
        readonly HashSet<CompanionResidenceRooms> furnished=new();
        GameObject bed,display;
        readonly System.Collections.Generic.List<GameObject> visuals=new();
        float nextVisibility;
        void Update(){if(Time.unscaledTime<nextVisibility)return;nextVisibility=Time.unscaledTime+1;var camera=Camera.main;if(!camera)return;foreach(var visual in visuals)if(visual){bool near=(visual.transform.position-camera.transform.position).sqrMagnitude<120*120;if(visual.activeSelf!=near)visual.SetActive(near);}}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        static void Loaded(Scene scene,LoadSceneMode mode){if(scene.name=="Main_Scene"&&!FindAnyObjectByType<HomeSciFiFurnishings>())new GameObject("Supplied sci-fi home furnishings").AddComponent<HomeSciFiFurnishings>();}
        IEnumerator Start()
        {
            var request=Resources.LoadAsync<GameObject>("WorldAdditions/scifi-ish-bed");yield return request;bed=request.asset as GameObject;
            request=Resources.LoadAsync<GameObject>("WorldAdditions/scifi-display-earth");yield return request;display=request.asset as GameObject;
            for(int i=0;i<30;i++){foreach(var home in FindObjectsByType<CompanionResidenceRooms>())if(home&&furnished.Add(home))Install(home);yield return new WaitForSeconds(1);}
        }
        public int Install(CompanionResidenceRooms home)
        {
            if(!bed)bed=Resources.Load<GameObject>("WorldAdditions/scifi-ish-bed");if(!display)display=Resources.Load<GameObject>("WorldAdditions/scifi-display-earth");
            if(!bed||home.Bedrooms==null)return 0;int count=0;
            foreach(var room in home.Bedrooms)
            {
                if(room?.Mattress==null)continue;var mattress=room.Mattress;var parent=mattress.transform.parent;
                if(parent.Find("Supplied SciFi-ish Bed"))continue;
                var visual=Instantiate(bed,parent);visual.name="Supplied SciFi-ish Bed";
                visuals.Add(visual);
                var center=mattress.transform.TransformPoint(mattress.center);float length=Vector3.Scale(mattress.size,mattress.transform.lossyScale).z;float scale=Mathf.Clamp(length/2.3f,.8f,1.3f);
                visual.transform.SetPositionAndRotation(center,mattress.transform.rotation);visual.transform.localScale=Vector3.one*scale;
                // Imported mattress surface is approximately 0.44m above its base.
                visual.transform.position+=Vector3.up*(mattress.transform.lossyScale.y*mattress.size.y*.5f-.44f*scale);
                foreach(var collider in visual.GetComponentsInChildren<Collider>())collider.enabled=false;
                foreach(var light in visual.GetComponentsInChildren<Light>())light.enabled=false;
                foreach(Transform item in parent)if(item.name=="Mattress"||item.name=="Bed Frame"||item.name=="Pillow")foreach(var renderer in item.GetComponentsInChildren<Renderer>())renderer.forceRenderingOff=true;
                if(display)
                {
                    var holo=Instantiate(display,parent);holo.name="Supplied Earth holographic display";holo.transform.SetPositionAndRotation(center+mattress.transform.right*1.35f+mattress.transform.forward*.55f+Vector3.up*.75f,mattress.transform.rotation*Quaternion.Euler(0,270,0));holo.transform.localScale=Vector3.one*.45f;
                    visuals.Add(holo);
                    foreach(var collider in holo.GetComponentsInChildren<Collider>())collider.enabled=false;
                    foreach(var light in holo.GetComponentsInChildren<Light>())light.enabled=false;
                }
                count++;
            }
            return count;
        }
    }
}
