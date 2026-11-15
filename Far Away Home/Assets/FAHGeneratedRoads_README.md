# Far Away Home — Futuristic Road Builder

## Create a drivable road

1. Open the target scene in Unity **Edit Mode**.
2. Select **Tools > Far Away Home > World > Roads > Create Futuristic Road**.
3. A new road appears under the scene root `FAH_Futuristic_RoadNetwork`, with three `Road Waypoint` child transforms.
4. Select each waypoint and move it with Unity's Move tool. Place it just above the terrain or ground you want the road to follow. Add further waypoints using **Add Waypoint At End** on the road component.
5. Select **FAH Futuristic Road** and click **Rebuild Road Meshes** in its Inspector after moving waypoints or changing width/sampling settings.
6. Press Play and test with PHOENIX GT. Save the scene once satisfied.

## Details

- Curved Catmull–Rom spline segments, adjustable road width and curve resolution.
- Asphalt-colored mesh with non-convex MeshCollider for vehicle wheel and character collisions.
- Separate thin cyan edge lines and optional center line; their material is unlit and looks brightest with compatible scene lighting/post-processing. Bloom is optional and not installed.
- Multiple roads can be created under one network root. To make a junction, align road endpoints; this first version does not automatically stitch intersections or generate intersections, sidewalks, traffic lights or AI traffic.
- The road mesh does **not** conform automatically to uneven terrain. Adjust waypoint heights, add extra points on hills, and test for gaps or steep ramps.
- This is **manual waypoint authoring**, not automatic road placement between named buildings. It deliberately avoids moving buildings or changing terrain.
- Generated mesh/material assets are stored in `Assets/FAHGeneratedRoads`. Removing the road network via **Tools > Far Away Home > World > Roads > Remove Generated Road Network** removes scene objects only; assets are retained to avoid breaking other references.
- Road surfaces are static level geometry. Do not attach Rigidbody to the generated MeshCollider.
- Does not alter existing FPS scripts, NPCs, Asuna, nightclub, laser show, vehicle scripts or missions.
