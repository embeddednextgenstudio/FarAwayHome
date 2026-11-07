# Main Hub FPS enemy variety and new weapons

This feature is scoped to `Assets/Main_Scene.unity` and the FPS framework. It does not modify the FPS sample scene or either arcade shooter.

## Setup

1. Open `Far Away Home/Assets/Main_Scene.unity` in Unity.
2. Use **Tools → Far Away Home → Set Up Main Hub FPS Variety + New Weapons**.
3. Review the generated prefabs under `Assets/FPS/Prefabs`, the two placed pickups, the central cyan arena ring, and the player shield HUD, and the female soldier squad companion in the scene.
4. Enter Play Mode and verify enemy behavior, weapon pickup, firing, projectile collision, bot defeat, fireworks particles, horde wave progression, and shield protection/recharge.
5. Walk into the central arena ring to start the optional horde mode. Defeat each wave to begin the next one.

The editor command creates weapon and pickup prefabs from the existing FPS launcher and blaster assets. It places the new pickups beside the existing launcher and shotgun pickups. It also assigns Scout, Heavy, and Veteran stat profiles to alternating HoverBots. The untouched HoverBots and existing Turrets remain as baseline enemy types. Finally, it creates an optional arena trigger at the central hub origin, with eight NavMesh-based spawn locations and a visible cyan boundary.

## Enemy archetypes

- **Scout:** lower health, faster movement, quicker firing, and slightly wider detection.
- **Heavy:** substantially higher health, slower movement, and slower firing.
- **Veteran:** increased health, movement, detection, and faster firing.

## Horde arena

- Enter the central cyan ring in `Main_Scene` to start the first wave; the mode does not start automatically.
- The first wave contains four HoverBots. Each cleared wave adds two more enemies, up to a cap of 18.
- Spawned bots cycle through Scout, Heavy, and Veteran profiles. Their health increases by 12% per wave.
- A six-second breather follows each cleared wave. A small HUD banner shows the current wave and remaining horde enemies.
- Existing hub enemies remain independent of the wave count. The arena uses the existing FPS enemy managers and baked NavMesh.

## Female soldier squad companion

- The companion uses the existing `Assets/civilian_girl/Prefabs/civilian_girl.prefab` character model already included in `Main_Scene`, preserving her original face, eyes, eyelashes, hair, skinned meshes, and assigned materials. The setup creates a separate companion instance beside the player; the manually placed `civilian_girl` reference in the scene is left untouched. She follows automatically, identifies hostile FPS actors, and fires supporting hitscan shots without requiring commands or extra buttons.
- Her humanoid Avatar is taken from `Assets/civilian_girl/Models/civilian_girl.FBX` and is paired with the existing Starter Assets locomotion controller when available. Her Actor affiliation is copied from the player so enemy AI treats her as a teammate rather than a hostile.
- The companion has configurable voice clip arrays for soft hit reactions, combat callouts, and occasional idle conversation. The arrays are intentionally empty until suitable US-English voice recordings are assigned in the Inspector; no recorded voice assets are included in this change.
- Tune follow spacing, detection/weapon range, fire rate, and damage on the companion component.

## Player shield

- The shield activates automatically when the player takes damage and is ready.
- It blocks follow-up damage for **5 seconds**, then enters a **30-second recharge** period. Recharge begins after the active period ends.
- While active, a translucent cyan energy shell surrounds the player, with a pulsing cyan screen-edge shimmer and a brief activation flash visible from the first-person camera. A HUD indicator shows whether the shield is ready, active (with remaining seconds), or recharging.
- The hit that triggers the shield is already applied; protection starts immediately afterward. The shield uses the FPS framework's Health invincibility flag, so it blocks all incoming damage, not just bullets.

## New weapons

- **Overdrive Blaster:** rapid automatic fire, a 24-round reserve, light spread, and reduced recoil.
- **Fireworks Rocket:** three-round launcher. On impact it triggers a colorful particle burst and defeats all active FPS bots in the scene. It does not damage the player.

## Notes

The setup command adds the shield ability to the Main_Scene player and requires `Main_Scene` to be the active scene so that it cannot accidentally edit the FPS sample scene or an arcade scene. Run the command only once; it checks for existing pickups and the arena and avoids placing duplicates. The generated prefab assets can be inspected and adjusted before committing.

Unity Editor / Play Mode testing is required. This repository-editing environment cannot run the Unity Editor or validate a player build.
