using UnityEngine;
public sealed class MeridianNightclubBeacon:MonoBehaviour {
public GameObject Visuals;public float Range=260;Camera view;float next;
void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.65f;if(!view)view=Camera.main;if(!view||!Visuals)return;bool near=(view.transform.position-transform.position).sqrMagnitude<Range*Range;if(Visuals.activeSelf!=near)Visuals.SetActive(near);}
}
