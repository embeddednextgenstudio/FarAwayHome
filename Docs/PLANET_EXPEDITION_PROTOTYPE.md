# Planet expedition prototype

Isolated greybox, not production planets. In Unity open Tools > Far Away Home > Exploration > Create Expedition Test Scene, then Play. Save as a new scene only. Existing scenes are not edited. Requires existing Input System and URP or Standard shader.

Controls: Tab/Escape atlas, WASD movement, mouse look, Shift sprint, Space jump, hold E for two seconds while looking at wildlife within 12m to scan. Discover two species per planet (24 total). Predators pursue nearby players; grazers flee. Death resets landing site and retains discoveries during the session. Atlas travel is immediate, not spaceship flight.

Manual acceptance: compile; open test scene; visit all 12 destinations; scan both species on each; verify flee/pursuit, health loss, rescue, discovery retention, atlas travel and no changes to main scene. Check frame rate and console. No Unity execution performed remotely.

Limitations: primitive geometry, flat bounded maps, simple direct wildlife movement without obstacle navigation, keyboard/mouse only, session-only discovery, no companion, no actual water/lava/flight mechanics. Mars wildlife is fictional. Next: polish one biome with terrain, authored creatures, NavMesh or suitable locomotion, scan rewards and expedition events before integrating with the main campaign.