using System.Collections.Generic;
using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class LongwaveResidents : MonoBehaviour
    {
        [SerializeField] GameObject[] marketCast;
        readonly List<Avatar> rigs = new();
        readonly List<Transform> actors = new();
        readonly string[][] conversations =
        {
            new[] { "Did you get the broth with the red peppers?", "I did. They should put a warning on the bowl.", "Is that why you ordered two juices?" },
            new[] { "I can see the lake from my new place.", "You said that about the last one.", "This time I can see it without standing on a chair." },
            new[] { "The last shuttle leaves in ten minutes.", "Then we're walking.", "Hang on. Let me get these wrapped up." },
            new[] { "My sister wants one of those racing prints.", "The blue one?", "The one with the ship she thinks she can afford." }
        };
        float nextLine;
        int conversation, turn;
        string subtitle;
        Transform speaker;
        PlayerCharacterController player;

        void Start()
        {
            var food = transform.Find("Food court");
            if (!food) return;
            Spawn(food, "Mira", "Ch02", new Vector3(-5.65f,0,7.15f),180);
            Spawn(food, "Tomas", "Gio", new Vector3(5.4f,0,7.15f),180);
            Spawn(food, "Nia", "Valentine", new Vector3(-6.4f,.58f,-4.34f),0,true);
            Spawn(food, "Sol", "Gio", new Vector3(-6.4f,.58f,-2.06f),180,true);
            Spawn(food, "Kira", "Ch47", new Vector3(3.4f,0,3.8f),28);
            var fashion = transform.Find("Fashion");
            Spawn(fashion, "Ravi", "Ch31", new Vector3(-4.6f,0,8.2f),-30);
            Spawn(fashion, "Inez", "Ch02", new Vector3(5.9f,0,8.5f),0);
            Spawn(fashion, "Tali", "Ch47", new Vector3(-9.8f,0,-1.3f),-70);
            Spawn(fashion, "Ash", "Gio", new Vector3(9.7f,0,1.8f),110);
            var gallery = transform.Find("Print gallery");
            Spawn(gallery, "Lena", "Ch47", new Vector3(0,0,12.15f),180);
            Spawn(gallery, "Oren", "Ch31", new Vector3(-5.5f,0,11.15f),-70);
            Spawn(gallery, "Kei", "Ch02", new Vector3(8.6f,0,-6.8f),135);
            Spawn(gallery, "Viz", "Valentine", new Vector3(-9.5f,0,-6.4f),-125);
            Spawn(food, "Devi", "Valentine", new Vector3(6.4f,.58f,-4.34f),0,true);
            Spawn(food, "Seth", "Gio", new Vector3(6.4f,.58f,-2.06f),180,true);
            Spawn(food, "Jun", "Gio", new Vector3(-3.3f,.88f,4.76f),12,true);
            nextLine = Time.time + 4f;
        }

        void Spawn(Transform level, string label, string model, Vector3 position, float facing, bool seated=false)
        {
            var prefab = model.StartsWith("Ch")
                ? System.Array.Find(marketCast ?? System.Array.Empty<GameObject>(), item => item && item.name.StartsWith(model))
                : Resources.Load<GameObject>("HelixResidents/" + model);
            if (!prefab || !level) return;
            var actor = new GameObject(label);
            actor.transform.SetParent(level,false);
            actor.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,facing,0));
            var visual = Instantiate(prefab,actor.transform,false);
            ResortHumanMotion.PrepareVisual(visual);
            var palette = new[] { new Color(.62f,.81f,.82f), new Color(.86f,.55f,.34f),
                new Color(.61f,.69f,.46f), new Color(.76f,.64f,.89f), Color.white };
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.name.Contains("suit") || !renderer.sharedMaterial.HasProperty("baseColorFactor")) continue;
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("baseColorFactor", palette[actors.Count % palette.Length]);
                renderer.SetPropertyBlock(properties);
            }
            if (!visual.TryGetComponent<Animator>(out var animator)) animator=visual.AddComponent<Animator>();
            if (!animator.isHuman)
            {
                var avatar = HelixResidentDialogue.BuildMakeHumanAvatar(visual,visual.GetComponentsInChildren<Transform>(true));
                if (avatar) rigs.Add(avatar);
                if (avatar && avatar.isValid) animator.avatar=avatar;
            }
            animator.runtimeAnimatorController = null;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion=false;
            animator.fireEvents=false;
            var motion=actor.AddComponent<ResortHumanMotion>();
            motion.Exercise=false;
            motion.Seated=seated;
            motion.NormalizeHeight=true;
            motion.Spectating=true;
            motion.MarketGesture=true;
            motion.Phase=actors.Count*2.7f;
            actors.Add(actor.transform);
        }

        void Update()
        {
            if (!player) player=FindAnyObjectByType<PlayerCharacterController>();
            if (!player || actors.Count<4 || player.IsDead || PhotoMode.IsActive || FieldTerminal.CapturesInput ||
                Vector3.Distance(player.transform.position,actors[2].position)>9)
            {
                subtitle=null;
                turn=0;
                nextLine=Time.time+3;
                return;
            }
            if (Time.time<nextLine) return;
            if (turn==conversations[conversation].Length)
            {
                subtitle=null;
                turn=0;
                conversation=(conversation+1)%conversations.Length;
                nextLine=Time.time+Random.Range(28f,48f);
                return;
            }
            speaker=actors[2+turn%2];
            string text=conversations[conversation][turn++];
            subtitle=speaker.name+"  ·  "+text;
            nextLine=Time.time+Mathf.Clamp(text.Length*.057f+1.25f,2.5f,5.5f);
        }

        void OnGUI()
        {
            if (subtitle!=null && speaker && !DialogueCloseUp.IsActive)
                ReadableGameText.DrawNotice(subtitle,.72f);
        }

        void OnDestroy()
        {
            foreach(var avatar in rigs) if(avatar) Destroy(avatar);
        }
    }
}
