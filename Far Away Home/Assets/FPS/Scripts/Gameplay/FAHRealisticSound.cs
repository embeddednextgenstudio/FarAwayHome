using UnityEngine;
namespace FarAwayHome.Gameplay
{
 public static class FAHRealisticSound
 {
  public static AudioClip Clip(string key)=>string.IsNullOrWhiteSpace(key)?null:Resources.Load<AudioClip>("FAHSoundFX/"+key);
  public static UnityEngine.Audio.AudioMixerGroup OutputGroup { get; set; }
  public static void Play(string key,Vector3 position,float volume=.5f,bool spatial=true)
  {
   var clip=Clip(key);if(!clip)return;
   var obj=new GameObject("SFX "+key);obj.transform.position=position;var source=obj.AddComponent<AudioSource>();
   source.playOnAwake=false;source.loop=false;source.clip=clip;source.volume=Mathf.Clamp01(volume);source.outputAudioMixerGroup=OutputGroup;source.spatialBlend=spatial?1:0;source.minDistance=3;source.maxDistance=45;source.dopplerLevel=0;source.Play();
   Object.Destroy(obj,clip.length+1);
  }
 }
}
