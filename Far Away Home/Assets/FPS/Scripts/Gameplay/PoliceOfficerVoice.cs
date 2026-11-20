using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Baked voice clips only: no Python or speech-model inference in the running game.</summary>
    [DisallowMultipleComponent]
    public sealed class PoliceOfficerVoice : MonoBehaviour
    {
        public PoliceVoiceProfile Profile;
        public bool VoiceEnabled=true;
        public string LastLine {get;private set;}
        public PoliceVoiceContext LastContext {get;private set;}
        public bool IsSpeaking=>voice && voice.isPlaying;
        AudioSource voice;
        float nextPatrol, nextSpeech, subtitleUntil;
        int previous=-1;
        static PoliceOfficerVoice talking;
        static float globalUntil;
        GUIStyle caption;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetVoices(){talking=null;globalUntil=0;}
        void Awake()
        {
            if(!Profile)Profile=Resources.Load<PoliceVoiceProfile>("PoliceVoiceHeyGen") ?? Resources.Load<PoliceVoiceProfile>("PoliceVoiceGPT");
            var emitter=new GameObject("Police voice speaker");emitter.transform.SetParent(transform,false);emitter.transform.localPosition=Vector3.up*1.5f;
            voice=emitter.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=1;
            voice.minDistance=3;voice.maxDistance=28;voice.rolloffMode=AudioRolloffMode.Linear;
            nextPatrol=Time.time+Random.Range(18,35);
        }
        internal void Patrol(Vector3 listener)
        {
            if(Time.time<nextPatrol || (listener-transform.position).sqrMagnitude>16*16)return;
            nextPatrol=Time.time+Random.Range(45,75);TrySpeak(PoliceVoiceContext.Patrol);
        }
        public bool TrySpeak(PoliceVoiceContext context,bool urgent=false)
        {
            if(!VoiceEnabled||!Profile||Profile.Lines==null||PhotoMode.IsActive||CompanionDialogue.Current||FieldTerminal.CapturesInput)return false;
            if(Time.time<globalUntil && talking!=this)return false;
            if(!urgent && (Time.time<nextSpeech||voice.isPlaying))return false;
            var camera=Camera.main;if(camera && (camera.transform.position-transform.position).sqrMagnitude>30*30)return false;
            var choices=new List<int>();for(int i=0;i<Profile.Lines.Length;i++)if(Profile.Lines[i]!=null&&Profile.Lines[i].Context==context&&Profile.Lines[i].Clip)choices.Add(i);
            if(choices.Count==0)return false;
            int choice=Random.Range(0,choices.Count);if(choices.Count>1&&choices[choice]==previous)choice=(choice+1)%choices.Count;
            previous=choices[choice];var line=Profile.Lines[previous];
            if(line.Clip.loadState!=AudioDataLoadState.Loaded)line.Clip.LoadAudioData();
            voice.Stop();voice.PlayOneShot(line.Clip,Profile.Volume);talking=this;
            LastLine=line.Text;LastContext=context;subtitleUntil=Time.unscaledTime+line.Clip.length+.5f;
            nextSpeech=Time.time+Mathf.Max(8,line.Clip.length+2);globalUntil=Time.time+line.Clip.length+.75f;
            return true;
        }
        void OnDisable(){if(voice)voice.Stop();if(talking==this){talking=null;globalUntil=0;}}
        void OnGUI()
        {
            if(talking!=this||Time.unscaledTime>subtitleUntil||PhotoMode.IsActive||CompanionDialogue.Current||FieldTerminal.CapturesInput)return;
            caption??=new GUIStyle(GUI.skin.box){wordWrap=true};caption.fontSize=Mathf.Max(18,Mathf.RoundToInt(Screen.height/48f));
            float width=Mathf.Min(Screen.width-40,820);GUI.Box(new Rect((Screen.width-width)/2,Screen.height*.72f,width,60),"POLICE: "+LastLine,caption);
        }
    }
}
