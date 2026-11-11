# Companion navigation / clipping improvement

## What changed
When the companion cannot obtain a complete NavMesh path, her fallback movement no longer blindly moves straight through buildings and props. It now:
- Uses a capsule cast to detect nearby solid obstacles.
- Tries a sideways detour when the direct route is blocked.
- Stops rather than clipping when all routes are blocked.
- Probes ground height and avoids sudden height changes, cliffs and airborne walking.
- Ignores the companion's own collider and rover collider in ground checks.

## Testing
1. Merge and pull, open Main_Scene, restart Play Mode.
2. Say **follow me** and walk past building corners, platform supports and the rover.
3. Test both on and off baked NavMesh areas.
4. Watch for her stopping at tight passages or uneven steps. This conservative fallback may stop instead of climbing steep geometry.

## Scene setup
This is a safety fallback, **not a replacement for a baked NavMesh**. For smooth walking, bake navigation across the accessible Mars terrain and around all colony buildings, and ensure the companion's NavMeshAgent radius, height and step settings fit passages. Large objects should be included in the bake or use NavMeshObstacle with carving where appropriate.

Inspector tuning on **MainHubFemaleSoldierCompanion**:
- Fallback Body Radius: 0.4 m
- Fallback Body Height: 1.65 m
- Fallback Obstacle Lookahead: 1.25 m
- Fallback Ground Probe Height: 3 m
- Fallback Max Ground Step: 0.75 m

Unity Play Mode and animation testing have not been performed remotely.
