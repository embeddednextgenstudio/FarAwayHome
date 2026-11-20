using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay {
public sealed class LakeRaceCourse:MonoBehaviour {
 public LakeWaves Lake;public LakeJetSki[] Racers;public Transform[] Gates;public Transform Dock;public NavMeshData DockNavigation;public int RequiredLaps=3;public string ScoreKey="FarAwayHome.LakeRace.Best.v1";
 NavMeshDataInstance navigation;float startAt;string result;float resultUntil;Vector3[] previous;GUIStyle style;public bool Racing{get;private set;}public bool CountingDown{get;private set;}public float Elapsed=>Mathf.Max(0,Time.time-startAt);
 LakeJetSki[] introOriginalRoster;bool[] introExtraActive;
 internal void LimitIntroRacers(){if(introOriginalRoster!=null||Racers.Length<=3)return;introOriginalRoster=Racers;introExtraActive=new bool[Racers.Length];for(int i=3;i<Racers.Length;i++){introExtraActive[i]=Racers[i].gameObject.activeSelf;Racers[i].gameObject.SetActive(false);}Racers=new[]{Racers[0],Racers[1],Racers[2]};}
 void RestoreIntroRoster(){if(introOriginalRoster==null)return;Racers=introOriginalRoster;introOriginalRoster=null;for(int i=3;i<Racers.Length;i++)Racers[i].gameObject.SetActive(introExtraActive[i]);introExtraActive=null;}
 void OnEnable(){if(DockNavigation)navigation=NavMesh.AddNavMeshData(DockNavigation);}
 void Start(){if(!GetComponent<LakeRaceIntroduction>())gameObject.AddComponent<LakeRaceIntroduction>();previous=new Vector3[Racers.Length];for(int i=0;i<Racers.Length;i++)previous[i]=Racers[i].transform.position;}
 public bool StartRace(){if(Racing||CountingDown||Racers==null||Racers.Length<1||!Racers[0].IsDriving||Gates.Length<3)return false;result=null;CountingDown=true;startAt=Time.time+3;
  var forward=(Gates[1].position-Gates[0].position).normalized;forward.y=0;var rot=Quaternion.LookRotation(forward);var right=rot*Vector3.right;
  for(int i=0;i<Racers.Length;i++){var ski=Racers[i];if(i>0)ski.SeatAI();var p=Gates[0].position-forward*i*3+right*(i-1.5f)*2.4f;p.y=Lake.HeightAt(p);ski.ResetRacer(p,rot);previous[i]=p;}return true;}
 public void CancelRace(){Racing=CountingDown=false;if(Racers==null)return;for(int i=1;i<Racers.Length;i++){Racers[i].ReleaseAI();var p=Lake.transform.TransformPoint(new Vector3(-88,0,12+i*5));p.y=Lake.HeightAt(p);Racers[i].ResetRacer(p,Quaternion.Euler(0,90,0));}RestoreIntroRoster();}
 public bool CheckGate(LakeJetSki ski,Vector3 from,Vector3 to){if(!Racing||ski.FinishedAt>=0)return false;var center=Gates[ski.NextGate].position;center.y=from.y;to.y=from.y;var delta=to-from;float u=delta.sqrMagnitude>.001f?Mathf.Clamp01(Vector3.Dot(center-from,delta)/delta.sqrMagnitude):0;if((from+delta*u-center).sqrMagnitude>8*8)return false;
  if(ski.NextGate==0){ski.Laps++;if(ski.Laps>=RequiredLaps){ski.FinishedAt=Elapsed;if(ski==Racers[0])FinishRace();return true;}}ski.NextGate=(ski.NextGate+1)%Gates.Length;return true;}
 void Update(){if(LakeRaceIntroduction.IsActive)return;if(CountingDown&&Time.time>=startAt){CountingDown=false;Racing=true;}if(!Racing)return;for(int i=0;i<Racers.Length;i++){var ski=Racers[i];CheckGate(ski,previous[i],ski.transform.position);previous[i]=ski.transform.position;if(!Racing)break;}}
 void FinishRace(){foreach(var ski in Racers)if(ski)ski.FinishVoice();float time=Racers[0].FinishedAt;int place=1;for(int i=1;i<Racers.Length;i++)if(Racers[i].FinishedAt>=0&&Racers[i].FinishedAt<time)place++;float best=PlayerPrefs.GetFloat(ScoreKey,float.MaxValue);if(time<best){PlayerPrefs.SetFloat(ScoreKey,time);PlayerPrefs.Save();}result="FINISHED · "+place+" / "+Racers.Length+" · "+time.ToString("F1")+" s";resultUntil=Time.time+15;CancelRace();}
 void OnDisable(){CancelRace();if(navigation.valid)navigation.Remove();}
 void OnGUI(){if(LakeRaceIntroduction.IsActive||PhotoMode.IsActive||Racers==null||Racers.Length==0||!Racers[0].IsDriving)return;float uiScale=Mathf.Clamp(Screen.height/900f,.7f,1.8f);style??=new GUIStyle(GUI.skin.box){fontSize=20,alignment=TextAnchor.MiddleCenter};style.fontSize=Mathf.RoundToInt(23*uiScale);string text;
  if(CountingDown)text="RACE STARTS IN "+Mathf.CeilToInt(startAt-Time.time);else if(Racing){var p=Racers[0];text="LAKE HELIX · LAP "+Mathf.Min(p.Laps+1,RequiredLaps)+" / "+RequiredLaps+" · GATE "+(p.NextGate+1)+" / "+Gates.Length+" · "+Elapsed.ToString("F1")+" s";}else if(result!=null&&Time.time<resultUntil)text=result;else text="LAKE HELIX · R / X to race companions · 3 laps · Follow numbered buoy gates";
  GUI.Box(new Rect((Screen.width-760*uiScale)*.5f,Screen.height*.16f,760*uiScale,44*uiScale),text,style);
 }
}
}
