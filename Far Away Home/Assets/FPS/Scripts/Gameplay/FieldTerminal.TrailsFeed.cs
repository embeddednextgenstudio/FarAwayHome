using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarAwayHome.Gameplay.Social;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const int TrailsPostLimit=100, TrailsTextLimit=240, TrailsPhotoLimit=350000;
        const int TrailsPhotoWidth=512, TrailsPhotoHeight=288;
        const string TrailsPlayer="player";
        static string TrailsFolder => Path.Combine(Application.persistentDataPath,"Trails");
        static string TrailsSave => Path.Combine(TrailsFolder,"feed.json");

        [Serializable] sealed class TrailArchive
        {
            public int version=1;
            public List<TrailPost> posts=new();
        }

        [Serializable] sealed class TrailPost
        {
            public string id, author, name, text, place, photo, original, originalName;
            public long time;
            public List<TrailReaction> reactions=new();
        }

        [Serializable] sealed class TrailReaction
        {
            public string author;
            public int value;
        }

        TrailArchive trails;
        bool trailsReadOnly;
        float nextTrailPost, nextTrailPhoto;
        int trailSequence;
        readonly List<SocialIdentity> trailCandidates=new();
        readonly Dictionary<string,float> trailAuthorCooldown=new();

        void LoadTrails()
        {
            if(trails!=null) return;
            try
            {
                trails=File.Exists(TrailsSave) ? JsonUtility.FromJson<TrailArchive>(File.ReadAllText(TrailsSave)) : new TrailArchive();
                if(trails==null || trails.version!=1 || trails.posts==null) throw new IOException();
                foreach(var post in trails.posts)
                    if(post!=null) post.reactions??=new List<TrailReaction>();
                trails.posts.RemoveAll(post=>post==null || string.IsNullOrWhiteSpace(post.id));
            }
            catch(Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                trails=new TrailArchive();
                trailsReadOnly=true;
                trailsStatus="The existing Trails feed could not be read.";
            }
        }

        bool SaveTrails()
        {
            if(trailsReadOnly) return false;
            string temporary=TrailsSave+".tmp";
            try
            {
                Directory.CreateDirectory(TrailsFolder);
                File.WriteAllText(temporary,JsonUtility.ToJson(trails));
                if(File.Exists(TrailsSave)) File.Replace(temporary,TrailsSave,null);
                else File.Move(temporary,TrailsSave);
                return true;
            }
            catch(Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        string TrailsPhotoPath(string photoId) => Path.Combine(TrailsFolder,photoId+".jpg");

        void DeleteUnusedTrailsPhoto(string photoId)
        {
            if(!ValidPhotoId(photoId) || trails.posts.Any(post=>post.photo==photoId)) return;
            try { File.Delete(TrailsPhotoPath(photoId)); }
            catch(Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }

        TrailPost AddTrail(string author,string name,string message,string place,byte[] photo=null,TrailPost shared=null)
        {
            LoadTrails();
            if(trailsReadOnly) return null;
            var post=new TrailPost
            {
                id=Guid.NewGuid().ToString("N"), author=author, name=name, text=message, place=place,
                time=DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            if(shared!=null)
            {
                post.original=string.IsNullOrWhiteSpace(shared.original) ? shared.id : shared.original;
                post.originalName=string.IsNullOrWhiteSpace(shared.originalName) ? shared.name : shared.originalName;
                post.text=shared.text;
                post.place=shared.place;
                post.photo=shared.photo;
                if(trails.posts.Any(entry=>entry.author==author && entry.original==post.original)) return null;
            }
            else if(photo!=null && photo.Length<=TrailsPhotoLimit)
            {
                try
                {
                    Directory.CreateDirectory(TrailsFolder);
                    File.WriteAllBytes(TrailsPhotoPath(post.id),photo);
                    post.photo=post.id;
                }
                catch(Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    DeleteUnusedTrailsPhoto(post.id);
                    return null;
                }
            }
            trails.posts.Insert(0,post);
            TrailPost removed=null;
            if(trails.posts.Count>TrailsPostLimit)
            {
                removed=trails.posts[trails.posts.Count-1];
                trails.posts.RemoveAt(trails.posts.Count-1);
            }
            if(!SaveTrails())
            {
                trails.posts.RemoveAt(0);
                if(removed!=null) trails.posts.Add(removed);
                if(photo!=null) DeleteUnusedTrailsPhoto(post.photo);
                return null;
            }
            if(removed!=null) DeleteUnusedTrailsPhoto(removed.photo);
            return post;
        }

        bool ReactToTrail(TrailPost post,string author,int value)
        {
            int index=post.reactions.FindIndex(reaction=>reaction!=null && reaction.author==author);
            var old=index<0 ? null : post.reactions[index];
            if(old!=null) post.reactions.RemoveAt(index);
            if(old?.value!=value) post.reactions.Add(new TrailReaction { author=author, value=value });
            if(SaveTrails()) return true;
            post.reactions.RemoveAll(reaction=>reaction?.author==author);
            if(old!=null) post.reactions.Add(old);
            return false;
        }

        static string TrailArea(Vector3 position)
        {
            if(SidonSurface.Contains(position)) return "Earth";
            if(AtlantisCityRuntime.IsInSector(position)) return "Atlantis City";
            return position.x>500f ? "Glass Meridian" : "Helix City";
        }

        void TickTrailsFeed()
        {
            float now=Time.unscaledTime;
            if(now<nextTrailPost || !Player || Player.IsDead || Time.timeScale<=0f || HasAnyCall || UsingMountedView ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Main_Scene") return;
            nextTrailPost=now+9f;
            var world=SocialWorld.Instance;
            if(!world) return;
            LoadTrails();
            if(trailsReadOnly) return;
            trailCandidates.Clear();
            foreach(var person in world.People.Values)
            {
                if(!person || !person.Available || string.IsNullOrWhiteSpace(person.DisplayName) ||
                    string.IsNullOrWhiteSpace(person.Id) ||
                    (trailAuthorCooldown.TryGetValue(person.Id,out float after) && now<after) ||
                    person.Id.StartsWith("family:",StringComparison.Ordinal)) continue;
                if(person.Resident || person.GetComponent<CompanionBedSleep>()) trailCandidates.Add(person);
            }
            if(trailCandidates.Count==0) return;
            bool chooseAlly=trailSequence%3==1;
            int index=UnityEngine.Random.Range(0,trailCandidates.Count);
            var author=trailCandidates[index];
            for(int i=0;i<trailCandidates.Count;i++)
            {
                var candidate=trailCandidates[(index+i)%trailCandidates.Count];
                if(chooseAlly ? candidate.GetComponent<CompanionBedSleep>()!=null : candidate.Resident!=null)
                {
                    author=candidate;
                    break;
                }
            }

            trailSequence++;
            string area=TrailArea(author.transform.position);
            byte[] photo=null;
            if(now>=nextTrailPhoto && (page is Page.Closed or Page.Trails) && !HomeCompanionComputer.DevelopmentUnlocked)
            {
                int tried=0;
                for(int offset=0;offset<trailCandidates.Count && tried<4;offset++)
                {
                    var photographer=trailCandidates[(index+offset)%trailCandidates.Count];
                    if((photographer.transform.position-Player.transform.position).sqrMagnitude>=95f*95f) continue;
                    tried++;
                    photo=TakeTrailPhoto(photographer);
                    if(photo==null) continue;
                    author=photographer;
                    area=TrailArea(author.transform.position);
                    break;
                }
                nextTrailPhoto=now+(photo!=null ? 32f : 12f);
            }
            string caption=TrailCaption(author,photo!=null);
            string name=author.name==MaximeActorName ? "Maxime" : author.DisplayName;
            var existing=trails.posts.Take(12).FirstOrDefault(post=>post.author!=author.Id && string.IsNullOrWhiteSpace(post.original));
            TrailPost posted=null;
            if(photo==null && existing!=null && trailSequence%7==0)
                posted=AddTrail(author.Id,name,null,null,shared:existing);
            posted??=AddTrail(author.Id,name,caption,area,photo);
            if(posted==null) return;
            trailAuthorCooldown[author.Id]=now+120f;
            nextTrailPost=now+UnityEngine.Random.Range(27f,48f);
            if(photo!=null && author.Resident) author.Resident.SetPhotographing();
            if(existing!=null && !existing.reactions.Any(r=>r?.author==author.Id))
                ReactToTrail(existing,author.Id,UnityEngine.Random.value<.12f ? -1 : 1);
        }

        string TrailCaption(SocialIdentity author,bool photographed)
        {
            if(photographed)
                return trailSequence%2==0 ? "A little of Mars from where I’m standing." : "Pulled out my phone before the light changed.";
            string activity=author.Resident ? author.Resident.CurrentActivity : "";
            if(activity.StartsWith("Working",StringComparison.Ordinal))
                return trailSequence%2==0 ? "Taking my break outside today." : "Halfway through my shift and already thinking about dinner.";
            if(activity.StartsWith("Shopping",StringComparison.Ordinal)) return "Went out for one thing. Came back with a whole bag.";
            if(activity.StartsWith("Meeting",StringComparison.Ordinal)) return "Ran into someone I hadn’t seen in a while. We talked until the street lights came on.";
            if(activity.StartsWith("Free time",StringComparison.Ordinal))
                return trailSequence%2==0 ? "Clocked out and went straight across town. Glad I made the trip." :
                    "I’m trying to make more time for the things I moved here to do.";
            if(activity=="At home" && trailSequence%2==0) return "A quiet evening in. I needed one of those.";
            return (trailSequence%5) switch
            {
                0 => "Took the long way today. The city feels different on foot.",
                1 => "I wonder what the first people here thought when they saw this sky.",
                2 => "I still find a place I’ve never been every time I miss my usual turn.",
                3 => "The dust gets everywhere, but I wouldn’t trade these sunsets.",
                _ => "Stopped for something warm on the way back. The small things matter."
            };
        }

        byte[] TakeTrailPhoto(SocialIdentity author)
        {
            var actor=author.transform;
            var origin=actor.position+Vector3.up*1.62f;
            if(PrivateResidence.Contains(origin) || actor.GetComponent<PoolActorSwimmer>() ||
               Physics.Raycast(origin,Vector3.up,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return null;
            Vector3 direction=Vector3.ProjectOnPlane(actor.forward,Vector3.up).normalized;
            if(direction.sqrMagnitude<.1f) return null;
            origin+=direction*.28f;
            if(Physics.Raycast(origin,direction,1.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return null;

            var camera=new GameObject("Trails phone camera").AddComponent<Camera>();
            camera.enabled=false;
            camera.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(direction+Vector3.up*.10f));
            camera.cullingMask=Player.PlayerCamera ? Player.PlayerCamera.cullingMask : Physics.DefaultRaycastLayers;
            camera.clearFlags=CameraClearFlags.Skybox;
            camera.fieldOfView=62f;
            camera.nearClipPlane=.18f;
            camera.farClipPlane=170f;
            camera.allowHDR=false;
            camera.allowMSAA=false;
            var data=camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=false;
            data.renderShadows=false;
            data.requiresColorTexture=false;
            data.requiresDepthTexture=false;
            var target=RenderTexture.GetTemporary(TrailsPhotoWidth,TrailsPhotoHeight,16,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            try
            {
                var request=new UniversalRenderPipeline.SingleCameraRequest { destination=target };
                if(!RenderPipeline.SupportsRenderRequest(camera,request)) return null;
                RenderPipeline.SubmitRenderRequest(camera,request);
                return EncodeTrailPhoto(target);
            }
            catch(InvalidOperationException) { return null; }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(camera.gameObject);
            }
        }

        byte[] EncodeTrailPhoto(RenderTexture source)
        {
            var previous=RenderTexture.active;
            var image=new Texture2D(TrailsPhotoWidth,TrailsPhotoHeight,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=source;
                image.ReadPixels(new Rect(0,0,TrailsPhotoWidth,TrailsPhotoHeight),0,0);
                image.Apply(false);
                return image.EncodeToJPG(78);
            }
            finally
            {
                RenderTexture.active=previous;
                Destroy(image);
            }
        }
    }
}
