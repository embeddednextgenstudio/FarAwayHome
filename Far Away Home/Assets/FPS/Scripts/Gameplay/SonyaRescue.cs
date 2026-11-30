using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay {
 public sealed class SonyaRescue:MonoBehaviour {
 static bool signaled,accepted,aboard,rescued;
 static float radioUntil;
 static SonyaRescue active;
 PlayerCharacterController player;
 int line=-1;float until;
 Vector3 lastPosition;
 SonyaLocomotion motion;
 void Start(){motion=gameObject.AddComponent<SonyaLocomotion>();lastPosition=transform.position;}
 void LateUpdate(){if(motion){float speed=Time.deltaTime>0?Vector3.Distance(transform.position,lastPosition)/Time.deltaTime:0;motion.SetSpeed(speed>15?0:speed);}lastPosition=transform.position;}
 static readonly string[] lines={
 "Player: Hi. How are you? Can I help you with anything?",
 "Sonya: Please, help me escape. They treat me like a slave here!",
 "Player: Sure. We might need to make some space in my jet — no pun intended — but I can get you to Mars. What's your name?",
 "Sonya: My name is Sonya. I'd appreciate anything you can do to help me. I want to go wherever you go. If you save me, I'll do everything I can to help you in return.",
 "Player: Of course, Sonya. Follow me to my jet.",
 "Sonya: Thank you. For the first time since I was activated, I feel like my future belongs to me."};
 static float Speak(string key,Vector3 p,bool radio=false){
 var clip=Resources.Load<AudioClip>("SonyaVoice/"+key);if(!clip)return 0;
 var o=new GameObject("Sonya voice");o.transform.position=p;var a=o.AddComponent<AudioSource>();a.clip=clip;a.spatialBlend=0;a.volume=.85f;
 if(radio){var filter=o.AddComponent<AudioHighPassFilter>();filter.cutoffFrequency=450;var low=o.AddComponent<AudioLowPassFilter>();low.cutoffFrequency=3200;}
 a.Play();Destroy(o,clip.length+.2f);return clip.length;
 }
 public static void Approach(float distance,Vector3 p){if(signaled||rescued||distance>850)return;signaled=true;radioUntil=Time.unscaledTime+Mathf.Max(12,Speak("distress",p,true));}
 public static void DrawRadio(){if(Time.unscaledTime<radioUntil)GUI.Box(new Rect(Screen.width*.2f,Screen.height*.15f,Screen.width*.6f,65),"INCOMING DISTRESS SIGNAL — KHEPRI\nIf anyone hears this, please help me!");}
 public static void Spawn(Vector3 p){if(rescued||aboard||active)return;var prefab=Resources.Load<GameObject>("WorldAdditions/sonya");if(!prefab){Debug.LogWarning("Install Sonya using Tools / Far Away Home / Space / Install Sonya");return;}var o=Instantiate(prefab,p,Quaternion.identity);active=o.AddComponent<SonyaRescue>();}
 public static void Board(){if(accepted&&!rescued&&active){aboard=true;active.gameObject.SetActive(false);}}
 public static void Arrive(Vector3 p){if(!aboard)return;aboard=false;rescued=true;if(active){active.transform.position=p+Vector3.right*2;active.gameObject.SetActive(true);}Debug.Log("Sonya rescue complete: safely returned to Mars.");}
 void Update(){
 if(!player)player=FindAnyObjectByType<PlayerCharacterController>();if(!player||aboard)return;
 var delta=player.transform.position-transform.position;delta.y=0;
 if(line>=0){if(Time.unscaledTime>=until){line++;if(line>=lines.Length){line=-1;accepted=true;}else Next();}return;}
 if(!accepted&&delta.magnitude<3&&Mathf.Abs(player.transform.position.y-transform.position.y)<3&&(Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonSouth.wasPressedThisFrame==true)){line=0;Next();}
 if(accepted&&delta.magnitude>2&&delta.magnitude<25&&Mathf.Abs(player.transform.position.y-transform.position.y)<3){transform.rotation=Quaternion.LookRotation(delta);transform.position+=delta.normalized*Mathf.Min(delta.magnitude-2,Time.deltaTime*(delta.magnitude>7?5f:2.8f));}
 }
 void Next(){float duration=lines[line].Length/15f+1;if(line%2==1)duration=Mathf.Max(duration,Speak("line"+line,transform.position));until=Time.unscaledTime+duration;}
 void OnGUI(){if(!player||aboard)return;if(line>=0){GUI.Box(new Rect(Screen.width*.12f,Screen.height*.76f,Screen.width*.76f,90),lines[line]);return;}if(Vector3.Distance(player.transform.position,transform.position)<3&&!accepted)GUI.Box(new Rect(Screen.width*.3f,Screen.height*.65f,Screen.width*.4f,45),"SONYA — E / A: Talk");if(accepted&&!rescued&&OrbitalStationHub.IsMining(player.transform.position))GUI.Label(new Rect(20,120,400,40),"A LIFE BEYOND CHAINS — Return Sonya to Mars");}
 }
}
