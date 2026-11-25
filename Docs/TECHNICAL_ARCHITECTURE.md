# Far Away Home technical architecture

- `FarAwayHomeCinematicIntro` selects the mode. `FreeRoamSession` owns the main launch handoff, recovery and snapshot persistence.
- `MarsInvasion` owns the opening encounter phases. `HomecomingMission` owns objective state, interaction eligibility and completion. `HomecomingWaypointHUD` displays objectives.
- `MarsUmaStreaming` maintains city resident identities and streams full avatars. `MarsUmaCivilian` owns local movement and conversation. `FAHLivingWorldInteraction` integrates available residents and shops into the shared prompt.
- `CitySecurityPatrol` owns city patrol and street incident timing. `MeridianTrafficCar` retains routing, cabin state, theft and vehicle response.
- Existing PlayerPrefs-backed data requires a migration plan before adding independent slots or file-backed saves. Future systems should extend these owners where responsibilities already match.

`NpcVoice` maps written civilian lines to short mono clips in `Resources/NpcDialogue/City`. Missing clips leave the written interaction usable. The game reads baked audio and has no TTS library or network dependency.
