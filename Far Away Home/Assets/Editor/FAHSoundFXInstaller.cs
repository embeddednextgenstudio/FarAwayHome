using UnityEditor;
using UnityEngine;
using System.IO;
public static class FAHSoundFXInstaller
{
 [MenuItem("Tools/Far Away Home/Audio/Install Realistic Sound FX")]
 public static void Install()
 {
  const string target="Assets/Resources/FAHSoundFX";
  Directory.CreateDirectory(target);AssetDatabase.Refresh();
  int count=0;
  Copy("freesound_community-space-ship-door-open-47688.mp3","door",target,ref count);
  Copy("49053354-jet-pass-313229.mp3","jet",target,ref count);
  Copy("alexis_gaming_cam-camera-appareil-photo-prise-shot-346097.mp3","photo",target,ref count);
  Copy("universfield-menu-button-click-147349.mp3","menu",target,ref count);
  Copy("litupsubway-ui-close-sfx-513359.mp3","close",target,ref count);
  Copy("dragon-studio-dinosaur-growl-487679.mp3","growl",target,ref count);
  Copy("gsmsea-dinosaur-calling-amp-roaring-in-pain-428070.mp3","roar",target,ref count);
  Copy("king_of_the_christmas-fireplace-loop-original-noise-178209.mp3","fire",target,ref count);
  Copy("liecio-calming-rain-257596.mp3","rain",target,ref count);
  Copy("universfield-epic-cinematic-explosion-454857.mp3","explosion",target,ref count);
  Copy("dev_guy-bullet-gunshot-impact-390253.mp3","impact",target,ref count);
  Copy("freesound_community-jet-engine-6753.mp3","engine",target,ref count);
  Copy("vadim_makes_sound-retro-arcade-menu-navigate-554505.mp3","arcade",target,ref count);
  AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("FAH sound effects installed: "+count+"/13");
 }
 static void Copy(string file,string key,string target,ref int count)
 {
  string source="Assets/Realistic Sound FX/"+file,dest=target+"/"+key+".mp3";
  if(!AssetDatabase.LoadAssetAtPath<AudioClip>(source)){Debug.LogWarning("Missing audio: "+source);return;}
  if(AssetDatabase.LoadAssetAtPath<AudioClip>(dest)||AssetDatabase.CopyAsset(source,dest))count++;
 }
}
