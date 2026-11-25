using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace FarAwayHome.Gameplay {
public sealed partial class FieldTerminal {
 const int PhotosPerChat=10,TotalPhotos=100;
 readonly Dictionary<string,Texture2D> chatPhotos=new();float nextPhotoSend,nextPhotoPrune;GameObject selfieActor;
 string photoFolderOverride;
 string PhotoFolder=>photoFolderOverride??Path.Combine(Application.persistentDataPath,"MessengerPhotos");
 string PhotoPath(string id)=>Path.Combine(PhotoFolder,id+".jpg");
 bool ValidPhotoId(string id)=>!string.IsNullOrEmpty(id)&&id.Length==32&&id.All(c=>c>='0'&&c<='9'||c>='a'&&c<='f');
 string ThreadPhotoPrefix(string key){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","").Substring(0,12).ToLowerInvariant();}
 void DeleteChatPhoto(PhoneMessage m){if(!ValidPhotoId(m.photo))return;try{if(File.Exists(PhotoPath(m.photo)))File.Delete(PhotoPath(m.photo));}catch(IOException){}catch(UnauthorizedAccessException){}if(chatPhotos.TryGetValue(m.photo,out var tex)){if(tex)Destroy(tex);chatPhotos.Remove(m.photo);}m.photo=null;}
 void PruneChatPhotos(){if(messages==null)return;long oldest=DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds();var all=messages.threads.SelectMany(t=>t.messages).Where(m=>ValidPhotoId(m.photo)).OrderByDescending(m=>m.timestamp).ToList();foreach(var t in messages.threads){int count=0;foreach(var m in t.messages.AsEnumerable().Reverse())if(ValidPhotoId(m.photo)&&(++count>PhotosPerChat||m.timestamp<oldest||!File.Exists(PhotoPath(m.photo))))DeleteChatPhoto(m);}foreach(var m in all.Skip(TotalPhotos))DeleteChatPhoto(m);
 // Only files owned by this feature are touched; ordinary game screenshots are untouched.
 try{if(Directory.Exists(PhotoFolder)){var keep=new HashSet<string>(messages.threads.SelectMany(t=>t.messages).Where(m=>ValidPhotoId(m.photo)).Select(m=>m.photo));foreach(var path in Directory.GetFiles(PhotoFolder,"*.jpg")){string id=Path.GetFileNameWithoutExtension(path);if(ValidPhotoId(id)&&!keep.Contains(id))File.Delete(path);}}}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 Texture2D ChatPhoto(string id){if(!ValidPhotoId(id))return null;if(chatPhotos.TryGetValue(id,out var tex))return tex;try{var path=PhotoPath(id);if(!File.Exists(path)||new FileInfo(path).Length>300000)return null;tex=new Texture2D(2,2,TextureFormat.RGB24,false);if(!tex.LoadImage(File.ReadAllBytes(path),true)){Destroy(tex);return null;}if(chatPhotos.Count>=4){var first=chatPhotos.First();if(first.Value)Destroy(first.Value);chatPhotos.Remove(first.Key);}chatPhotos[id]=tex;return tex;}catch(IOException){return null;}}
 bool CanSendPhoto(CompanionBedSleep subject){if(HomeCompanionComputer.DevelopmentUnlocked||CompanionBedSleep.IsRomanceActive)return false;if(!subject)return true;
 // Never auto-photograph models in bathing/sleeping or adult poses.
 return subject.CanSpeakGameplay&&!subject.VehicleSeated&&!subject.IsSeparated&&!subject.IsInHomeBed&& !subject.GetComponent<PoolActorSwimmer>()&&subject.GetComponentInChildren<Animator>();}
 public bool SendChatPhoto(bool selfie=false){if(openThread==null||!chatAlly||!Player||HasAnyCall||!CanSendPhoto(chatAlly))return false;if(Time.unscaledTime<nextPhotoSend||selfieActor){messageStatus="Give the camera a moment.";return false;}nextPhotoSend=Time.unscaledTime+10;if(selfie){StartCoroutine(PrepareSelfie(openThread,chatAlly));return true;}return CaptureChatPhoto(openThread,chatAlly,false);}
 IEnumerator PrepareSelfie(PhoneThread thread,CompanionBedSleep subject){var activities=Player.GetComponent<PlayerCompanionActivities>();if(!activities||!activities.Avatar)yield break;selfieActor=Instantiate(activities.Avatar,new Vector3(0,-10000,0),Quaternion.identity);selfieActor.name="Temporary commlink selfie avatar";HeroCelLighting.Attach(selfieActor);foreach(var collider in selfieActor.GetComponentsInChildren<Collider>())collider.enabled=false;messageStatus="Taking your photo…";float deadline=Time.unscaledTime+15;while(selfieActor&&Time.unscaledTime<deadline){var skins=selfieActor.GetComponentsInChildren<SkinnedMeshRenderer>();if(skins.Length>0&&Array.Exists(skins,s=>s.sharedMesh&&s.sharedMesh.vertexCount>0)){yield return null;break;}yield return null;}if(selfieActor){if(!CaptureChatPhoto(thread,subject,true,selfieActor))messageStatus="Couldn't prepare the photo. Try again.";Destroy(selfieActor);selfieActor=null;}}
 bool CaptureChatPhoto(PhoneThread thread,CompanionBedSleep subject,bool outgoing,GameObject preparedActor=null){
 if(!CanSendPhoto(subject))return false;GameObject studio=null;Camera camera=null;RenderTexture rt=null;Texture2D photo=null;var meshes=new List<Mesh>();var previous=RenderTexture.active;
 try{studio=new GameObject("Temporary commlink photo stage");studio.transform.position=new Vector3(0,-10000,0);var actor=preparedActor?preparedActor:outgoing?Player.GetComponent<PlayerCompanionActivities>()?.Avatar:subject.gameObject;if(!actor)return false;
 // Bake only current visible geometry, never clone AI, physics, audio or companion scripts.
 var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>();Bounds bounds=default;bool first=true;
 void BakeActor(GameObject source,Vector3 offset,bool activeOnly){foreach(var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>()){if(!skin.enabled||(activeOnly&&!skin.gameObject.activeInHierarchy))continue;var mesh=new Mesh();skin.BakeMesh(mesh);meshes.Add(mesh);var g=new GameObject("Photo geometry");g.layer=31;g.transform.SetParent(studio.transform,false);g.transform.localPosition=offset+source.transform.InverseTransformPoint(skin.transform.position);g.transform.localRotation=Quaternion.Inverse(source.transform.rotation)*skin.transform.rotation;g.transform.localScale=skin.transform.lossyScale;g.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterials=skin.sharedMaterials;if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}}
 BakeActor(actor,Vector3.zero,!outgoing);bool group=false;if(!outgoing&&UnityEngine.Random.value<.35f){var other=PhoneContacts().Find(c=>c!=subject&&CanSendPhoto(c)&&(c.transform.position-subject.transform.position).sqrMagnitude<20*20);if(other){BakeActor(other.gameObject,Vector3.right*1.1f,true);group=true;}}
 if(first)return false;camera=new GameObject("One-shot commlink camera").AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.05f,.11f,.16f);camera.fieldOfView=35;camera.nearClipPlane=.05f;camera.farClipPlane=20;camera.allowHDR=false;var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.renderShadows=false;data.requiresColorTexture=false;data.requiresDepthTexture=false;
 Vector3 focus=bounds.center+Vector3.up*bounds.extents.y*.35f;camera.transform.position=focus+new Vector3(.25f,.06f,Mathf.Max(1.8f,Mathf.Max(bounds.size.y*1.35f,bounds.size.x*1.4f)));camera.transform.LookAt(focus);rt=new RenderTexture(512,288,16);rt.Create();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;photo=new Texture2D(512,288,TextureFormat.RGB24,false);photo.ReadPixels(new Rect(0,0,512,288),0,0);photo.Apply();Directory.CreateDirectory(PhotoFolder);string id=ThreadPhotoPrefix(thread.key)+Guid.NewGuid().ToString("N").Substring(0,20);File.WriteAllBytes(PhotoPath(id),photo.EncodeToJPG(72));var message=AddMessage(thread,outgoing,outgoing?"A photo for you.":group?"A photo of us together.":"A little hello from me.");message.photo=id;PruneChatPhotos();SaveMessages();messageStatus="Photos expire after 7 days · newest 10 per chat";return true;
 }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){messageStatus="Photo storage unavailable.";return false;}
 finally{RenderTexture.active=previous;if(photo)Destroy(photo);if(rt){rt.Release();Destroy(rt);}if(camera)Destroy(camera.gameObject);if(studio)Destroy(studio);foreach(var mesh in meshes)Destroy(mesh);}}
 void ClearThreadPhotos(){if(openThread==null)return;foreach(var m in openThread.messages)DeleteChatPhoto(m);SaveMessages();messageStatus="This chat's photos were cleared.";}
 void DisposeChatPhotos(){if(selfieActor)Destroy(selfieActor);selfieActor=null;foreach(var tex in chatPhotos.Values)if(tex)Destroy(tex);chatPhotos.Clear();}
 void DrawPhotoActions(){if(GUI.Button(new Rect(755,487,95,32),"Photo",replySelection==15?selected:button))SendChatPhoto(true);if(GUI.Button(new Rect(855,487,107,32),"Clear photos",replySelection==16?selected:button))ClearThreadPhotos();}
 string[] ActivityNames={"Workout","Nightclub","Jet ski","Beach"};
 string DestinationKey(int index) => index switch
 {
     0 => "Sports Center", 1 => "Nightclub", 2 => "Jet ski", 4 => "Beach Concert", _ => "Beach Resort"
 };
 Location? ActivityLocation(int index)
 {
     if (Locations == null) return null;
     string key = DestinationKey(index);
     foreach (var location in Locations)
         if (location.Point && location.Point.gameObject.activeInHierarchy &&
             (location.Name?.IndexOf(key,StringComparison.OrdinalIgnoreCase) ?? -1) >= 0)
             return location;
     return null;
 }
 public void SendActivityInvitation(int index)
 {
     if (index >= 0 && index < ActivityNames.Length)
         SendAllyMessage("Let's meet for " + ActivityNames[index].ToLowerInvariant() + ".");
 }
 void DrawActivityInvites(){for(int i=0;i<ActivityNames.Length;i++)if(GUI.Button(new Rect(320+i*160,524,154,30),ActivityNames[i],replySelection==i+11?selected:button))SendActivityInvitation(i);}
 bool TravelToActivity(CompanionBedSleep companion, string destination)
 {
     if (!Player || !Player.isActiveAndEnabled || Player.IsDead || Player.IsSwimming ||
         UsingMountedView || Player.PickupSeat || !companion || companion.VehicleSeated ||
         companion.IsSeparated || HasAnyCall)
     {
         messageStatus = "Get back on foot before accepting the invitation.";
         return false;
     }
     var location = Array.Find(Locations ?? Array.Empty<Location>(),
         loc => loc.Name == destination && loc.Point && loc.Point.gameObject.activeInHierarchy);
     if (!location.Point)
     {
         messageStatus = "This meeting spot is unavailable.";
         return false;
     }
     var controller = Player.GetComponent<CharacterController>();
     if (!controller || !controller.enabled)
     {
         messageStatus = "Travel is unavailable while movement is locked.";
         return false;
     }

     Physics.SyncTransforms();
     var points = new List<Vector3>(2);
     float radius = Mathf.Max(.26f, controller.radius + .06f);
     float height = Mathf.Max(Player.CapsuleHeightStanding, controller.height);
     for (int i = 0; i < 29 && points.Count < 2; i++)
     {
         float distance = i == 0 ? 0f : 1.5f + ((i - 1) / 8) * 1.35f;
         var at = location.Point.position + Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * distance;
         if (!TryMeetingFooting(at, radius, height, companion.transform, out var ground) ||
             points.Exists(point => (point-ground).sqrMagnitude < 1.6f*1.6f)) continue;
         points.Add(ground);
     }
     if (points.Count < 2)
     {
         messageStatus = "I couldn't find a clear place for both of us. Try again when the spot opens up.";
         return false;
     }

     companion.WakeUp();
     var nav = companion.GetComponent<NavMeshAgent>();
     bool wasOn = nav && nav.enabled;
     if (nav) nav.enabled = false;
     controller.enabled = false;
     Player.transform.SetPositionAndRotation(points[0], Quaternion.Euler(0f,location.Point.eulerAngles.y,0f));
     Player.CharacterVelocity = Vector3.zero;
     companion.transform.position = points[1];
     if (wasOn)
     {
         var filter = new NavMeshQueryFilter { agentTypeID = nav.agentTypeID, areaMask = nav.areaMask };
         if (NavMesh.SamplePosition(points[1],out var surface,.55f,filter) &&
             Mathf.Abs(surface.position.y-points[1].y)<.32f &&
             (surface.position-points[0]).sqrMagnitude > 1.3f*1.3f)
         {
             companion.transform.position = surface.position;
             nav.enabled = true;
         }
     }
     controller.enabled = true;
     Physics.SyncTransforms();
     companion.CommandFollow();
     messageStatus = "Arrived at " + destination;
     return true;
 }

 bool TryMeetingFooting(Vector3 at, float radius, float height, Transform companion, out Vector3 ground)
 {
     ground = default;
     const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
     int mask = Physics.DefaultRaycastLayers;
     foreach (var hit in Physics.RaycastAll(at+Vector3.up*1.4f, Vector3.down, 3.1f, mask, ignore))
     {
         if (hit.normal.y < .8f || hit.collider.attachedRigidbody || Mathf.Abs(hit.point.y-at.y) > .65f ||
             hit.collider.GetComponentInParent<Unity.FPS.Game.Actor>() || CommunalPool.SwimmingAt(hit.point)) continue;
         var point = hit.point + Vector3.up * .07f;
         var lower = point + Vector3.up*(radius+.035f);
         var upper = point + Vector3.up*(height-radius);
         bool occupied = false;
         foreach (var obstacle in Physics.OverlapCapsule(lower,upper,radius,mask,ignore))
             if (!obstacle.transform.IsChildOf(Player.transform) && !obstacle.transform.IsChildOf(companion))
             { occupied = true; break; }
         if (occupied) continue;

         // Require a path out at standing height; a clear capsule alone could be in a narrow gap.
         int exits = 0;
         for (int side = 0; side < 4; side++)
         {
             var direction = Quaternion.Euler(0,side*90,0)*Vector3.forward;
             if (!Physics.CapsuleCast(lower, upper, radius*.92f, direction, out _, 1.05f, mask, ignore) &&
                 Physics.Raycast(point+direction*1.05f+Vector3.up*.65f,Vector3.down,out var next,1.2f,mask,ignore) &&
                 next.normal.y > .75f && Mathf.Abs(next.point.y-hit.point.y)<.35f) exits++;
         }
         if (exits < 2) continue;
         ground = point;
         return true;
     }
     return false;
 }
}
}
