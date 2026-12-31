using System;
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Unity.FPS.Gameplay
{
    public enum GameplayControlContext
    {
        OnFoot, Combat, GroundVehicle, Hovercraft, Spaceship, Underwater, Social, Family,
        Dialogue, Inventory, RadialMenu, PauseMenu, Cinematic
    }

    public enum UnifiedControl { Interact, Destination, Gadget, Companion, Hub }

    public partial class PlayerInputHandler
    {
        const string OverridesKey="FarAwayHome.Controls.Overrides.v1";
        const string HoldKey="FarAwayHome.Controls.HoldSeconds";
        public float HoldDuration
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(HoldKey,.36f),.18f,.90f);
            set { PlayerPrefs.SetFloat(HoldKey,Mathf.Clamp(value,.18f,.90f)); PlayerPrefs.Save(); }
        }
        public Func<GameplayControlContext?> WorldControlContext { get; set; }
        Component mountedControl;
        internal Component MountedControl => mountedControl;
        GameplayControlContext mountedContext;

        public void SetMountedControl(Component owner,GameplayControlContext context)
        {
            mountedControl=owner;
            mountedContext=context;
        }

        public void ClearMountedControl(Component owner)
        {
            if(mountedControl==owner) mountedControl=null;
        }
        public bool IsRebinding => rebind!=null;
        public GameplayControlContext ControlContext
        {
            get
            {
                if(MarsInvasion.CapturesInput || AnimeStoryPlayback.IsActive || PhotoMode.IsActive ||
                   LakeRaceIntroduction.IsActive) return GameplayControlContext.Cinematic;
                if(DialogueCloseUp.IsActive || OrbitalPrisonWalkthrough.NegotiationCapturesInput) return GameplayControlContext.Dialogue;
                if(FieldTerminal.Instance && FieldTerminal.Instance.ControlContext is GameplayControlContext phone) return phone;
                if(FarAwayHome.Gameplay.Social.SocialWorld.CapturesInput) return GameplayControlContext.Social;
                if(HomeCompanionComputer.CapturesInput || HomeFoodStation.CapturesInput) return GameplayControlContext.Family;
                if(SquadEquipment.CapturesInput) return GameplayControlContext.RadialMenu;
                if(Time.timeScale<=0f) return GameplayControlContext.PauseMenu;
                if(mountedControl) return mountedContext;
                if(WorldControlContext?.Invoke() is GameplayControlContext driver) return driver;
                if(m_PlayerCharacterController && m_PlayerCharacterController.IsSwimming) return GameplayControlContext.Underwater;
                if(m_PlayerCharacterController && m_PlayerCharacterController.PickupSeat) return GameplayControlContext.GroundVehicle;
                if(m_AimAction?.IsPressed()==true || m_FireAction?.IsPressed()==true) return GameplayControlContext.Combat;
                return GameplayControlContext.OnFoot;
            }
        }

        readonly InputAction[] unified=new InputAction[5];
        readonly List<ContextInteraction> interactions=new();
        readonly List<ContextInteraction> choices=new();
        ContextInteraction pressedInteraction;
        float pressedAt;
        bool interactionHolding;
        int focusFrame = -1;
        InputActionRebindingExtensions.RebindingOperation rebind;

        public sealed class ContextInteraction
        {
            internal Component Owner;
            internal Transform Anchor;
            internal Func<bool> Available;
            internal Action Use;
            internal float Range;
            internal int Priority;
            internal bool RequiresFocus;
            internal bool UseOnPress;
            public string Label { get; internal set; }
        }

        void InitializeUnifiedControls()
        {
            var actions=InputSystem.actions;
            if(!actions) return;
            string stored=PlayerPrefs.GetString(OverridesKey);
            if(!string.IsNullOrEmpty(stored))
            {
                try { actions.LoadBindingOverridesFromJson(stored); }
                catch(ArgumentException) { Debug.LogWarning("Stored control overrides could not be loaded."); }
            }
            unified[(int)UnifiedControl.Interact]=actions.FindAction("Player/Interact");
            foreach(UnifiedControl control in new[]{UnifiedControl.Destination,UnifiedControl.Gadget,UnifiedControl.Companion,UnifiedControl.Hub})
                unified[(int)control]=actions.FindAction("Universal/"+control);
            foreach(var action in unified) action?.Enable();
        }

        public bool Pressed(UnifiedControl action) => !IsRebinding &&
            (unified[(int)action]?.WasPressedThisFrame()==true || XboxInteract(action)?.wasPressedThisFrame==true);
        public bool Released(UnifiedControl action) => !IsRebinding &&
            (unified[(int)action]?.WasReleasedThisFrame()==true || XboxInteract(action)?.wasReleasedThisFrame==true);
        public bool Held(UnifiedControl action) => !IsRebinding &&
            (unified[(int)action]?.IsPressed()==true || XboxInteract(action)?.isPressed==true);

        // X always interacts, even if a saved rebind replaced the default gamepad binding,
        // unless the player has given X to one of the other shortcuts.
        ButtonControl XboxInteract(UnifiedControl action)
        {
            if(action!=UnifiedControl.Interact || Gamepad.current==null) return null;
            foreach(var other in unified)
            {
                if(other==null || other==unified[(int)action]) continue;
                foreach(var binding in other.bindings)
                    if(string.Equals(binding.effectivePath,"<Gamepad>/buttonWest",StringComparison.OrdinalIgnoreCase)) return null;
            }
            return Gamepad.current.buttonWest;
        }

        public bool UsesGamepad => Gamepad.current!=null && (Mouse.current==null ||
            Gamepad.current.lastUpdateTime>Math.Max(Keyboard.current?.lastUpdateTime??0,Mouse.current.lastUpdateTime));

        public string BindingName(UnifiedControl control,bool controller)
        {
            var action=unified[(int)control];
            int index=BindingIndex(action,controller);
            return index>=0?action.GetBindingDisplayString(index):"Unbound";
        }

        static int BindingIndex(InputAction action,bool controller)
        {
            if(action==null) return -1;
            string start=controller?"<Gamepad>":"<Keyboard>";
            for(int i=0;i<action.bindings.Count;i++)
                if(action.bindings[i].path.StartsWith(start,StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public bool BeginBindingOverride(UnifiedControl control,bool controller,Action<bool> result)
        {
            if(IsRebinding) return false;
            var action=unified[(int)control];
            int index=BindingIndex(action,controller);
            if(index<0) return false;
            string previous=action.bindings[index].overridePath;
            action.Disable();
            rebind=action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath(controller?"<Gamepad>":"<Keyboard>")
                .WithControlsExcluding("<Gamepad>/buttonEast")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnPotentialMatch(op =>
                {
                    if(op.selectedControl is ButtonControl key && !key.synthetic) op.Complete();
                    else if(op.selectedControl!=null) op.RemoveCandidate(op.selectedControl);
                })
                .OnCancel(op=>Finish(op,false))
                .OnComplete(op=>Finish(op,true));
            rebind.Start();
            return true;

            void Finish(InputActionRebindingExtensions.RebindingOperation op,bool changed)
            {
                if(changed)
                {
                    string path=action.bindings[index].effectivePath;
                    foreach(var other in unified)
                    {
                        if(other==null || other==action) continue;
                        foreach(var binding in other.bindings)
                            if(string.Equals(path,binding.effectivePath,StringComparison.OrdinalIgnoreCase)) changed=false;
                    }
                    if(!changed)
                    {
                        if(previous==null) action.RemoveBindingOverride(index);
                        else action.ApplyBindingOverride(index,previous);
                    }
                    else
                    {
                        PlayerPrefs.SetString(OverridesKey,InputSystem.actions.SaveBindingOverridesAsJson());
                        PlayerPrefs.Save();
                    }
                }
                op.Dispose();
                rebind=null;
                action.Enable();
                result?.Invoke(changed);
            }
        }

        public void CancelBindingOverride() => rebind?.Cancel();

        public void RegisterContextInteraction(Component owner,Transform anchor,string label,float range,int priority,
            Func<bool> available,Action use,bool requiresFocus = true,bool useOnPress = false)
        {
            if(!owner || !anchor || use==null) return;
            focusFrame = -1;
            interactions.RemoveAll(entry=>entry.Owner==owner && entry.Label==label);
            interactions.Add(new ContextInteraction{Owner=owner,Anchor=anchor,Label=label,Range=range,
                Priority=priority,Available=available,Use=use,RequiresFocus=requiresFocus,UseOnPress=useOnPress});
        }

        public bool OwnsContextInteraction(Component owner)
        {
            if(!m_GameFlowManager || !m_PlayerCharacterController || !m_PlayerCharacterController.isActiveAndEnabled ||
                !CanProcessGameplayInput() || Time.timeScale<=0f) return false;
            FindContextInteractions();
            return choices.Count>0 && choices[0].Owner==owner;
        }

        bool Eligible(ContextInteraction target)
        {
            if (InvasionTacticalCamera.IsControlledPartner(target.Owner)) return false;
            if(!target.Owner || !target.Anchor || !target.Owner.gameObject.activeInHierarchy ||
               target.Available?.Invoke()==false || !m_PlayerCharacterController || !m_PlayerCharacterController.PlayerCamera)
                return false;
            if((target.Anchor.position-transform.position).sqrMagnitude>target.Range*target.Range) return false;
            if(!target.RequiresFocus) return true;
            var view=m_PlayerCharacterController.PlayerCamera.transform;
            var delta=target.Anchor.position-view.position;
            if(Vector3.Dot(delta.normalized,view.forward)<.84f) return false;
            if(!Physics.Raycast(view.position,delta.normalized,out var hit,Mathf.Max(0f,delta.magnitude-.28f),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return true;
            return hit.transform.IsChildOf(target.Owner.transform);
        }

        void FindContextInteractions()
        {
            if(focusFrame==Time.frameCount) return;
            focusFrame=Time.frameCount;
            choices.Clear();
            for(int i=interactions.Count-1;i>=0;i--)
            {
                var candidate=interactions[i];
                if(!candidate.Owner){interactions.RemoveAt(i);continue;}
                if(Eligible(candidate)) choices.Add(candidate);
            }
            choices.Sort((left,right)=>
            {
                int priority=right.Priority.CompareTo(left.Priority);
                if(priority!=0) return priority;
                return (left.Anchor.position-transform.position).sqrMagnitude
                    .CompareTo((right.Anchor.position-transform.position).sqrMagnitude);
            });
        }

        internal void SelectContextInteraction(ContextInteraction action)
        {
            if(Eligible(action)) action.Use();
        }

        void Update()
        {
            if(interactions.Count==0 || !m_GameFlowManager || !m_PlayerCharacterController ||
               !m_PlayerCharacterController.isActiveAndEnabled || !CanProcessGameplayInput() ||
               m_PlayerCharacterController.IsDead || Time.timeScale<=0f)
            {
                pressedInteraction=null;
                return;
            }
            // An overridden binding can leave X outside the action map. Accept a tap
            // on an immediate interaction even if the mapped action is already held.
            bool mapped = Pressed(UnifiedControl.Interact);
            bool xboxTap = !IsRebinding && XboxInteract(UnifiedControl.Interact)?.wasPressedThisFrame == true;
            if (mapped || xboxTap)
            {
                focusFrame = -1;
                FindContextInteractions();
                if (choices.Count == 0 || (!mapped && !choices[0].UseOnPress)) return;
                pressedInteraction=choices[0];
                if (pressedInteraction.UseOnPress)
                {
                    var immediate = pressedInteraction;
                    pressedInteraction = null;
                    SelectContextInteraction(immediate);
                    return;
                }
                pressedAt=Time.unscaledTime;
                interactionHolding=false;
            }
            if(pressedInteraction==null) return;
            if(Held(UnifiedControl.Interact) && !interactionHolding && Time.unscaledTime-pressedAt>=HoldDuration)
            {
                FindContextInteractions();
                if(choices.Count>1 && FieldTerminal.Instance)
                {
                    interactionHolding=true;
                    FieldTerminal.Instance.ShowContextChoices(this,choices);
                }
            }
            if(!Released(UnifiedControl.Interact)) return;
            var target=pressedInteraction;
            pressedInteraction=null;
            if(!interactionHolding) SelectContextInteraction(target);
        }
    }
}
