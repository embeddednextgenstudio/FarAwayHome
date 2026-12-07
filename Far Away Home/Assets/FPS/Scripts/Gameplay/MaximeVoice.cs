using System;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace FarAwayHome.Gameplay {
 public static class MaximeVoice {
  public static bool IsMaxime(Component actor){
   if(!actor)return false;
   var home=actor.GetComponent<CompanionBedSleep>();
   return (home && string.Equals(home.CompanionName,"Maxime",StringComparison.OrdinalIgnoreCase)) || actor.gameObject.name.StartsWith("MainHub_FemaleSoldier_Companion",StringComparison.Ordinal);
  }
  public static bool IsPlayerName(string name) => string.Equals(name,"Maximus",StringComparison.OrdinalIgnoreCase) || string.Equals(name,"Maxim",StringComparison.OrdinalIgnoreCase) || string.Equals(name,"Max",StringComparison.OrdinalIgnoreCase); 
  public static string Key(string line){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(line.Trim()))).Replace("-","").ToLowerInvariant();
  }
  // Player speech lives on a separate object, never on a companion's facial audio source.
  static AudioSource playerSpeech;
  public static AudioSource PlayerSpeech {
   get {
    if(!playerSpeech){
     var go=new GameObject("Maximus player speech");
     UnityEngine.Object.DontDestroyOnLoad(go);
     playerSpeech=go.AddComponent<AudioSource>();
     playerSpeech.playOnAwake=false;
     playerSpeech.spatialBlend=0f;
    }
    return playerSpeech;
   }
  }
  public static AudioClip Player(string line,AudioClip fallback=null){
   if(string.IsNullOrWhiteSpace(line))return fallback;
   var key=Key(line);
   var clip=Resources.Load<AudioClip>("MaximVoiceMichael/"+key);
   if(!clip)clip=Resources.Load<AudioClip>("MaximVoiceAdam/"+key);
   if(!clip)clip=Resources.Load<AudioClip>("MaximVoice/"+key);
   return clip?clip:fallback;
  }
  internal static bool IsBlockedCallout(string label) => !string.IsNullOrEmpty(label) &&
      label.IndexOf("motherfuck", StringComparison.OrdinalIgnoreCase) >= 0;
  public static AudioClip Resolve(string line,AudioClip fallback){
   if(IsBlockedCallout(line) || (fallback && IsBlockedCallout(fallback.name))) return null;
   if(string.IsNullOrWhiteSpace(line))return fallback;
   var clip=Resources.Load<AudioClip>("MaximeVoice/"+Key(line));
   return clip?clip:fallback;
  }
 }
}
