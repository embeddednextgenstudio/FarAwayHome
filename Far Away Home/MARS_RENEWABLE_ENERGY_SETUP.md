# Mars wind turbines and solar farm

## Install
1. Merge this PR and pull into Unity 6.
2. Open Main_Scene and save a backup.
3. Run **Tools > Far Away Home > World > Add Mars Wind Turbines and Solar Panels**.
4. Select **FAH Mars Renewable Energy Farm** in the Hierarchy. Inspect each structure's position relative to buildings, lake, paths and slopes. Move individual turbine/array roots if necessary, then save.
5. Enter Play Mode to see turbine rotors spin and panels track the sun if the Mars day/night weather sun is available.

## What's included
- Four 22-metre wind turbine masts with three rotating blades and metallic foundations.
- Six modular solar arrays with blue photovoltaic cells, support pedestals and adjustable tilt.
- Runtime **Mars Renewable Energy** component on each structure with rotor speed, tracking toggle, tracking speed and sun reference.
- Automatic ground-height sampling against the largest Mars terrain MeshCollider.
- Repeated menu use selects existing structures rather than duplicating them.
- Materials are created once in Assets/FarAwayHomeGenerated.

## Notes
- These are lightweight **visual props**. They do not generate electricity, supply buildings or affect missions yet.
- Wind power on Mars is limited by its thin atmosphere; solar is intended as the primary supply.
- Solar tracking works with RenderSettings.sun when present; assign the **Mars Sun - directional light** manually to the **Sun** field if necessary.
- The installer places structures in predetermined zones near the colony; they may intersect player-built structures or steep slopes. Reposition manually.
- Decorative geometry has no colliders to avoid obstructing navigation; add suitable colliders if the player must not walk through equipment.
- Unity compilation and visual testing have not been performed remotely.
