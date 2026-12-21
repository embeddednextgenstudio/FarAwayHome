using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        enum TrailsScreen { Feed, Compose, Album, Keyboard }
        const int TrailRows=5;
        const string TrailCharacters="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,!?'-";
        static readonly string[] TrailPrompts=
        {
            "Took the scenic route today.",
            "There’s always something new to see on Mars.",
            "Glad I got to spend some time with friends today.",
            "Some days the city feels like a different planet."
        };

        TrailsScreen trailsScreen;
        string trailsStatus, trailDraft="", selectedTrailId, attachedTrailPhoto;
        bool typingTrail, trailUppercase;
        int trailFirstRow, trailAction, trailAlbumIndex, trailPrompt, trailKey;
        string[] trailAlbum=Array.Empty<string>();
        GUIStyle trailCopy, trailCaption;
        Texture2D trailPreview;
        string trailPreviewKey;

        TrailPost SelectedTrail()
        {
            var post=trails.posts.Find(entry=>entry.id==selectedTrailId);
            return post??(trails.posts.Count>0 ? trails.posts[0] : null);
        }

        void SelectTrail(int index)
        {
            if(trails.posts.Count==0) return;
            index=Mathf.Clamp(index,0,trails.posts.Count-1);
            selectedTrailId=trails.posts[index].id;
            trailFirstRow=Mathf.Clamp(trailFirstRow,index-TrailRows+1,index);
        }

        void UpdateTrailsInput(Gamepad pad)
        {
            if(pad==null) return;
            if(pad.buttonEast.wasPressedThisFrame)
            {
                ClearTrailFocus();
                if(trailsScreen is TrailsScreen.Album or TrailsScreen.Keyboard) trailsScreen=TrailsScreen.Compose;
                else if(trailsScreen==TrailsScreen.Compose) trailsScreen=TrailsScreen.Feed;
                else SetPage(Page.Phone);
                return;
            }
            int horizontal=(pad.dpad.right.wasPressedThisFrame ? 1 : 0)-(pad.dpad.left.wasPressedThisFrame ? 1 : 0);
            int vertical=(pad.dpad.down.wasPressedThisFrame ? 1 : 0)-(pad.dpad.up.wasPressedThisFrame ? 1 : 0);
            bool accept=pad.buttonSouth.wasPressedThisFrame;
            switch(trailsScreen)
            {
                case TrailsScreen.Feed:
                    if(vertical!=0) SelectTrail(Mathf.Max(0,trails.posts.IndexOf(SelectedTrail()))+vertical);
                    trailAction=(trailAction+horizontal+3)%3;
                    if(pad.buttonNorth.wasPressedThisFrame) OpenTrailComposer();
                    else if(accept && SelectedTrail() is TrailPost post) UseTrailAction(post,trailAction);
                    break;
                case TrailsScreen.Compose:
                    if(pad.buttonNorth.wasPressedThisFrame) trailsScreen=TrailsScreen.Keyboard;
                    else if(pad.buttonWest.wasPressedThisFrame) OpenTrailAlbum();
                    else if(accept) PublishTrail();
                    break;
                case TrailsScreen.Album:
                    if(trailAlbum.Length==0) break;
                    trailAlbumIndex=Mathf.Clamp(trailAlbumIndex+horizontal+vertical*4,0,trailAlbum.Length-1);
                    if(accept) AttachTrailPhoto();
                    break;
                case TrailsScreen.Keyboard:
                    int keys=TrailCharacters.Length+4;
                    trailKey=(trailKey+horizontal+vertical*8+keys)%keys;
                    if(accept) PressTrailKey(trailKey);
                    if(pad.buttonNorth.wasPressedThisFrame) PressTrailKey(TrailCharacters.Length);
                    if(pad.buttonWest.wasPressedThisFrame) PressTrailKey(TrailCharacters.Length+1);
                    break;
            }
        }

        void OpenTrailComposer()
        {
            trailsScreen=TrailsScreen.Compose;
            trailsStatus=null;
        }

        void PublishTrail()
        {
            string message=trailDraft.Trim();
            if(message.Length==0 && string.IsNullOrEmpty(attachedTrailPhoto))
            {
                trailsStatus="Write something or attach a photo.";
                return;
            }
            byte[] picture=null;
            if(!string.IsNullOrEmpty(attachedTrailPhoto))
            {
                var photo=TrailImage(attachedTrailPhoto,true);
                if(!photo)
                {
                    trailsStatus="This photo is unavailable. Choose another or remove it.";
                    return;
                }
                var target=RenderTexture.GetTemporary(TrailsPhotoWidth,TrailsPhotoHeight,0,RenderTextureFormat.ARGB32);
                var previous=RenderTexture.active;
                try
                {
                    Graphics.Blit(photo,target);
                    picture=EncodeTrailPhoto(target);
                }
                finally
                {
                    RenderTexture.active=previous;
                    RenderTexture.ReleaseTemporary(target);
                }
            }
            var post=AddTrail(TrailsPlayer,"Maximus",message,TrailArea(Player.transform.position),picture);
            if(post==null) { trailsStatus="Couldn’t save your post."; return; }
            trailDraft="";
            attachedTrailPhoto=null;
            trailsStatus="Posted to Trails.";
            trailsScreen=TrailsScreen.Feed;
            ClearTrailFocus();
            SelectTrail(0);
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void UseTrailAction(TrailPost post,int action)
        {
            if(action==2)
            {
                if(post.author==TrailsPlayer) { trailsStatus="This is already on your feed."; return; }
                if(trails.posts.Any(entry=>entry.author==TrailsPlayer && entry.original==(string.IsNullOrWhiteSpace(post.original) ? post.id : post.original)))
                { trailsStatus="You’ve already shared this post."; return; }
                if(AddTrail(TrailsPlayer,"Maximus",null,null,shared:post)==null)
                { trailsStatus="Couldn’t share the post."; return; }
                SelectTrail(0);
                trailsStatus="Shared on Trails.";
            }
            else trailsStatus=ReactToTrail(post,TrailsPlayer,action==0 ? 1 : -1) ? null : "Couldn’t save your reaction.";
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void OpenTrailAlbum()
        {
            trailAlbum=Array.Empty<string>();
            trailAlbumIndex=0;
            ClearTrailFocus();
            try
            {
                if(Directory.Exists(PhotoMode.PhotoFolder))
                    trailAlbum=Directory.GetFiles(PhotoMode.PhotoFolder,"Photo-*.png")
                        .OrderByDescending(file=>file,StringComparer.Ordinal).Take(10).ToArray();
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException)
            {
                trailsStatus="The Photo Album could not be opened.";
            }
            trailsScreen=TrailsScreen.Album;
        }

        void AttachTrailPhoto()
        {
            if(trailAlbum.Length==0 || !TrailImage(trailAlbum[trailAlbumIndex],true)) return;
            attachedTrailPhoto=trailAlbum[trailAlbumIndex];
            trailsStatus=null;
            trailsScreen=TrailsScreen.Compose;
        }

        Texture2D TrailImage(string id,bool album=false)
        {
            if(string.IsNullOrEmpty(id) || (!album && !ValidPhotoId(id))) return null;
            if(trailPreviewKey==id) return trailPreview;
            DisposeTrailsImages();
            trailPreviewKey=id;
            try
            {
                string path=album ? id : TrailsPhotoPath(id);
                var file=new FileInfo(path);
                if(!file.Exists || file.Length>(album ? 25000000 : TrailsPhotoLimit)) return null;
                var image=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(image.LoadImage(File.ReadAllBytes(path),true)) trailPreview=image;
                else Destroy(image);
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException) { }
            return trailPreview;
        }

        void DisposeTrailsImages()
        {
            if(trailPreview) Destroy(trailPreview);
            trailPreview=null;
            trailPreviewKey=null;
        }

        void ClearTrailFocus()
        {
            typingTrail=false;
            if(Event.current!=null) GUI.FocusControl(null);
        }

        void DrawTrails()
        {
            trailCopy??=new GUIStyle(body){wordWrap=true,alignment=TextAnchor.UpperLeft,richText=false};
            trailCaption??=new GUIStyle(trailCopy){fontSize=16};
            if(HasAnyCall) GUI.Label(new Rect(418,35,259,31),"Call in Messages  ·  RB",trailCaption);
            switch(trailsScreen)
            {
                case TrailsScreen.Feed: DrawTrailFeed(); break;
                case TrailsScreen.Compose: DrawTrailComposer(); break;
                case TrailsScreen.Album: DrawTrailAlbum(); break;
                case TrailsScreen.Keyboard: DrawTrailKeyboard(); break;
            }
            if(!string.IsNullOrEmpty(trailsStatus)) GUI.Label(new Rect(34,609,928,27),trailsStatus,trailCaption);
        }

        void DrawTrailFeed()
        {
            var post=SelectedTrail();
            if(GUI.Button(new Rect(30,82,335,40),"New post  ·  Y",selected)) { OpenTrailComposer(); return; }
            if(post==null)
            {
                GUI.Label(new Rect(398,94,555,95),"There are no posts yet. Share something from your day.",trailCopy);
                return;
            }
            int maxFirst=Mathf.Max(0,trails.posts.Count-TrailRows);
            var list=new Rect(30,132,337,450);
            if(Event.current.type==EventType.ScrollWheel && list.Contains(Event.current.mousePosition))
            {
                trailFirstRow=Mathf.Clamp(trailFirstRow+(int)Mathf.Sign(Event.current.delta.y),0,maxFirst);
                Event.current.Use();
            }
            trailFirstRow=Mathf.Clamp(trailFirstRow,0,maxFirst);
            for(int row=0;row<TrailRows && trailFirstRow+row<trails.posts.Count;row++)
            {
                int index=trailFirstRow+row;
                var entry=trails.posts[index];
                var rect=new Rect(30,132+row*87,335,79);
                if(GUI.Button(rect,"",entry==post?selected:button)) { SelectTrail(index); post=entry; }
                string summary=string.IsNullOrWhiteSpace(entry.text) ? "Photo" : entry.text.Replace('\n',' ');
                if(summary.Length>63) summary=summary.Substring(0,60)+"…";
                GUI.Label(new Rect(rect.x+13,rect.y+8,305,26),FAHQuality.Display(entry.name)+(string.IsNullOrWhiteSpace(entry.original) ? "" : " shared a post"),trailCaption);
                GUI.Label(new Rect(rect.x+13,rect.y+33,305,43),summary,trailCaption);
            }
            if(GUI.Button(new Rect(30,573,160,31),"Earlier",button)) trailFirstRow=Mathf.Min(maxFirst,trailFirstRow+TrailRows);
            if(GUI.Button(new Rect(205,573,160,31),"Newer",button)) trailFirstRow=Mathf.Max(0,trailFirstRow-TrailRows);
            string name=FAHQuality.Display(post.name);
            if(!string.IsNullOrWhiteSpace(post.original))
            {
                string author=string.IsNullOrWhiteSpace(post.originalName)
                    ? trails.posts.Find(p=>p!=null && p.id==post.original)?.name : post.originalName;
                name+=string.IsNullOrWhiteSpace(author) ? " shared a post" : " shared "+FAHQuality.Display(author)+"’s post";
            }
            GUI.Label(new Rect(396,86,561,34),name,body);
            GUI.Label(new Rect(396,124,561,26),post.place+"  ·  "+TrailDate(post.time),trailCaption);
            GUI.Label(new Rect(396,158,561,121),post.text,trailCopy);
            var picture=TrailImage(post.photo);
            if(picture) GUI.DrawTexture(new Rect(396,283,561,260),picture,ScaleMode.ScaleToFit);
            else if(post.photo!=null) GUI.Label(new Rect(396,283,561,40),"Photo unavailable.",trailCaption);
            int own=post.reactions.Find(reaction=>reaction?.author==TrailsPlayer)?.value??0;
            int likes=post.reactions.Count(reaction=>reaction?.value>0);
            int dislikes=post.reactions.Count(reaction=>reaction?.value<0);
            for(int action=0;action<3;action++)
            {
                string text=action==0 ? (own==1 ? "Liked  " : "Like  ")+likes :
                    action==1 ? (own==-1 ? "Disliked  " : "Dislike  ")+dislikes : "Share";
                if(GUI.Button(new Rect(396+action*189,555,180,36),text,action==trailAction?selected:button))
                    UseTrailAction(post,action);
            }
            if(Gamepad.current!=null) GUI.Label(new Rect(396,590,561,24),"D-pad ↑↓ Posts  ·  ←→ Actions  ·  A Confirm",trailCaption);
        }

        static string TrailDate(long time)
        {
            return time>0 && time<=253402300799L ? DateTimeOffset.FromUnixTimeSeconds(time).ToLocalTime().ToString("MMM d, HH:mm") : "";
        }

        void DrawTrailComposer()
        {
            GUI.Label(new Rect(32,87,923,34),"New post",body);
            GUI.SetNextControlName("Trails text");
            trailDraft=GUI.TextArea(new Rect(32,134,602,195),trailDraft,TrailsTextLimit);
            typingTrail=GUI.GetNameOfFocusedControl()=="Trails text";
            GUI.Label(new Rect(32,335,600,26),trailDraft.Length+" / "+TrailsTextLimit,trailCaption);
            var preview=TrailImage(attachedTrailPhoto,true);
            if(preview) GUI.DrawTexture(new Rect(655,134,308,195),preview,ScaleMode.ScaleToFit);
            if(GUI.Button(new Rect(655,337,308,38),"Attach Photo Album image  ·  X",button)) OpenTrailAlbum();
            if(attachedTrailPhoto!=null && GUI.Button(new Rect(655,382,308,38),"Remove photo",button)) attachedTrailPhoto=null;
            if(GUI.Button(new Rect(32,383,260,38),"Write with controller  ·  Y",button))
            {
                ClearTrailFocus();
                trailsScreen=TrailsScreen.Keyboard;
            }
            if(GUI.Button(new Rect(305,383,200,38),"Use a prompt",button))
                trailDraft=TrailPrompts[trailPrompt++%TrailPrompts.Length];
            if(GUI.Button(new Rect(32,527,204,43),"Publish  ·  A",selected)) PublishTrail();
            if(GUI.Button(new Rect(247,527,184,43),"Back to feed",button)) { trailsScreen=TrailsScreen.Feed; ClearTrailFocus(); }
        }

        void DrawTrailAlbum()
        {
            GUI.Label(new Rect(32,87,930,34),"Photo Album",body);
            if(trailAlbum.Length==0) GUI.Label(new Rect(32,143,514,75),"Take a picture in Photo Mode to add one to your album.",trailCopy);
            for(int i=0;i<trailAlbum.Length;i++)
                if(GUI.Button(new Rect(32+(i%4)*93,143+(i/4)*55,83,45),(i+1).ToString("00"),i==trailAlbumIndex?selected:button))
                    trailAlbumIndex=i;
            if(trailAlbum.Length>0)
            {
                var photo=TrailImage(trailAlbum[trailAlbumIndex],true);
                if(photo) GUI.DrawTexture(new Rect(442,134,522,329),photo,ScaleMode.ScaleToFit);
                if(GUI.Button(new Rect(32,368,215,44),"Attach image  ·  A",selected)) AttachTrailPhoto();
            }
            if(GUI.Button(new Rect(32,475,215,43),"Back to post",button)) trailsScreen=TrailsScreen.Compose;
        }

        void DrawTrailKeyboard()
        {
            GUI.Label(new Rect(32,91,925,94),trailDraft,trailCopy);
            for(int i=0;i<TrailCharacters.Length+4;i++)
            {
                string label=i<TrailCharacters.Length ? (trailUppercase?TrailCharacters[i]:char.ToLowerInvariant(TrailCharacters[i])).ToString() :
                    i==TrailCharacters.Length ? "Space" : i==TrailCharacters.Length+1 ? "Delete" :
                    i==TrailCharacters.Length+2 ? "Shift" : "Done";
                if(GUI.Button(new Rect(32+(i%8)*116,211+(i/8)*52,106,44),label,i==trailKey?selected:button)) PressTrailKey(i);
            }
            GUI.Label(new Rect(32,545,921,38),"D-pad Move  ·  A Enter  ·  X Delete  ·  Y Space  ·  B Done",trailCaption);
        }

        void PressTrailKey(int index)
        {
            int count=TrailCharacters.Length;
            if(index<count && trailDraft.Length<TrailsTextLimit)
                trailDraft+=trailUppercase?TrailCharacters[index]:char.ToLowerInvariant(TrailCharacters[index]);
            else if(index==count && trailDraft.Length<TrailsTextLimit) trailDraft+=" ";
            else if(index==count+1 && trailDraft.Length>0) trailDraft=trailDraft.Substring(0,trailDraft.Length-1);
            else if(index==count+2) trailUppercase=!trailUppercase;
            else if(index==count+3) trailsScreen=TrailsScreen.Compose;
        }
    }
}
