# Complete audio overhaul

Fresh dialogue production and consolidated sound effects integration. Preserve existing assets and GUIDs until replacements are tested.

| Category | Target | Status |
|---|---|---|
| Maximus | Kokoro am_adam, speed 0.90 | Source routing merged; new recordings pending |
| Maxime | Kokoro af_heart, speed 0.94 | Preserve existing 17 remote WAVs; expand coverage |
| Dialogue | Separate speakers, exact text, sequential playback | Audit and replace mixed clips |
| Phone and messenger | Consistent character voices | Validate |
| Weapons | Fire, reload, impact, handling | Inventory and integrate |
| Vehicles | Engines, acceleration, braking, watercraft | Inventory and integrate |
| Footsteps | Surface-specific walking and running | Inventory and integrate |
| Environment | Wind, water, weather, indoor/outdoor ambience | Inventory and integrate |
| UI | Phone, notifications, menu feedback | Inventory and integrate |

## Implementation order
1. Inventory audio assets and references; distinguish dialogue from sound effects. Keep originals.
2. Export exact dialogue manifests and identify missing or mixed-speaker recordings.
3. Produce new dialogue in separate resource paths; verify speaker, text and loudness. No generation performed in this setup commit.
4. Audit sound effect routing, mixer levels, spatialization, loops and duplicate playback; integrate existing effects before replacing any.
5. Compile and test in Unity; verify lip sync only follows the companion voice, and check phone, missions, weapons, vehicles, footsteps and ambience.
6. Review actual asset and code changes before merging this overhaul.
