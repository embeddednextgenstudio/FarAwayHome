# Far Away Home input system audit

This inventory describes the player action asset and game-owned runtime source at the start of migration. UMA, Convai, and Starter Assets import their own sample controls.

## Conflicts and migration targets

| Area | Existing implementation and conflict | Replacement |
|---|---|---|
| Interact | Player/Interact uses E and Y. Most gameplay scripts independently read E and X. E and Q are two sides of NextWeapon. Multiple prompts and handlers can win on one frame. | E/X routed to one visible, eligible target. Keep weapon cycling on the existing wheel and D-pad. |
| Combat | X is mapped to Attack and Reload. Enter is both a combat action binding and menu confirmation. | Fire on LMB/RT, reload on R/RB, Enter/A for local confirmation. |
| Vesper | A switched destinations at the helm and also jumps aboard. E/X had multiple meanings across consoles and pads. | Focus physical destinations and press A/Enter. E/X boards or uses the aimed console. |
| Companions | F/Y, G, configurable controls and button combinations reach separate command, talk and home menus. | F/Y opens contextual companion commands. Existing systems still own actions and consent. |
| Gadgets | Equipment uses F7 and LB+Y. Traversal and defense have additional inputs. | Q/LB equips and uses current gear. Hold selects from available gear. |
| Vehicles | Cars, bikes and watercraft have independent entry, exit, throttle and seat bindings. | Migrate E/X and vehicle context separately from physics. Preserve seat transitions and accessibility shortcuts. |
| Phone and other menus | P, M, I, F6, Tab and several controller combinations are read directly. | One Tab/View entry point with legacy shortcuts during migration. Exclusive panels own Confirm/Back. |
| Cinematics and activities | Input suppression is spread across gameplay components. | Resolve an effective context around the existing capture predicates. |

## Input System actions

### Player

| Action | Paths |
|---|---|
| Move | `<Gamepad>/leftStick`, `Dpad`, `<Keyboard>/w`, `<Keyboard>/upArrow`, `<Keyboard>/s`, `<Keyboard>/downArrow`, `<Keyboard>/a`, `<Keyboard>/leftArrow`, `<Keyboard>/d`, `<Keyboard>/rightArrow`, `<XRController>/{Primary2DAxis}`, `<Joystick>/stick` |
| Look | `<Gamepad>/rightStick`, `<Pointer>/delta`, `<Joystick>/{Hatswitch}` |
| Attack | `<Gamepad>/buttonWest`, `<Mouse>/leftButton`, `<Touchscreen>/primaryTouch/tap`, `<Joystick>/trigger`, `<XRController>/{PrimaryAction}`, `<Keyboard>/enter` |
| Interact | `<Keyboard>/e`, `<Gamepad>/buttonNorth` |
| Crouch | `<Gamepad>/buttonEast`, `<Keyboard>/c` |
| Jump | `<Keyboard>/space`, `<Gamepad>/buttonSouth`, `<XRController>/secondaryButton` |
| Previous | `<Keyboard>/1`, `<Gamepad>/dpad/left` |
| Next | `<Keyboard>/2`, `<Gamepad>/dpad/right` |
| Sprint | `<Keyboard>/leftShift`, `<Gamepad>/leftStickPress`, `<XRController>/trigger` |
| Fire | `<Mouse>/leftButton`, `<Gamepad>/rightTrigger` |
| Aim | `<Mouse>/rightButton`, `<Gamepad>/leftTrigger` |
| Reload | `<Keyboard>/r`, `<Gamepad>/buttonWest` |
| NextWeapon | `1DAxis`, `<Keyboard>/e`, `<Keyboard>/q`, `1DAxis`, `<Gamepad>/dpad/down`, `<Gamepad>/dpad/up`, `<Mouse>/scroll/y`, `<Gamepad>/buttonNorth` |

### UI

| Action | Paths |
|---|---|
| Navigate | `2DVector`, `<Gamepad>/leftStick/up`, `<Gamepad>/rightStick/up`, `<Gamepad>/leftStick/down`, `<Gamepad>/rightStick/down`, `<Gamepad>/leftStick/left`, `<Gamepad>/rightStick/left`, `<Gamepad>/leftStick/right`, `<Gamepad>/rightStick/right`, `<Gamepad>/dpad`, `2DVector`, `<Joystick>/stick/up`, `<Joystick>/stick/down`, `<Joystick>/stick/left`, `<Joystick>/stick/right`, `2DVector`, `<Keyboard>/w`, `<Keyboard>/upArrow`, `<Keyboard>/s`, `<Keyboard>/downArrow`, `<Keyboard>/a`, `<Keyboard>/leftArrow`, `<Keyboard>/d`, `<Keyboard>/rightArrow` |
| Submit | `*/{Submit}` |
| Cancel | `*/{Cancel}` |
| Point | `<Mouse>/position`, `<Pen>/position`, `<Touchscreen>/touch*/position` |
| Click | `<Mouse>/leftButton`, `<Pen>/tip`, `<Touchscreen>/touch*/press`, `<XRController>/trigger` |
| RightClick | `<Mouse>/rightButton` |
| MiddleClick | `<Mouse>/middleButton` |
| ScrollWheel | `<Mouse>/scroll` |
| TrackedDevicePosition | `<XRController>/devicePosition` |
| TrackedDeviceOrientation | `<XRController>/deviceRotation` |
| Menu | `<Keyboard>/p`, `<Keyboard>/tab`, `<Gamepad>/start`, `<Gamepad>/select` |

## Legacy Input Manager

- `Horizontal` · negativeButton=left, positiveButton=right, altNegativeButton=a, altPositiveButton=d, type=0, axis=0, joyNum=0
- `Vertical` · negativeButton=down, positiveButton=up, altNegativeButton=s, altPositiveButton=w, type=0, axis=0, joyNum=0
- `Fire` · positiveButton=mouse 0, type=0, axis=0, joyNum=0
- `Aim` · altPositiveButton=mouse 1, type=0, axis=0, joyNum=0
- `Sprint` · positiveButton=left shift, type=0, axis=0, joyNum=0
- `Jump` · positiveButton=space, altPositiveButton=joystick button 0, type=0, axis=0, joyNum=0
- `Mouse X` · type=1, axis=0, joyNum=0
- `Mouse Y` · type=1, axis=1, joyNum=0
- `Mouse ScrollWheel` · type=1, axis=2, joyNum=0
- `Horizontal` · type=2, axis=0, joyNum=0
- `Look X` · type=2, axis=3, joyNum=0
- `Vertical` · type=2, axis=1, joyNum=0
- `Look Y` · type=2, axis=4, joyNum=0
- `Gamepad Fire` · type=2, axis=9, joyNum=0
- `Gamepad Aim` · type=2, axis=8, joyNum=0
- `Sprint` · negativeButton=joystick button 8, type=0, axis=0, joyNum=0
- `Pause Menu` · positiveButton=tab, altPositiveButton=joystick button 6, type=0, axis=0, joyNum=0
- `Pause Menu` · positiveButton=p, altPositiveButton=joystick button 7, type=0, axis=0, joyNum=0
- `Submit` · positiveButton=return, altPositiveButton=joystick button 0, type=0, axis=0, joyNum=0
- `Cancel` · positiveButton=escape, altPositiveButton=joystick button 1, type=0, axis=0, joyNum=0
- `Gamepad Switch` · positiveButton=joystick button 3, altPositiveButton=joystick button 2, type=2, axis=6, joyNum=0
- `NextWeapon` · negativeButton=e, positiveButton=q, altNegativeButton=joystick button 4, altPositiveButton=joystick button 3, type=0, axis=0, joyNum=0
- `Crouch` · positiveButton=c, altPositiveButton=joystick button 1, type=0, axis=0, joyNum=0
- `Reload` · positiveButton=r, altPositiveButton=joystick button 2, type=0, axis=0, joyNum=0
- `Enable Debug Button 1` · positiveButton=left ctrl, altPositiveButton=joystick button 8, type=0, axis=0, joyNum=0
- `Enable Debug Button 2` · positiveButton=backspace, altPositiveButton=joystick button 9, type=0, axis=0, joyNum=0
- `Debug Reset` · positiveButton=left alt, altPositiveButton=joystick button 1, type=0, axis=0, joyNum=0
- `Debug Next` · positiveButton=page down, altPositiveButton=joystick button 5, type=0, axis=0, joyNum=0
- `Debug Previous` · positiveButton=page up, altPositiveButton=joystick button 4, type=0, axis=0, joyNum=0
- `Debug Validate` · positiveButton=return, altPositiveButton=joystick button 0, type=0, axis=0, joyNum=0
- `Debug Persistent` · positiveButton=right shift, altPositiveButton=joystick button 2, type=0, axis=0, joyNum=0
- `Debug Multiplier` · positiveButton=left shift, altPositiveButton=joystick button 3, type=0, axis=0, joyNum=0
- `Debug Horizontal` · negativeButton=left, positiveButton=right, type=0, axis=0, joyNum=0
- `Debug Vertical` · negativeButton=down, positiveButton=up, type=0, axis=0, joyNum=0
- `Debug Vertical` · negativeButton=down, positiveButton=up, type=2, axis=6, joyNum=0
- `Debug Horizontal` · negativeButton=left, positiveButton=right, type=2, axis=5, joyNum=0

## Runtime handlers

Detected literal bindings are below. Indirect or configurable rows consume an action from another owner or define a binding in configuration. A/X/Y/B are buttonSouth/buttonWest/buttonNorth/buttonEast.

| Runtime script | Explicit controls / action references |
|---|---|
| `Assets/FPS/Scripts/Gameplay/AnimeStoryPlayback.cs` | `buttonEast`, `escapeKey`, `startButton` |
| `Assets/FPS/Scripts/Gameplay/AtlantisFamilyTower.cs` | `buttonWest`, `eKey`, `leftShoulder` |
| `Assets/FPS/Scripts/Gameplay/AtlantisTowerKart.cs` | `aKey`, `buttonEast`, `buttonWest`, `dKey`, `eKey`, `escapeKey`, `leftShoulder`, `leftTrigger`, `rightTrigger`, `sKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/BeachConcert.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/BotTrainingRange.cs` | `buttonNorth`, `oKey`, `rightShoulder`, `tKey` |
| `Assets/FPS/Scripts/Gameplay/CombatPickupTruck.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/CommunalPool.cs` | `buttonEast`, `buttonWest`, `eKey`, `leftCtrlKey` |
| `Assets/FPS/Scripts/Gameplay/CompanionBedSleep.ConversationFocus.cs` | `dpad.up`, `qKey` |
| `Assets/FPS/Scripts/Gameplay/CompanionBedSleep.cs` | `<Gamepad>/buttonEast`, `<Gamepad>/buttonSouth`, `<Gamepad>/buttonWest`, `<Gamepad>/dpad/down`, `<Gamepad>/dpad/up`, `<Gamepad>/leftStick/y`, `<Keyboard>/downArrow`, `<Keyboard>/e`, `<Keyboard>/enter`, `<Keyboard>/escape`, `<Keyboard>/q`, `downArrowKey`, `dpad.down`, `dpad.up`, `leftStick`, `qKey`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/CompanionDialogue.cs` | `<Gamepad>/buttonEast`, `<Gamepad>/buttonSouth`, `<Gamepad>/dpad/down`, `<Gamepad>/dpad/up`, `<Keyboard>/downArrow`, `<Keyboard>/enter`, `<Keyboard>/escape`, `<Keyboard>/upArrow`, `leftStick` |
| `Assets/FPS/Scripts/Gameplay/CompanionHomeInvitation.cs` | `<Gamepad>/buttonWest`, `<Keyboard>/e` |
| `Assets/FPS/Scripts/Gameplay/EarthReturnArchive.cs` | `<Gamepad>/buttonWest`, `<Keyboard>/e` |
| `Assets/FPS/Scripts/Gameplay/FAHArquivoCompanion.cs` | `KeyCode.G`, `KeyCode.H` |
| `Assets/FPS/Scripts/Gameplay/FAHEnemyCombatReactions.cs` | `KeyCode.JoystickButton8`, `KeyCode.V` |
| `Assets/FPS/Scripts/Gameplay/FAHHoverbike.cs` | `aKey`, `buttonEast`, `buttonSouth`, `dKey`, `downArrowKey`, `eKey`, `leftArrowKey`, `leftShiftKey`, `leftTrigger`, `rightArrowKey`, `rightTrigger`, `sKey`, `spaceKey`, `upArrowKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/FAHLivingWorldInteraction.cs` | `<Gamepad>/buttonWest`, `<Keyboard>/e`, `buttonEast`, `buttonSouth`, `downArrowKey`, `dpad.down`, `dpad.up`, `enterKey`, `escapeKey`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/FAHPhoenixGTController.cs` | `aKey`, `buttonEast`, `buttonSouth`, `dKey`, `downArrowKey`, `eKey`, `Input.GetAxisRaw("Horizontal")`, `Input.GetAxisRaw("Vertical")`, `KeyCode.E`, `KeyCode.LeftShift`, `KeyCode.Space`, `leftArrowKey`, `leftShiftKey`, `leftTrigger`, `rightArrowKey`, `rightTrigger`, `sKey`, `spaceKey`, `upArrowKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/FAHVerticalCityLift.cs` | `eKey`, `KeyCode.E` |
| `Assets/FPS/Scripts/Gameplay/FamilyUnitInterior.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/FarAwayHomeAssaultMech.cs` | `Input.GetAxisRaw("Horizontal")`, `Input.GetAxisRaw("Vertical")`, `KeyCode.E`, `KeyCode.JoystickButton0`, `KeyCode.JoystickButton5` |
| `Assets/FPS/Scripts/Gameplay/FarAwayHomeFirstPersonSuit.cs` | `Input.GetAxisRaw("Horizontal")`, `Input.GetAxisRaw("Vertical")`, `KeyCode.JoystickButton5` |
| `Assets/FPS/Scripts/Gameplay/FarAwayHomeRealHands.cs` | `KeyCode.JoystickButton2`, `KeyCode.Q` |
| `Assets/FPS/Scripts/Gameplay/FarAwayHomeScanner.cs` | `KeyCode.JoystickButton2`, `KeyCode.JoystickButton3`, `KeyCode.Q`, `KeyCode.V` |
| `Assets/FPS/Scripts/Gameplay/FarAwayHomeWeaponVisor.cs` | `KeyCode.JoystickButton2`, `KeyCode.Q` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Calls.cs` | `buttonEast`, `buttonSouth`, `downArrowKey`, `dpad.down`, `dpad.up`, `enterKey`, `leftShoulder`, `rightShoulder`, `selectButton`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.cs` | `buttonEast`, `escapeKey`, `iKey`, `leftShoulder`, `mKey`, `pKey`, `selectButton` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Globe.cs` | `buttonSouth`, `buttonWest`, `downArrowKey`, `dpad.down`, `dpad.up`, `enterKey`, `equalsKey`, `gKey`, `leftShoulder`, `minusKey`, `numpadMinusKey`, `numpadPlusKey`, `rightShoulder`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Map.cs` | `buttonEast`, `buttonSouth`, `dpad.down`, `dpad.up`, `escapeKey`, `mKey`, `selectButton` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Messages.cs` | `buttonEast`, `buttonNorth`, `buttonSouth`, `buttonWest`, `downArrowKey`, `dpad.down`, `dpad.up`, `enterKey`, `KeyCode.Return`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.StarMap.cs` | `aKey`, `buttonEast`, `buttonSouth`, `buttonWest`, `deleteKey`, `dKey`, `downArrowKey`, `dpad.down`, `dpad.left`, `dpad.right`, `dpad.up`, `enterKey`, `equalsKey`, `escapeKey`, `leftArrowKey`, `leftShoulder`, `minusKey`, `nKey`, `rightArrowKey`, `rightShoulder`, `rightStick`, `selectButton`, `sKey`, `upArrowKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Trails.cs` | `buttonEast`, `buttonNorth`, `buttonSouth`, `buttonWest`, `dpad.down`, `dpad.left`, `dpad.right`, `dpad.up` |
| `Assets/FPS/Scripts/Gameplay/FieldTerminal.Voice.cs` | `f8Key`, `leftShoulder`, `rightShoulder` |
| `Assets/FPS/Scripts/Gameplay/FreeRoamBotArena.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/FreeRoamShop.cs` | `buttonNorth`, `buttonWest`, `eKey`, `rKey` |
| `Assets/FPS/Scripts/Gameplay/HelixDolphinStory.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/HomeArcade.cs` | `aKey`, `buttonEast`, `buttonSouth`, `buttonWest`, `dKey`, `eKey`, `enterKey`, `escapeKey`, `rightShoulder`, `rightTrigger`, `spaceKey`, `startButton`, `upArrowKey`, `wKey`, `zKey` |
| `Assets/FPS/Scripts/Gameplay/HomeCinemaSong.cs` | `buttonWest`, `eKey`, `leftBracketKey`, `leftShoulder`, `rightBracketKey`, `rightShoulder` |
| `Assets/FPS/Scripts/Gameplay/HomecomingMission.cs` | `<Gamepad>/buttonWest`, `<Keyboard>/e` |
| `Assets/FPS/Scripts/Gameplay/HomeCompanionComputer.cs` | `<Gamepad>/buttonEast`, `<Gamepad>/buttonWest`, `<Keyboard>/e`, `<Keyboard>/escape` |
| `Assets/FPS/Scripts/Gameplay/HomeCompanionComputer.Development.cs` | `buttonEast`, `buttonNorth`, `buttonSouth`, `buttonWest`, `ctrlKey`, `dpad.down`, `dpad.left`, `dpad.right`, `dpad.up`, `f9Key`, `KeyCode.F9`, `KeyCode.KeypadEnter`, `KeyCode.Return`, `KeyCode.U`, `leftShoulder`, `rightShoulder`, `shiftKey`, `startButton`, `uKey` |
| `Assets/FPS/Scripts/Gameplay/HomeCompanionComputer.Navigation.cs` | `<Gamepad>/buttonSouth`, `<Gamepad>/dpad/down`, `<Gamepad>/dpad/left`, `<Gamepad>/dpad/right`, `<Gamepad>/dpad/up` |
| `Assets/FPS/Scripts/Gameplay/HomeFoodStation.cs` | `buttonEast`, `buttonSouth`, `buttonWest`, `dpad.down`, `dpad.up`, `eKey`, `escapeKey`, `spaceKey` |
| `Assets/FPS/Scripts/Gameplay/HomePoolGame.cs` | `aKey`, `buttonEast`, `buttonNorth`, `buttonSouth`, `buttonWest`, `cKey`, `dKey`, `eKey`, `escapeKey`, `rightShoulder`, `rKey`, `sKey`, `spaceKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/LakeJetSki.cs` | `aKey`, `buttonEast`, `buttonSouth`, `buttonWest`, `dKey`, `downArrowKey`, `eKey`, `leftArrowKey`, `leftShiftKey`, `leftTrigger`, `rightArrowKey`, `rightTrigger`, `rKey`, `sKey`, `spaceKey`, `upArrowKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/LakeRaceIntroduction.cs` | `buttonEast`, `buttonNorth`, `cKey`, `escapeKey` |
| `Assets/FPS/Scripts/Gameplay/LakeResortExercise.cs` | `buttonEast`, `buttonWest`, `eKey`, `escapeKey` |
| `Assets/FPS/Scripts/Gameplay/LakeResortWorld.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/LeisureVenue.cs` | `aKey`, `buttonEast`, `buttonSouth`, `buttonWest`, `dKey`, `eKey`, `escapeKey`, `sKey`, `spaceKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/Managers/PlayerInputHandler.cs` | `Player/Aim`, `Player/Crouch`, `Player/Fire`, `Player/Jump`, `Player/Look`, `Player/Move`, `Player/NextWeapon`, `Player/Reload`, `Player/Sprint`, `digit1Key`, `digit2Key`, `digit3Key`, `digit4Key`, `digit5Key`, `digit6Key`, `digit7Key`, `digit8Key`, `digit9Key` |
| `Assets/FPS/Scripts/Gameplay/MarsInvasion.Brawl.cs` | `aKey`, `buttonNorth`, `buttonSouth`, `buttonWest`, `dKey`, `leftButton`, `leftShiftKey`, `leftStick`, `leftTrigger`, `rightButton`, `rightShiftKey`, `rightShoulder`, `rKey`, `sKey`, `spaceKey`, `startButton`, `wKey`, `xKey` |
| `Assets/FPS/Scripts/Gameplay/MarsInvasion.cs` | `buttonSouth`, `buttonWest`, `eKey`, `enterKey` |
| `Assets/FPS/Scripts/Gameplay/MarsInvasion.Flight.cs` | `aKey`, `buttonNorth`, `buttonSouth`, `buttonWest`, `dKey`, `downArrowKey`, `eKey`, `leftArrowKey`, `leftButton`, `leftCtrlKey`, `leftShiftKey`, `leftShoulder`, `leftTrigger`, `rightArrowKey`, `rightStick`, `rightStickButton`, `rightTrigger`, `rKey`, `sKey`, `spaceKey`, `tabKey`, `upArrowKey`, `vKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/MarsInvasion.Pursuit.cs` | `leftButton`, `rightShoulder`, `rKey` |
| `Assets/FPS/Scripts/Gameplay/MarsRoverColdGasThrusters.cs` | `buttonEast`, `buttonSouth`, `eKey`, `KeyCode.E`, `KeyCode.LeftShift`, `KeyCode.Q`, `KeyCode.Space`, `leftShiftKey`, `leftShoulder`, `qKey`, `spaceKey` |
| `Assets/FPS/Scripts/Gameplay/MarsRoverOrbitCamera.cs` | `Input.GetAxis("Mouse X")`, `Input.GetAxis("Mouse Y")`, `rightButton`, `rightStick` |
| `Assets/FPS/Scripts/Gameplay/MarsTwoSeatRover.cs` | `aKey`, `buttonNorth`, `buttonWest`, `dKey`, `fKey`, `KeyCode.A`, `KeyCode.D`, `KeyCode.F`, `KeyCode.JoystickButton2`, `KeyCode.L`, `KeyCode.S`, `KeyCode.W`, `leftStick`, `leftTrigger`, `lKey`, `rightTrigger`, `sKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/MeridianRecruitable.cs` | `buttonWest`, `eKey` |
| `Assets/FPS/Scripts/Gameplay/MeridianTrafficCar.Cabin.cs` | `aKey`, `buttonEast`, `buttonWest`, `dKey`, `eKey`, `leftTrigger`, `rightTrigger`, `sKey`, `spaceKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/NeonMoonBedroom.cs` | `bKey`, `rightStickButton` |
| `Assets/FPS/Scripts/Gameplay/PenalColonyCampaign.cs` | `buttonWest`, `eKey`, `f6Key` |
| `Assets/FPS/Scripts/Gameplay/PhotoMode.cs` | `aKey`, `bKey`, `buttonEast`, `buttonNorth`, `buttonSouth`, `ctrlKey`, `dKey`, `dpad.down`, `dpad.left`, `dpad.up`, `enterKey`, `escapeKey`, `f10Key`, `gKey`, `hKey`, `leftButton`, `leftStick`, `leftStickButton`, `leftTrigger`, `lKey`, `rightStick`, `rightStickButton`, `rightTrigger`, `selectButton`, `shiftKey`, `sKey`, `spaceKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/PlanetExpeditionPrototype.cs` | `aKey`, `dKey`, `eKey`, `escapeKey`, `leftShiftKey`, `sKey`, `spaceKey`, `tabKey`, `wKey` |
| `Assets/FPS/Scripts/Gameplay/PlayerCompanionActivities.cs` | `buttonEast`, `dpad.down`, `dpad.left`, `dpad.right`, `jKey`, `kKey`, `uKey` |
| `Assets/FPS/Scripts/Gameplay/RoseyKissCutscene.cs` | `buttonEast`, `escapeKey` |
| `Assets/FPS/Scripts/Gameplay/SocialWorld.Interface.cs` | `escapeKey`, `f6Key`, `gKey`, `rightStickButton` |
| `Assets/FPS/Scripts/Gameplay/SquadEquipment.cs` | `buttonEast`, `buttonNorth`, `buttonSouth`, `downArrowKey`, `dpad.down`, `dpad.left`, `dpad.right`, `dpad.up`, `enterKey`, `escapeKey`, `f7Key`, `leftShoulder`, `upArrowKey` |
| `Assets/FPS/Scripts/Gameplay/TeleportPlayer.cs` | `f12Key` |
| `Assets/FPS/Scripts/Gameplay/TunnelRideFilm.cs` | `enterKey`, `startButton` |
| `Assets/FPS/Scripts/Gameplay/TwoHandGrabber.cs` | `dpad.down`, `dpad.left`, `dpad.right`, `dpad.up`, `leftTrigger`, `rightTrigger` |
| `Assets/FPS/Scripts/Gameplay/VehicleTeamTravel.cs` | `buttonNorth`, `leftShiftKey`, `leftShoulder`, `tKey` |
| `Assets/FPS/Scripts/Gameplay/WorldHackPanel.cs` | `buttonEast`, `buttonSouth`, `buttonWest`, `dpad.down`, `dpad.up`, `eKey`, `escapeKey`, `KeyCode.KeypadEnter`, `KeyCode.Return` |
| `Assets/FPS/Scripts/UI/InGameMenuManager.cs` | `UI/Cancel`, `UI/Menu`, `UI/Navigate`, `UI/Submit`, `escapeKey`, `leftButton` |
| `Assets/FPS/Scripts/UI/LoadSceneButton.cs` | `UI/Submit` |
| `Assets/FPS/Scripts/UI/MenuNavigation.cs` | `UI/Navigate`, `UI/Submit` |
| `Assets/FPS/Scripts/UI/ToggleGameObjectButton.cs` | `UI/Cancel` |
| `Assets/scripts/FarAwayHomeCinematicIntro.cs` | `buttonEast`, `buttonSouth`, `dpad.left`, `dpad.right`, `enterKey`, `escapeKey`, `leftArrowKey`, `numpadEnterKey`, `rightArrowKey`, `spaceKey`, `startButton` |
| `Assets/scripts/PlayerAnimation.cs` | `Input.GetAxis("Horizontal")`, `Input.GetAxis("Vertical")` |
| `Assets/scripts/PlayerMovementArcadeMiniGame.cs` | `Input.GetAxis("Horizontal")`, `Input.GetAxis("Vertical")` |
| `Assets/scripts/SceneNavigationMenu.cs` | `KeyCode.Escape`, `KeyCode.F1`, `KeyCode.F2`, `KeyCode.KeypadEnter`, `KeyCode.Return` |
| `Assets/scripts/SpaceShooter/SpaceShooterPlayer.cs` | `aKey`, `digit1Key`, `digit2Key`, `dKey`, `downArrowKey`, `KeyCode.A`, `KeyCode.Alpha1`, `KeyCode.Alpha2`, `KeyCode.D`, `KeyCode.DownArrow`, `KeyCode.Keypad1`, `KeyCode.Keypad2`, `KeyCode.LeftArrow`, `KeyCode.RightArrow`, `KeyCode.S`, `KeyCode.Space`, `KeyCode.UpArrow`, `KeyCode.W`, `KeyCode.X`, `leftArrowKey`, `leftButton`, `numpad1Key`, `numpad2Key`, `rightArrowKey`, `sKey`, `spaceKey`, `upArrowKey`, `wKey`, `xKey` |
| `Assets/scripts/SpaceTravel/FAHNavigationHolograms.cs` | `buttonSouth`, `enterKey`, `numpadEnterKey` |
| `Assets/scripts/SpaceTravel/FAHSpaceTravelManager.Flight.cs` | `buttonNorth`, `buttonWest`, `dpad.up`, `eKey`, `fKey`, `Input.GetAxis("Horizontal")`, `Input.GetAxis("Look X")`, `Input.GetAxis("Look Y")`, `Input.GetAxis("Mouse X")`, `Input.GetAxis("Mouse Y")`, `Input.GetAxis("Vertical")`, `Input.GetButton("Sprint")`, `KeyCode.C`, `KeyCode.JoystickButton4`, `KeyCode.JoystickButton5`, `KeyCode.JoystickButton9`, `KeyCode.Q`, `KeyCode.R`, `nKey` |
| `Assets/scripts/SpaceTravel/FAHSpaceTravelManager.Orbit.cs` | `leftButton`, `rightTrigger`, `spaceKey` |
