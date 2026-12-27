using System.Collections;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        Security negotiatingGuard;
        static OrbitalPrisonWalkthrough activeNegotiation;
        internal static bool NegotiationCapturesInput => activeNegotiation && activeNegotiation.isActiveAndEnabled &&
            activeNegotiation.negotiatingGuard != null;

        readonly struct GuardExchange
        {
            public readonly string Objection, Appeal, Counteroffer, Refusal;

            public GuardExchange(string objection, string appeal, string counteroffer, string refusal)
            {
                Objection = objection;
                Appeal = appeal;
                Counteroffer = counteroffer;
                Refusal = refusal;
            }
        }

        GuardExchange? negotiationChoice;
        int negotiationSelection = -1;
        bool negotiationAppealFirst;

        static GuardExchange FirstGuardExchange(PrisonSection section) => section switch
        {
            PrisonSection.Intake => new GuardExchange(
                "The intake manifest calls them saboteurs. I've got a whole station depending on me to take that seriously.",
                "Read the charges. Who did they hurt? They were asking for a free Earth and a chance to build a decent life. That isn't sabotage.",
                "Open the checkpoint for Kai and me. The rest of the manifest can wait.",
                "If you're only here for one person, give me a reason to trust you with all the others."),
            PrisonSection.Detention => new GuardExchange(
                "I hear them calling for help every night. Command says if I open the cells, they'll turn on me.",
                "They're scared and they want out. Open the cells and let me speak to them first. Nobody needs to get hurt, including you.",
                "Keep them locked up until you've made up your mind about each one.",
                "That leaves them in the same cells, with me deciding who deserves to get out. What changes?"),
            PrisonSection.Observation => new GuardExchange(
                "I saw the medical reports. If I leave this post, command can make those records disappear.",
                "Bring the reports. The prisoners deserve treatment, and when they're ready, they can tell us what happened in their own words.",
                "Leave the reports behind. Getting everyone to the ship is the only thing that matters.",
                "Some of them can't even tell us what they were given. I need those records to keep them alive."),
            _ => new GuardExchange(
                "I watched Kai refuse to name the other organizers. Command said that made him dangerous. Why risk my life for him?",
                "He stayed silent to protect people. They wanted a free and prosperous Earth. He never harmed anyone, and isolation won't make that charge true.",
                "Release Kai quietly. Whatever happens to the others is up to command.",
                "Then they'll fill this cell again tomorrow. I need to know why I should stand with you.")
        };

        static readonly GuardExchange GuardAccountability = new(
            "My name is on the duty logs. What happens when the people I locked up see me on your ship?",
            "Give them space and let them decide when to talk. Bring the logs. It's your chance to tell the truth and help the people you held here.",
            "Hand me the logs and I'll promise nobody on Mars will ever see your name.",
            "I want a way out. I don't want another person asking me to hide what happened.");

        static readonly GuardExchange GuardAsylum = new(
            "Suppose I unlock the cells. Where do we sleep when we land? What are you asking me to do after that?",
            "Maxime and I can get you to Mars. We'll make sure you have shelter, food, and medical care. If you're willing, help us free more people.",
            "I'll get you off the station. Work and a place to stay are your problem after we land.",
            "I can't ask people to follow us into the cold. I need to know there's somewhere for us to go.");

        internal int RecruitedGuardMask { get; private set; }
        bool PrisonSecurityStoodDown => RecruitedGuardMask == (1 << ((int)PrisonSection.Isolation + 1)) - 1;

        bool IsPrisonRecruit(Transform actor) =>
            prisonSecurity.Exists(guard => guard.Defected && guard.Body == actor);

        void RegisterGuardNegotiation(Security guard)
        {
            var anchor = PrisonObject("Negotiate with guard", guard.Body, Vector3.up * 1.35f);
            string label = guard.Section switch
            {
                PrisonSection.Intake => "Persuade the intake guard",
                PrisonSection.Isolation => "Persuade the K-07 guard to release Kai",
                _ => "Persuade the " + guard.Section.ToString().ToLowerInvariant() + " guard"
            };
            input.RegisterContextInteraction(guard.Body, anchor, label, 4.5f, 64,
                () => !guard.Destroyed && !guard.Defected && negotiatingGuard == null && !scanning &&
                    !extractionShot && !extractionComplete && Time.time >= guard.NextNegotiation &&
                    !PinprickCompression.IsCompressing(guard.Body.gameObject),
                () => StartCoroutine(NegotiatePrisonRelease(guard)), useOnPress: true);
        }

        bool CanFinishNegotiation(Security guard) =>
            guard.Body && !guard.Destroyed && player && !player.IsDead &&
            (player.transform.position - guard.Body.position).sqrMagnitude <= 36f &&
            !PinprickCompression.IsCompressing(guard.Body.gameObject);

        IEnumerator NegotiatePrisonRelease(Security guard)
        {
            if (negotiatingGuard != null || !CanFinishNegotiation(guard)) yield break;
            negotiatingGuard = guard;
            activeNegotiation = this;
            if (guard.MuzzleFlash) guard.MuzzleFlash.enabled = false;
            if (guard.Tracer) guard.Tracer.enabled = false;
            Vector3 facing = Vector3.ProjectOnPlane(player.transform.position - guard.Body.position, Vector3.up);
            if (facing.sqrMagnitude > .001f) guard.Body.rotation = Quaternion.LookRotation(facing);
            guard.Motion?.Hold();

            try
            {
                DialogueCloseUp.Begin(this, guard.Body);
                string speaker = guard.Section switch
                {
                    PrisonSection.Intake => "Intake guard",
                    PrisonSection.Isolation => "K-07 guard",
                    _ => guard.Section + " guard"
                };
                var rounds = new[] { FirstGuardExchange(guard.Section), GuardAccountability, GuardAsylum };
                for (int i = 0; i < rounds.Length; i++)
                {
                    var exchange = rounds[i];
                    overheadUntil = 0f;
                    negotiationChoice = new GuardExchange(speaker + ": " + exchange.Objection,
                        exchange.Appeal, exchange.Counteroffer, exchange.Refusal);
                    negotiationAppealFirst = ((i + (int)guard.Section) % 2) == 1;
                    negotiationSelection = 0;
                    int response = -1;
                    float remaining = 45f;
                    while (remaining > 0f && CanFinishNegotiation(guard))
                    {
                        yield return null;
                        if (!CanFinishNegotiation(guard)) yield break;
                        if (Time.timeScale <= 0f || !input.CanProcessInput()) continue;
                        remaining -= Time.unscaledDeltaTime;
                        var keys = Keyboard.current;
                        var pad = Gamepad.current;
                        if (keys?.backspaceKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
                            yield break;
                        if (keys?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
                            negotiationSelection = 0;
                        if (keys?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                            negotiationSelection = 1;
                        if (keys?.digit1Key.wasPressedThisFrame == true) response = 0;
                        if (keys?.digit2Key.wasPressedThisFrame == true) response = 1;
                        if (response<0 && (keys?.enterKey.wasPressedThisFrame == true || keys?.numpadEnterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true))
                            response = negotiationSelection;
                        if (response >= 0) break;
                    }

                    negotiationChoice = null;
                    if (response < 0 || !CanFinishNegotiation(guard)) yield break;
                    bool answeredObjection = response == (negotiationAppealFirst ? 0 : 1);
                    string answer = answeredObjection ? exchange.Appeal : exchange.Counteroffer;
                    yield return new WaitForSecondsRealtime(PrisonDialogue("Maximus: " + answer, 5.5f, player.transform));
                    if (!CanFinishNegotiation(guard)) yield break;
                    if (answeredObjection) continue;

                    yield return new WaitForSecondsRealtime(PrisonDialogue(speaker + ": " + exchange.Refusal, 5f, guard.Body));
                    yield break;
                }

                string reply = guard.Section switch
                {
                    PrisonSection.Intake => "I'll open the checkpoint and walk the detainees through. Tell Maxime to make room for me.",
                    PrisonSection.Isolation => "I'll open K-07 and release Kai. When we get to Mars, I'll tell them what happened in this block.",
                    _ => "I'll unlock the cells and help get everyone to the ship. I'll bring the records with me."
                };
                yield return new WaitForSecondsRealtime(PrisonDialogue(speaker + ": " + reply, 5f, guard.Body));
                if (!CanFinishNegotiation(guard)) yield break;

                RecruitPrisonGuard(guard);
                prisonKeys.Add(guard.Section);
                if (guard.Section == PrisonSection.Intake) OpenPrisonGate(intakeGate);
                foreach (var cell in prisonCellGates)
                    if (cell.Value == guard.Section) OpenPrisonGate(cell.Key);
                if (PrisonSecurityStoodDown)
                {
                    alarmUntil = 0f;
                    if (prisonAlarm) prisonAlarm.Stop();
                }
                if (extractionReady)
                {
                    var route = PlanPrisonEvacuation(guard.Body);
                    if (evacuationStarted.Add(guard.Body))
                        StartCoroutine(EvacuatePrisoner(route.Actor, route.Waypoints, 2.25f, .65f));
                }
                else if (guard.Section == PrisonSection.Isolation)
                {
                    OpenPrisonGate(kaiGate);
                    kaiFreed = true;
                    BeginPrisonEvacuation();
                }
            }
            finally
            {
                DialogueCloseUp.End(this);
                if (!guard.Defected) guard.NextNegotiation = Time.time + 8f;
                negotiationChoice = null;
                negotiatingGuard = null;
                if (activeNegotiation == this) activeNegotiation = null;
            }
        }

        void DrawNegotiationChoices()
        {
            if (!negotiationChoice.HasValue || Time.timeScale <= 0f || !input.CanProcessInput()) return;
            var exchange = negotiationChoice.Value;
            var textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 46, 13, 23), wordWrap = true, padding = new RectOffset(10, 10, 4, 4)
            };
            textStyle.normal.textColor = Color.white;
            var heading = new GUIStyle(textStyle) { fontStyle = FontStyle.Bold };
            float width = Mathf.Min(Screen.width * .9f, 910f);
            float innerWidth = width - 24f;
            string first = "1.  " + (negotiationAppealFirst ? exchange.Appeal : exchange.Counteroffer);
            string second = "2.  " + (negotiationAppealFirst ? exchange.Counteroffer : exchange.Appeal);
            float questionHeight = heading.CalcHeight(new GUIContent(exchange.Objection), innerWidth);
            float firstHeight = textStyle.CalcHeight(new GUIContent(first), innerWidth);
            float secondHeight = textStyle.CalcHeight(new GUIContent(second), innerWidth);
            float panelHeight = questionHeight + firstHeight + secondHeight + 64f;
            var panel = new Rect((Screen.width - width) * .5f, Screen.height * .96f - panelHeight, width, panelHeight);
            var previous = GUI.color;
            GUI.color = new Color(.035f, .07f, .1f, .97f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
            float x = panel.x + 12f, y = panel.y + 10f;
            GUI.Label(new Rect(x, y, innerWidth, questionHeight), exchange.Objection, heading);
            y += questionHeight + 7f;
            if (negotiationSelection == 0) textStyle.normal.textColor = Color.cyan;
            GUI.Label(new Rect(x, y, innerWidth, firstHeight), first, textStyle);
            y += firstHeight + 4f;
            textStyle.normal.textColor = negotiationSelection == 1 ? Color.cyan : Color.white;
            GUI.Label(new Rect(x, y, innerWidth, secondHeight), second, textStyle);
            textStyle.normal.textColor = new Color(.73f, .83f, .9f);
            GUI.Label(new Rect(x, y + secondHeight + 5f, innerWidth, 32f),
                input.UsesGamepad ? "D-pad · Select     A · Reply     B · Leave" :
                    "1 / 2 · Reply     Up / Down + Enter · Select and reply     Backspace · Leave", textStyle);
        }

        void RecruitPrisonGuard(Security guard)
        {
            guard.Defected = true;
            RecruitedGuardMask |= 1 << (int)guard.Section;
            if (guard.MuzzleFlash) guard.MuzzleFlash.enabled = false;
            if (guard.Tracer) guard.Tracer.enabled = false;
            if (guard.Body.TryGetComponent<Health>(out var health)) health.Invincible = true;
            if (guard.Body.TryGetComponent<Actor>(out var guardActor) && player.TryGetComponent<Actor>(out var playerActor))
                guardActor.Affiliation = playerActor.Affiliation;
        }

        void RestorePrisonRecruits(int mask)
        {
            foreach (var guard in prisonSecurity)
                if (guard.Kind == SecurityKind.Guard && (mask & (1 << (int)guard.Section)) != 0)
                    RecruitPrisonGuard(guard);
        }
    }
}
