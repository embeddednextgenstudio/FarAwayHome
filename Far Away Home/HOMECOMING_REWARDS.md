# Homecoming rewards and HUD improvement

- Homecoming objective HUD is now in the **top-right**, away from the existing FPS objective at top-left.
- Finishing the Homecoming **debrief stage** unlocks a Hydroponic Seed Vault and an Earth-return propulsion research blueprint flag. Unlocks are stored using PlayerPrefs for this prototype, **not a production save system or inventory**.
- **Tools > Far Away Home > Missions > Install Hydroponic Grow Station** creates a repeat-safe placeholder grow tray. Place it in a reachable ship room and save the scene.
- After Homecoming is complete, approach the grow station and press **E / Xbox X** to plant. Wait 45 seconds, then interact again to harvest 2 fruit. Fruit stock persists as a simple PlayerPrefs counter. No eating, nutrition, physical fruit assets, crafting or ship upgrades are implemented yet.
- **Important:** The existing FPS objective `ELIMINATE ALL THE ENEMIES` (e.g. 5/12) and the new Homecoming objective are still **separate mission systems**. Defeating 12 generic map enemies does **not** automatically complete Homecoming. Complete its own briefing, deployment, station combat, core retrieval, return and debrief stages to unlock the reward.
- This PR does not add a complete shipbuilding system or an Earth-return ending. The propulsion blueprint is an initial progression flag only.
- Unity compilation/Play Mode not tested remotely.
