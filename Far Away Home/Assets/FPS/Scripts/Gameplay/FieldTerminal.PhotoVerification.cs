#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace FarAwayHome.Gameplay {
public sealed partial class FieldTerminal {
 public string VerifyPhotoRetention(){LoadMessages();bool had=PlayerPrefs.HasKey(MessageSaveKey);string saved=PlayerPrefs.GetString(MessageSaveKey,"");var original=JsonUtility.ToJson(messages);var previous=openThread;var test=new PhoneThread{key="verification:"+Guid.NewGuid(),name="Verification"};messages=new PhoneArchive();messages.threads.Add(test);photoFolderOverride=Path.Combine(Application.temporaryCachePath,"MessengerPhotoVerification-"+Guid.NewGuid().ToString("N"));string report="";
 try{Directory.CreateDirectory(PhotoFolder);var texture=new Texture2D(16,16,TextureFormat.RGB24,false);var pixels=Enumerable.Repeat(new Color(.2f,.5f,.6f),256).ToArray();texture.SetPixels(pixels);texture.Apply();var bytes=texture.EncodeToJPG(72);Destroy(texture);
 for(int i=0;i<12;i++){var m=AddMessage(test,i%2==0,"Retention verification");m.photo=ThreadPhotoPrefix(test.key)+Guid.NewGuid().ToString("N").Substring(0,20);File.WriteAllBytes(PhotoPath(m.photo),bytes);PruneChatPhotos();}
 int count=test.messages.Count(m=>ValidPhotoId(m.photo));if(count!=10)throw new Exception("Expected 10 retained photos, got "+count);var old=test.messages.First(m=>ValidPhotoId(m.photo));string path=PhotoPath(old.photo);old.timestamp=DateTimeOffset.UtcNow.AddDays(-8).ToUnixTimeSeconds();PruneChatPhotos();if(File.Exists(path)||old.photo!=null)throw new Exception("Expired photo not removed");openThread=test;ClearThreadPhotos();if(test.messages.Any(m=>ValidPhotoId(m.photo)))throw new Exception("Clear photos failed");report="PASS: 12 photos reduced to 10; seven-day expiry deletes file; clear removes photos; original messages restored.";
 }finally{foreach(var m in test.messages)DeleteChatPhoto(m);if(Directory.Exists(PhotoFolder))Directory.Delete(PhotoFolder);photoFolderOverride=null;messages=JsonUtility.FromJson<PhoneArchive>(original);openThread=previous==null?null:messages.threads.Find(t=>t.key==previous.key);if(had)PlayerPrefs.SetString(MessageSaveKey,saved);else PlayerPrefs.DeleteKey(MessageSaveKey);PlayerPrefs.Save();}return report;}
}
}
#endif
