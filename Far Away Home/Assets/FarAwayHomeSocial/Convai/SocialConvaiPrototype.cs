using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convai.Runtime;
using Convai.Runtime.Components;
using Convai.Runtime.Core.Async;
using Convai.Shared.Types;
using FarAwayHome.Gameplay.Social;
using UnityEngine;

namespace FarAwayHome.Social.Convai
{
    public sealed class SocialConvaiPrototype : MonoBehaviour
    {
        [Tooltip("Configure a real Elias Ward character ID when Convai is ready. Empty uses the local voiced fallback.")]
        public string EliasCharacterId;
        public string Status {get;private set;}="Offline fallback";
        SocialWorld world;
        SocialResidentActor elias;
        ConvaiCharacter character;
        ConvaiPlayer player;
        float nextContext;
        IEnumerator Start()
        {
            while(!(world=SocialWorld.Instance)||world.Residents.Count<10)yield return null;
            elias=world.Residents.FirstOrDefault(x=>x.ResidentId=="elias");
            var settings=Resources.Load<ConvaiSettings>("ConvaiSettings");
            if(string.IsNullOrWhiteSpace(EliasCharacterId)||!settings||!settings.HasValidAuthConfig||!FindAnyObjectByType<ConvaiManager>())
            {Status="Offline voiced fallback · configure Elias ID, Convai credentials and scene manager to enable live dialogue";yield break;}
            character=elias.gameObject.AddComponent<ConvaiCharacter>();character.Configure(EliasCharacterId,"Elias Ward");
            player=world.Player.GetComponent<ConvaiPlayer>();if(!player)player=world.Player.gameObject.AddComponent<ConvaiPlayer>();
            var audio=elias.gameObject.AddComponent<ConvaiAudioOutput>();audio.Volume=.8f;
            character.OnSpeechStarted+=SpeechStarted;
            character.OnActionsReceived+=Actions;
            world.ConversationRequested+=Conversation;
            character.Actions.RegisterCharacter("Maximus","The player. Any outing needs explicit player confirmation.",world.Player.gameObject);
            Status="Configured · choose a conversation with Elias to connect";
            while(character)
            {
                if(Time.time>=nextContext){nextContext=Time.time+3;character.DynamicContext.SetState("neighborhood",world.Ledger.Context("elias"));}
                yield return null;
            }
        }
        async void Conversation(string who,string actor,string text)
        {
            if(who!="elias"||!character)return;
            try
            {
                if(!character.IsInConversation)await character.StartConversationAsync();
                character.DynamicContext.SetState("profile",world.Ledger.Context("elias"));
                character.DynamicContext.SetState("rules","Never promise a payout or alter relationship scores. Schedule outing is a proposal only; Maximus must confirm it in the game UI. Respect refusals.");
                if(!player.TrySendTextMessage(text,out string reason))Status="Local dialogue available · "+reason;
                else Status="Live Convai conversation";
            }
            catch(System.Exception e){Status="Local dialogue available · connection failed ("+e.GetType().Name+")";}
        }
        void SpeechStarted()
        {
            var output=character.GetComponent<ConvaiAudioOutput>();
            if(output&&elias.Lips)elias.Lips.VoiceSource=output.AudioSource;
        }
        void Actions(IReadOnlyList<ConvaiActionCommand> commands)
        {
            foreach(var command in commands)
            {
                if(command.Name!="Schedule outing")continue;
                if(command.Target!="Maximus"&&command.Target!="player")continue;
                world.ProposeOuting("elias","player","cafe");
            }
        }
        void OnDestroy()
        {
            if(world)world.ConversationRequested-=Conversation;
            if(character){character.OnSpeechStarted-=SpeechStarted;character.OnActionsReceived-=Actions;}
        }
    }
}
