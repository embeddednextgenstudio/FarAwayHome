# Main Hub FPS enemy variety and new weapons

This feature is scoped to `Assets/Main_Scene.unity` and the FPS framework. It does not modify the FPS sample scene or either arcade shooter.

## Setup

1. Open `Far Away Home/Assets/Main_Scene.unity` in Unity.
2. Use **Tools → Far Away Home → Set Up Main Hub FPS Variety + New Weapons**.
3. Review the generated prefabs under `Assets/FPS/Prefabs` and the two placed pickups in the scene.
4. Enter Play Mode and verify enemy behavior, weapon pickup, firing, projectile collision, bot defeat, and fireworks particles.

The editor command creates weapon and pickup prefabs from the existing FPS launcher and blaster assets. It places the new pickups beside the existing launcher and shotgun pickups. It also assigns Scout, Heavy, and Veteran stat profiles to alternating HoverBots. The untouched HoverBots and existing Turrets remain as baseline enemy types.

## Enemy archetypes

- **Scout:** lower health, faster movement, quicker firing, and slightly wider detection.
- **Heavy:** substantially higher health, slower movement, and slower firing.
- **Veteran:** increased health, movement, detection, and faster firing.

## New weapons

- **Overdrive Blaster:** rapid automatic fire, a 24-round reserve, light spread, and reduced recoil.
- **Fireworks Rocket:** three-round launcher. On impact it triggers a colorful particle burst and defeats all active FPS bots in the scene. It does not damage the player.

## Notes

The setup command requires `Main_Scene` to be the active scene so that it cannot accidentally edit the FPS sample scene or an arcade scene. Run the command only once; it checks for existing pickups and avoids placing duplicates. The generated prefab assets can be inspected and adjusted before committing.

Unity Editor / Play Mode testing is required. This repository-editing environment cannot run the Unity Editor or validate a player build.
