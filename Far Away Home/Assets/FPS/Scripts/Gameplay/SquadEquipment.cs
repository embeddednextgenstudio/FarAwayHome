using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class SquadEquipment : MonoBehaviour
    {
        internal static bool CapturesInput { get; private set; }
        enum Action { PulseGrenade, EnergySword, Shield, Cover, Grapple, Jetpack, Carry, Hack }
        enum CompanionOrder { Follow, Protect, Cover, Rest, More }
        static readonly string[] CompanionLabels={"Follow me","Protect me","Take cover","Rest at home","More actions"};
        static readonly string[] Labels = { "Pulse grenade", "Energy sword", "Shield both", "Take cover",
            "Grapple to ledge", "Jetpack", "Grab / release prop", "Hack simulated device" };
        readonly Dictionary<Actor,float> nextGrenade = new();
        readonly Dictionary<Actor,float> nextSword = new();
        PlayerCharacterController player;
        PlayerInputHandler input;
        FreeRoamSession session;
        Rigidbody carried;
        Transform carryParent;
        CompanionBedSleep carrier;
        bool carryGravity, carryKinematic, open, allySelected;
        int selected;
        bool unifiedWheel, companionWheel;
        float gadgetPressed=-1f, companionPressed=-1f, nextWheelStep;
        int equippedGadget=-1, equippedOrder;
        readonly List<int> availableWheel=new();
        float nextDefense, previousHealth;
        CursorLockMode savedLock;
        bool savedCursor;
        Material pulse, blade;
        Coroutine traversal;
        Transform movingAlly;
        NavMeshAgent movingAgent;
        MainHubFemaleSoldierCompanion movingFollower;
        CharacterController movingController;
        LineRenderer tether;
        Vector3 traversalStart;
        bool agentWasEnabled, followerWasEnabled;

        internal static void Install(FreeRoamSession session, PlayerCharacterController player)
        {
            var gear = session.gameObject.AddComponent<SquadEquipment>();
            gear.player = player;
            gear.input = player.GetComponent<PlayerInputHandler>();
            gear.session = session;
        }

        bool EnvironmentAvailable => player && player.isActiveAndEnabled && !player.IsDead && !player.IsSwimming &&
            !player.PickupSeat && input && !input.ActivityCapturesInput && !FieldTerminal.CapturesInput &&
            !HomeCompanionComputer.CapturesInput && !PhotoMode.CapturesInput;

        void Update()
        {
            if (carried && (!player || !carrier || !carrier.isActiveAndEnabled || carrier.IsSeparated || carrier.VehicleSeated ||
                (carrier.transform.position-player.transform.position).sqrMagnitude > 144f)) DropObject();
            if (!EnvironmentAvailable)
            {
                CloseMenu();
                gadgetPressed=companionPressed=-1f;
                return;
            }
            AutomaticDefense();
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if(open && unifiedWheel)
            {
                TickUnifiedWheel(keyboard,pad);
                return;
            }
            bool toggle = keyboard?.f7Key.wasPressedThisFrame == true;
            if (toggle)
            {
                if (open) CloseMenu();
                else if (input.CanProcessInput())
                {
                    savedLock = Cursor.lockState;
                    savedCursor = Cursor.visible;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    open = true;
                    CapturesInput = true;
                }
                return;
            }
            if (!open)
            {
                if(input.CanProcessInput())
                {
                    TickWheelPress(UnifiedControl.Gadget,ref gadgetPressed,false);
                    if(!open) TickWheelPress(UnifiedControl.Companion,ref companionPressed,true);
                }
                return;
            }
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            { CloseMenu(); return; }
            if (pad?.dpad.left.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                allySelected = !allySelected;
            if (pad?.dpad.down.wasPressedThisFrame == true || keyboard?.downArrowKey.wasPressedThisFrame == true)
                selected = (selected+1)%Labels.Length;
            if (pad?.dpad.up.wasPressedThisFrame == true || keyboard?.upArrowKey.wasPressedThisFrame == true)
                selected = (selected+Labels.Length-1)%Labels.Length;
            if (pad?.buttonSouth.wasPressedThisFrame == true || keyboard?.enterKey.wasPressedThisFrame == true)
                Use((Action)selected);
        }

        void TickWheelPress(UnifiedControl key,ref float pressed,bool companion)
        {
            if(input.Pressed(key)) pressed=Time.unscaledTime;
            if(pressed<0f) return;
            if(input.Held(key) && Time.unscaledTime-pressed>=input.HoldDuration)
            {
                pressed=-1f;
                OpenUnifiedWheel(companion);
                return;
            }
            if(!input.Released(key)) return;
            pressed=-1f;
            if(companion) UseCompanion((CompanionOrder)equippedOrder);
            else if(equippedGadget>=0 && GadgetAvailable(equippedGadget))
            {
                allySelected=false;
                Use((Action)equippedGadget);
            }
            else OpenUnifiedWheel(false);
        }

        internal void OpenUnifiedWheel(bool companion)
        {
            if(!EnvironmentAvailable || open) return;
            availableWheel.Clear();
            if(companion)
            {
                var ally=NearbyAlly(8.5f);
                if(!ally){session.Notify("Go near a companion to give a command.");return;}
                availableWheel.Add((int)CompanionOrder.Follow);
                if(ally.GetComponent<MainHubPlayerShield>()) availableWheel.Add((int)CompanionOrder.Protect);
                availableWheel.Add((int)CompanionOrder.Cover);
                if(ally.IsAtHomeForVoice) availableWheel.Add((int)CompanionOrder.Rest);
                availableWheel.Add((int)CompanionOrder.More);
            }
            else for(int i=0;i<Labels.Length;i++)
                if(GadgetAvailable(i)) availableWheel.Add(i);
            if(availableWheel.Count==0) return;
            CursorLockMode previous=Cursor.lockState;
            savedLock=previous;
            savedCursor=Cursor.visible;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            companionWheel=companion;
            unifiedWheel=true;
            CapturesInput=open=true;
            selected=Mathf.Max(0,availableWheel.IndexOf(companion?equippedOrder:equippedGadget));
        }

        bool GadgetAvailable(int action) => (Action)action switch
        {
            Action.Shield => player.GetComponent<MainHubPlayerShield>(),
            Action.Jetpack => player.GetComponent<Jetpack>()?.IsJetpackUnlocked==true,
            Action.Carry => player.GetComponent<TwoHandGrabber>(),
            Action.Cover => false,
            Action.Hack => player.PlayerCamera && Physics.Raycast(player.PlayerCamera.transform.position,
                player.PlayerCamera.transform.forward,out var hit,5f) && hit.collider.GetComponentInParent<WorldHackPanel>(),
            _ => true
        };

        void TickUnifiedWheel(Keyboard key,Gamepad pad)
        {
            if(key?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            { CloseMenu();return; }
            int count=availableWheel.Count;
            int step=(pad?.dpad.right.wasPressedThisFrame==true||key?.rightArrowKey.wasPressedThisFrame==true?1:0)-
                (pad?.dpad.left.wasPressedThisFrame==true||key?.leftArrowKey.wasPressedThisFrame==true?1:0);
            if(step!=0) { selected=(selected+count+step)%count;nextWheelStep=Time.unscaledTime+.28f; }
            var stick=pad?.leftStick.ReadValue()??Vector2.zero;
            if(stick.sqrMagnitude>.44f && Time.unscaledTime>=nextWheelStep)
                selected=WheelSlot(stick,count);
            if(pad?.buttonSouth.wasPressedThisFrame==true || key?.enterKey.wasPressedThisFrame==true)
                ChooseWheel(selected);
        }

        static int WheelSlot(Vector2 direction,int count) =>
            Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(direction.x,direction.y),Mathf.PI*2f)*count/(Mathf.PI*2f))%count;

        void ChooseWheel(int slot)
        {
            int action=availableWheel[slot];
            bool companion=companionWheel;
            CloseMenu();
            if(companion) { equippedOrder=action; UseCompanion((CompanionOrder)action); }
            else
            {
                equippedGadget=action;
                session.Notify("Equipped "+Labels[action]+".");
            }
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void UseCompanion(CompanionOrder order)
        {
            var ally=NearbyAlly(8.5f);
            if(!ally) { session.Notify("Go near a companion to give a command.");return; }
            switch(order)
            {
                case CompanionOrder.Follow: ally.CommandFollow(); break;
                case CompanionOrder.Rest: if(ally.IsAtHomeForVoice) ally.CommandRest(); break;
                case CompanionOrder.Protect: allySelected=true; Use(Action.Shield); break;
                case CompanionOrder.Cover: allySelected=true; Use(Action.Cover); break;
                case CompanionOrder.More: ally.OpenUnifiedCommands(); break;
            }
        }

        CompanionBedSleep NearbyAlly(float range)
        {
            CompanionBedSleep best = null;
            float limit = range*range;
            foreach (var ally in CompanionBedSleep.ActiveResidents)
            {
                if (!ally || !ally.isActiveAndEnabled || ally.IsSeparated || ally.VehicleSeated ||
                    ally.UsesStaticModel || !ally.CanSpeakGameplay || ally.IsInHomeBed) continue;
                if (ally.TryGetComponent<Health>(out var health) && health.CurrentHealth <= 0f) continue;
                float distance = (ally.transform.position-player.transform.position).sqrMagnitude;
                if (distance >= limit) continue;
                best = ally;
                limit = distance;
            }
            return best;
        }

        void AutomaticDefense()
        {
            if (!player.TryGetComponent<Health>(out var health)) return;
            bool justHit = health.CurrentHealth < previousHealth;
            previousHealth = health.CurrentHealth;
            if (!justHit || Time.time < nextDefense) return;
            nextDefense = Time.time + 1f;
            var ally = NearbyAlly(4.3f);
            if (ally && ally.TryGetComponent<MainHubPlayerShield>(out var shield))
                shield.DeployForTeam(player.GetComponent<MainHubPlayerShield>());
        }

        void Use(Action action)
        {
            CloseMenu();
            var ally = NearbyAlly(8.5f);
            if (allySelected && !ally) { session.Notify("A companion needs to be nearby."); return; }
            GameObject acting = allySelected ? ally.gameObject : player.gameObject;
            var view = player.PlayerCamera;
            if (!view || !acting.TryGetComponent<Actor>(out var actor)) return;
            var look = view.transform;
            bool didHit = Physics.Raycast(look.position,look.forward,out var hit,38f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Vector3 target = didHit ? hit.point : look.position + look.forward*15f;
            bool success = action switch
            {
                Action.PulseGrenade => ThrowPulse(actor,target),
                Action.EnergySword => Sword(actor,look.forward),
                Action.Shield => acting.TryGetComponent<MainHubPlayerShield>(out var shield) &&
                    shield.DeployForTeam(allySelected ? player.GetComponent<MainHubPlayerShield>() :
                        ally ? ally.GetComponent<MainHubPlayerShield>() : null),
                Action.Cover => Cover(actor,didHit ? hit.collider.transform : null),
                Action.Grapple => didHit && Traverse(acting,hit.point -
                    Vector3.ProjectOnPlane(hit.normal,Vector3.up)*.65f,true),
                Action.Jetpack => allySelected ? Traverse(acting,target,false) : JetpackReady(),
                Action.Carry => allySelected ? Carry(ally,didHit ? hit.rigidbody : null) : GrabPlayer(),
                Action.Hack => didHit && TryHack(allySelected ? ally : null,hit.collider),
                _ => false
            };
            if (!success) session.Notify(action switch
            {
                Action.Shield => "Shield is recharging.",
                Action.Cover => "Move close to solid cover.",
                Action.Grapple => "Aim at a reachable ledge with a clear landing.",
                Action.Hack => "Aim at an intact, nearby Commlink device.",
                _ => "Action unavailable here."
            });
        }

        bool ThrowPulse(Actor actor,Vector3 target)
        {
            if (nextGrenade.TryGetValue(actor,out float until) && Time.time < until) return false;
            Vector3 start = actor.transform.position+Vector3.up*1.3f+actor.transform.forward*.5f;
            target = start+Vector3.ClampMagnitude(target-start,23f);
            nextGrenade[actor] = Time.time+7f;
            StartCoroutine(PulseFlight(actor,start,target));
            return true;
        }

        IEnumerator PulseFlight(Actor actor,Vector3 start,Vector3 target)
        {
            var orb = Effect("Pulse charge",.22f,new Color(.33f,.84f,1f),ref pulse);
            Vector3 last = start;
            float t = 0f;
            while (t < 1f)
            {
                if (!actor) { Destroy(orb);yield break; }
                t = Mathf.Min(1f,t+Time.deltaTime*1.65f);
                var current = Vector3.Lerp(start,target,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*1.4f;
                if (Physics.Linecast(last,current,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(actor.transform))
                { last = hit.point; break; }
                orb.transform.position = last = current;
                yield return null;
            }
            orb.transform.position=last;
            orb.transform.localScale=Vector3.one*3.4f;
            Destroy(orb,.17f);
            HitEnemies(actor,last,4f,52f,null);
        }

        bool Sword(Actor actor,Vector3 direction)
        {
            if (nextSword.TryGetValue(actor,out float until) && Time.time < until) return false;
            nextSword[actor] = Time.time+.72f;
            var point = actor.transform.position+Vector3.up*1.18f;
            var sword = Effect("Energy blade arc",.2f,new Color(.25f,.95f,.79f),ref blade);
            sword.transform.position = point+direction*.86f;
            sword.transform.rotation = Quaternion.LookRotation(direction)*Quaternion.Euler(0,0,64);
            sword.transform.localScale = new Vector3(.06f,1.2f,.17f);
            Destroy(sword,.16f);
            HitEnemies(actor,point,2.5f,68f,direction);
            return true;
        }

        static void HitEnemies(Actor source,Vector3 point,float radius,float damage,Vector3? direction)
        {
            if (!source) return;
            var hitActors = new HashSet<Actor>();
            foreach (var collider in Physics.OverlapSphere(point,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                var actor = collider.GetComponentInParent<Actor>();
                if (!actor || actor == source || actor.Affiliation == source.Affiliation || hitActors.Contains(actor)) continue;
                Vector3 aim = collider.ClosestPoint(point);
                Vector3 offset = aim-point;
                if (direction.HasValue && offset.sqrMagnitude > .02f && Vector3.Dot(offset.normalized,direction.Value) < .43f) continue;
                if (Physics.Linecast(point,aim,out var obstruction,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    !obstruction.transform.IsChildOf(actor.transform) && !obstruction.transform.IsChildOf(source.transform)) continue;
                var damageable = collider.GetComponentInParent<Damageable>();
                float amount = direction.HasValue ? damage : damage*Mathf.Lerp(1f,.35f,offset.magnitude/radius);
                if (damageable) damageable.InflictDamage(amount,!direction.HasValue,source.gameObject);
                else if (actor.TryGetComponent<Health>(out var health)) health.TakeDamage(amount,source.gameObject);
                hitActors.Add(actor);
            }
        }

        GameObject Effect(string name,float size,Color color,ref Material material)
        {
            material ??= new Material(Shader.Find("Universal Render Pipeline/Unlit")) {color=color};
            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name=name;
            visual.transform.localScale=Vector3.one*size;
            visual.GetComponent<Collider>().enabled=false;
            visual.GetComponent<Renderer>().sharedMaterial=material;
            return visual;
        }

        bool Cover(Actor actor,Transform obstacle)
        {
            if (!obstacle || obstacle.GetComponentInParent<Actor>()) return false;
            if (obstacle.TryGetComponent<Collider>(out var cover) &&
                (cover.ClosestPoint(actor.transform.position)-actor.transform.position).sqrMagnitude > 20.25f) return false;
            if (actor.gameObject == player.gameObject) return player.BeginCoverStance();
            return actor.TryGetComponent<MainHubFemaleSoldierCompanion>(out var companion) &&
                companion.OrderCover(obstacle);
        }

        bool Traverse(GameObject acting,Vector3 target,bool grapple)
        {
            if (traversal != null) return false;
            Vector3 start=acting.transform.position;
            if (grapple && (target.y-start.y < .5f || target.y-start.y > 13f)) return false;
            if ((target-start).sqrMagnitude > 520f) return false;
            Vector3 over = target + Vector3.up*2.5f;
            if (!Physics.Raycast(over,Vector3.down,out var landing,grapple?4.25f:9f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                landing.normal.y < .68f || landing.collider.GetComponentInParent<Actor>()) return false;
            Vector3 end=landing.point+Vector3.up*.12f;
            if (Physics.CheckCapsule(end+Vector3.up*.43f,end+Vector3.up*1.55f,.33f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
            movingAlly=acting.transform;
            traversalStart=start;
            movingController = acting == player.gameObject ? player.GetComponent<CharacterController>() : null;
            movingAgent=acting.GetComponent<NavMeshAgent>();
            movingFollower=acting.GetComponent<MainHubFemaleSoldierCompanion>();
            agentWasEnabled=movingAgent && movingAgent.enabled;
            followerWasEnabled=movingFollower && movingFollower.enabled;
            if (movingAgent) movingAgent.enabled=false;
            if (movingFollower) movingFollower.enabled=false;
            if (movingController) {player.enabled=false;player.CharacterVelocity=Vector3.zero;}
            if (grapple)
            {
                var cable=new GameObject("Squad grappling tether");
                cable.transform.SetParent(transform,false);
                tether=cable.AddComponent<LineRenderer>();
                pulse ??= new Material(Shader.Find("Universal Render Pipeline/Unlit")) {color=new Color(.33f,.84f,1f)};
                tether.sharedMaterial=pulse;
                tether.widthMultiplier=.032f;
                tether.positionCount=2;
                tether.SetPosition(0,start+Vector3.up*1.25f);
                tether.SetPosition(1,end);
            }
            traversal=StartCoroutine(TraverseArc(start,end));
            return true;
        }

        IEnumerator TraverseArc(Vector3 start,Vector3 end)
        {
            Vector3 last=start;
            yield return null;
            float height=Mathf.Clamp((end.y-start.y)*.38f+1.8f,2f,5.5f);
            for(float t=0f;t<1f;t+=Time.deltaTime*1.25f)
            {
                if (!movingAlly || !movingAlly.gameObject.activeInHierarchy)
                { RestoreTraversal();yield break; }
                float horizontal=t*t*(3f-2f*t);
                var point=Vector3.Lerp(start,end,horizontal)+Vector3.up*Mathf.Sin(t*Mathf.PI)*height;
                if (Physics.Linecast(last+Vector3.up*.84f,point+Vector3.up*.84f,out var hit,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(movingAlly))
                { PlaceTraveler(start);RestoreTraversal();yield break; }
                PlaceTraveler(point);
                last=movingAlly.position;
                if (tether) tether.SetPosition(0,last+Vector3.up*1.25f);
                yield return null;
            }
            if (movingAlly) PlaceTraveler(end);
            RestoreTraversal();
        }

        void PlaceTraveler(Vector3 point)
        {
            if (!movingAlly) return;
            if (movingController && movingController.enabled)
                movingController.Move(point-movingAlly.position);
            else movingAlly.position=point;
        }

        void RestoreTraversal()
        {
            if (movingAgent && agentWasEnabled && NavMesh.SamplePosition(movingAgent.transform.position,out _,1f,NavMesh.AllAreas))
                movingAgent.enabled=true;
            if (movingFollower) movingFollower.enabled=followerWasEnabled;
            if (movingController && player && !player.IsDead)
            { player.CharacterVelocity=Vector3.zero;player.enabled=true; }
            movingController=null;
            if (tether) Destroy(tether.gameObject);
            tether=null;
            movingAlly=null;
            traversal=null;
        }

        bool JetpackReady()
        {
            if (!player.TryGetComponent<Jetpack>(out var jetpack)) return false;
            if (!jetpack.IsJetpackUnlocked) jetpack.TryUnlock();
            session.Notify("Jetpack ready. Hold Jump after leaving the ground.");
            return true;
        }

        bool GrabPlayer()
        {
            if (!player.TryGetComponent<TwoHandGrabber>(out var grabber)) return false;
            grabber.Toggle(false);
            return true;
        }

        bool Carry(CompanionBedSleep ally,Rigidbody item)
        {
            if (carried) { DropObject(); return true; }
            if (!item || item.isKinematic || item.GetComponentInParent<Actor>() ||
                item.GetComponentInParent<FAHPhoenixGTController>() || item.GetComponentInParent<FAHHoverbike>() ||
                (item.position-ally.transform.position).sqrMagnitude > 9f) return false;
            var animator=ally.GetComponentInChildren<Animator>();
            var hand=animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (!hand) return false;
            carried=item;
            carrier=ally;
            carryParent=item.transform.parent;
            carryKinematic=item.isKinematic;
            carryGravity=item.useGravity;
            item.linearVelocity=Vector3.zero;
            item.angularVelocity=Vector3.zero;
            item.isKinematic=true;
            item.useGravity=false;
            item.transform.SetParent(hand,true);
            item.transform.localPosition=new Vector3(0,.11f,0);
            return true;
        }

        void DropObject()
        {
            if (!carried) return;
            carried.transform.SetParent(carryParent,true);
            carried.isKinematic=carryKinematic;
            carried.useGravity=carryGravity;
            carried=null;
            carrier=null;
        }

        bool TryHack(CompanionBedSleep ally,Collider target)
        {
            var panel=target.GetComponentInParent<WorldHackPanel>();
            return panel && (ally ? panel.RecoverWithAlly(ally) : panel.TryOpenForPlayer(player));
        }

        void CloseMenu()
        {
            if (!open) return;
            open=false;
            CapturesInput=false;
            unifiedWheel=false;
            Cursor.lockState=savedLock;
            Cursor.visible=savedCursor;
        }

        void OnGUI()
        {
            if (!open) return;
            if(unifiedWheel)
            {
                DrawUnifiedWheel();
                return;
            }
            const float width=368f;
            var area=new Rect((Screen.width-width)*.5f,(Screen.height-378f)*.5f,width,378f);
            GUILayout.BeginArea(area,GUI.skin.box);
            GUILayout.Label("SQUAD EQUIPMENT");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!allySelected,"Maximus",GUI.skin.button)) allySelected=false;
            if (GUILayout.Toggle(allySelected,"Companion",GUI.skin.button)) allySelected=true;
            GUILayout.EndHorizontal();
            for(int i=0;i<Labels.Length;i++)
                if (GUILayout.Button((selected==i ? "›  " : "   ")+Labels[i],GUILayout.Height(34)))
                { Use((Action)i); break; }
            GUILayout.Label("D-pad to select · A to use · B to close");
            GUILayout.EndArea();
        }

        void DrawUnifiedWheel()
        {
            float radius=Mathf.Min(Screen.height*.235f,175f);
            var center=new Vector2(Screen.width*.5f,Screen.height*.5f);
            GUI.Box(new Rect(center.x-108,center.y-34,216,68),companionWheel?"COMPANION COMMANDS":"GADGETS");
            var pointer=Event.current.mousePosition-center;
            if(Event.current.type==EventType.MouseMove && pointer.sqrMagnitude>radius*radius*.28f)
                selected=WheelSlot(new Vector2(pointer.x,-pointer.y),availableWheel.Count);
            for(int i=0;i<availableWheel.Count;i++)
            {
                float angle=i*2f*Mathf.PI/availableWheel.Count;
                var point=center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius;
                var old=GUI.backgroundColor;
                if(i==selected) GUI.backgroundColor=new Color(.25f,.83f,1f);
                int action=availableWheel[i];
                if(GUI.Button(new Rect(point.x-78f,point.y-23f,156f,46f),
                    companionWheel?CompanionLabels[action]:Labels[action])) { ChooseWheel(i);GUI.backgroundColor=old;break; }
                GUI.backgroundColor=old;
            }
            GUI.Label(new Rect(center.x-139,center.y+radius+42,278,40),"Stick / mouse   ·   A / Enter   ·   B / Esc");
        }

        void OnDisable()
        {
            CloseMenu();
            DropObject();
            if (traversal != null) { StopCoroutine(traversal);PlaceTraveler(traversalStart);RestoreTraversal(); }
        }

        void OnDestroy()
        {
            if (pulse) Destroy(pulse);
            if (blade) Destroy(blade);
        }
    }
}
