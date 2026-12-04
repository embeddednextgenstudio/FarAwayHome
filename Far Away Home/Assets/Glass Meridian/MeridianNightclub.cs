using UnityEngine;
using FarAwayHome.Gameplay;
public sealed class MeridianNightclub : MonoBehaviour
{
    public GameObject Crowd;
    public AudioSource Music;
    public float ActivationDistance=65;
    Camera view;float next;bool active;
    void Start(){if(Crowd)Crowd.SetActive(false);if(Music){Music.volume*=.65f;Music.mute=!GameMusic.Enabled;Music.Stop();}}
    void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;if(!view)view=Camera.main;if(!view)return;
        bool near=(view.transform.position-transform.position).sqrMagnitude<ActivationDistance*ActivationDistance;
        if(near==active)return;active=near;if(Crowd)Crowd.SetActive(near);if(Music){if(near&&GameMusic.Enabled)Music.Play();else Music.Stop();}}
    void OnDisable(){if(Music)Music.Stop();if(Crowd)Crowd.SetActive(false);active=false;}
}
