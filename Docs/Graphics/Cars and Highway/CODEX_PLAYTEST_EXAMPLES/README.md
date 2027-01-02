# Codex: examples from the current playtest

Source: `cars.mp4` (1 min 58 s, 982×550, compressed). Magenta boxes mark the problem.
Code checked at commit `9a66224`.

**This scene comes first.** The footage is the Mars megahighway, built at runtime by
`Assets/FPS/Scripts/Gameplay/FAHMegaHighway.cs` and drawn with
`Assets/Resources/FAHExpressway.shader`. Where `CODEX_GRAPHICS_REALISM_PLAN.md` says to build a
city block in `Main_Scene`, do the highway work below first. Changing URP Lit materials or the
`FAH...Builder` tools will not change most of what is on screen here.

## Target look
![target](images/00_target.jpg)

Borrow: textured asphalt, shadows that ground the car, facades with depth, crisp sunlight.
Keep the Mars setting and the sci-fi design.

## 1. No shadows under vehicles (0:24)
![shadows](images/01_shadows.jpg)

- **Now:** cars look pasted onto the road.
- **Cause in code:** traffic is drawn with `ShadowCastingMode.Off`, and so are the road surfaces.
  The highway shader reads the main light without shadow attenuation and has no ShadowCaster pass.
- **Do:** add shadow receiving to the shader, let nearby vehicles cast shadows, and add a soft
  contact shadow under every vehicle.
- **Accept:** every car within 60 m has a visible shadow that moves with it.

## 2. Road turns see-through (1:04)
![glass road](images/02_see_through_road.jpg)

- **Now:** structures and wire shapes show through the driving surface.
- **Cause in code:** the `cityGlass` section of `BuildSpan` sets road alpha to 0.78. It looks
  intentional.
- **Do:** ask the owner whether to keep it. If not, make it opaque and restore the underside.
  If so, limit glass to marked side panels.
- **Accept:** lanes and cars are readable over the whole ring.

## 3. Road and terrain look flat (0:34)
![terrain](images/03_terrain.jpg)

- **Now:** the road is one tan-grey tone and the mountains are plain orange.
- **Cause in code:** the road is vertex color times a texture. The albedo and normal textures are
  assigned but barely read on screen, and the road has no specular response.
- **Do:** darken the asphalt, add roughness and specular, lane wear and patches. Give the terrain
  rock textures with slope blending and distance haze. Terrain is a separate system: find its
  material in the Editor first.
- **Accept:** asphalt grain and rock layers are visible from the chase camera.

## 4. Buildings are flat window grids (1:24)
![buildings](images/04_buildings.jpg)

- **Now:** dark slabs with evenly spaced squares.
- **Do:** add window recesses, floor ledges, a few facade families, roof silhouettes and a
  detailed tunnel portal.
- **Accept:** two neighboring towers are clearly different, with depth visible at an angle.

## 5. Buses and trucks are boxes (1:53)
![box vehicle](images/05_box_vehicle.jpg)

- **Cause in code:** `CoachBody` and `BuildFleet` assemble them from boxes.
- **Do:** replace with modeled, licensed or original vehicles with glass, wheels, lights and LODs.
- **Accept:** no untextured box is recognizable as a vehicle body.

## 6. Car hangs tilted above the road (1:48)
![car off ground](images/06_car_off_ground.jpg)

- **Do:** reproduce it first. It may follow a collision. Check ground snapping and wheel contact.
- **Accept:** a resting car has its wheels on the road.

## 7. Passenger clips through the car (0:10)
![passenger](images/07_passenger_clipping.jpg)

- **Do:** check the seat anchor, pose and windscreen frame for this car model.
- **Accept:** no body part passes through the car, from any side.

## 8. Objects block the chase camera (1:33)
![camera](images/08_camera_blocked.jpg)

- **Do:** add camera collision or fade out objects between the camera and the player's car.
- **Accept:** the player's car stays visible while passing large vehicles and posts.

## Order of work

1. Items 1 and 3 (shadows and road): the largest visual gain.
2. Items 6, 7 and 8 (bugs).
3. Item 2, after the owner decides.
4. Items 4 and 5 (new art).

For each item, capture the same viewpoint before and after in the Editor, and report frame time.
Target 60 FPS at 1080p on an RTX 3050 6 GB laptop.
