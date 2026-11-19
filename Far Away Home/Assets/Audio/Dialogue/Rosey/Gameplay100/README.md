# Rosey gameplay voice, ally calls, and bot practice

Open `Assets/Main_Scene.unity` and enter Play Mode. Summon dressed Rosey using the normal companion terminal. Both Rosey variants share the same voice profile; the undressed model remains restricted to development mode.

## Gameplay voice

100 additional English recordings made with the previously authorized Rosey HeyGen clone. Total duration: 256.43 seconds (4 minutes 16 seconds).

| Context | Lines |
|---|---:|
| Dancing | 10 |
| Combat | 10 |
| Walking | 10 |
| Running | 10 |
| Swimming | 10 |
| Jet ski cruising | 5 |
| Jet ski racing | 5 |
| Race finish | 5 |
| Casual home chatter | 15 |
| Phone greetings | 4 |
| Phone replies | 16 |

Chatter normally waits 35–65 seconds between lines, avoids immediate repeats, and has a shared speech lock. It pauses during conversations, menus, sleep, and photo mode. Inspector controls on `RoseyGameplayVoice` allow chatter and incoming calls to be disabled. Remote check-in calls begin after several minutes apart and are deferred while swimming, seated in a vehicle, or firing. Race speech uses the commlink so it remains audible from a separate craft.

The existing audio-driven jaw/lip rig is used. These recordings are not phoneme-authored facial animation. Existing dialogue topics and their previous recordings remain intact.

## Phone

- **P** or Xbox **View** opens the phone.
- Click a contact, or use **Up/Down / D-pad**, then **Enter / A**.
- Answer an incoming call with the on-screen button or **Enter / A**; **B** declines.
- Choose responses using **Up/Down / D-pad**, then **Enter / A**; **B** hangs up.
- Calls show a live ally portrait, handset, and an arm pose. Player handset presentation reuses the existing interaction hands where configured.
- All currently spawned allies are listed. Saved-contact invitations remain available through the saved-contacts button.
- Rosey uses the new voiced greetings and replies. Other allies use existing profile audio where supplied, with text responses otherwise. Player responses are text choices; no male voice was synthesized.
- Swimming and jet ski suggestions are conversational plans. They do not teleport characters or automatically launch activities.
- The existing phone is an on-foot interface; vehicle calls are not included in this pass.

## Bot practice

Use **M** and select **Ally Bot Training Range**. The range is on the eastern plateau, at approximately `(1350, -6.15, -240)`, west of the lake-side boundary.

Walk within four metres of the console and press **T / Y** to start or end a 90-second round. Three moving drones respawn during practice. Nearby active allies borrow a blaster if unarmed; borrowed weapons are removed when the round ends. Existing equipped weapons are retained. Drones do not shoot back. Hits and destroyed drones are counted together for the player and allies. Leaving the area ends practice. No story objective, payout, or permanent unlock is involved.

## Maintenance

- Voice profile: `Assets/Audio/Dialogue/Rosey/Rosey Dialogue.asset`.
- Reinstall audio references: **Tools > Far Away Home > Companions > Install Rosey Gameplay 100**.
- Range builder: **Tools > Far Away Home > World > Build Ally Bot Training Range**. It leaves an existing range unchanged.
- `manifest.json` preserves exact scripts, clip URLs, durations, voice identity, settings, and returned word timings. `Scripts.md` is the readable script list.
- `Validation.md` records checks and review limitations.
