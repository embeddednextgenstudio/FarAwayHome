# Far Away Home: graphics round 2

Compares the first playtest (cars.mp4) with the new one (update.mp4) and the repo at commit 4c95c24 (changes since 9a66224). Code was read, not run: frame rate and memory are unmeasured.

## Progress: shadows

![Progress: shadows](images/progress_1_shadows.jpg)

- Done: traffic casts and receives shadows, contact shadows were added, and shadow distance and cascades went up in every tier above Low.
- Keep this. Measure its cost before adding more.

## Progress: road and color

![Progress: road and color](images/progress_2_road_rocks.jpg)

- Done: the asphalt is darker with a specular response, outdoor saturation went from -18 to 0, contrast from 18 to 8, and SMAA is used from Medium up.
- The rocks in the new clip are textured. The two clips show different viewpoints and I saw no terrain change in the diff, so check the old slopes too.

## 1. Car hangs above the road (1:33)

![1. Car hangs above the road (1:33)](images/01_floating_car.jpg)

- Still open. Reproduce it, then check ground snapping, collider and wheel contact, including after a collision.
- Pass: a resting car has its wheels on the road.

## 2. Passenger clips through the car (1:16)

![2. Passenger clips through the car (1:16)](images/02_passenger.jpg)

- Still open. Fix the seat anchor and pose for this car model.
- Pass: no body part passes through glass or frame from any side.

## 3. See-through road (0:51)

![3. See-through road (0:51)](images/03_see_through.jpg)

- Still present on the cityGlass spans (alpha 0.78 in BuildSpan). Owner decides: keep glass, or make it opaque.
- If it stays, limit glass to side strips so lanes remain readable.

## 4. Brown blotches on the road (1:41)

![4. Brown blotches on the road (1:41)](images/04_road_blotches.jpg)

- Cause not confirmed. Use Frame Debugger to tell apart transparency, terrain poking through the deck, shadow artifacts and the asphalt texture.
- Pass: asphalt reads as one continuous surface with subtle wear.

## 5. Buses, trucks and traffic variety (0:59)

![5. Buses, trucks and traffic variety (0:59)](images/05_vehicles.jpg)

![5. Buses, trucks and traffic variety (0:59)](images/ref_6_traffic.jpg)

- Left: current. Right: reference.
- Replace box bodies (CoachBody, BuildFleet) with modeled vehicles with LODs. Add at least 4 more car silhouettes and lit head and tail lights.
- Pass: no vehicle reads as a box, and neighboring cars differ in shape.

## 6. Ground and city below the highway (1:57)

![6. Ground and city below the highway (1:57)](images/06_ground_city.jpg)

![6. Ground and city below the highway (1:57)](images/ref_7_city_depth.jpg)

- Left: current. Right: reference.
- Give the flat orange ground rock and sand textures with slope blending. Add streets, setbacks, rooftop detail and distance haze to the lower city.
- Pass: no large single-color area from the highway.

## 7. Towers (3:04)

![7. Towers (3:04)](images/07_towers.jpg)

![7. Towers (3:04)](images/ref_2_sunset.jpg)

- Left: current. Right: reference.
- Add window depth, floor ledges, crown details and a few lit floors. Keep the sci-fi shapes.
- Pass: towers show depth at an angle and separate from the sky with haze.

## 8. Dull light late in the clip (2:56)

![8. Dull light late in the clip (2:56)](images/08_dull_light.jpg)

![8. Dull light late in the clip (2:56)](images/ref_3_wet_street.jpg)

- Left: current. Right: reference for a soft overcast that still reads well.
- Check which weather or time preset is active. Keep car colors distinct and add emissive lamps and tail lights.

## Car paint and glass

![Car paint and glass](images/ref_4_car_paint.jpg)

![Car paint and glass](images/ref_5_headlights.jpg)

- Targets: sharp environment reflections, dark tinted glass, visible headlights, soft contact shadow.
- Add box-projected reflection probes along the highway and tune car materials. Cars are drawn with DrawMeshInstanced and box vehicles use a fixed sky color in the highway shader, so check that probes actually reach both.
- Motion blur on the surroundings should stay mild, with the player car sharp.

## Overall target

![Overall target](images/ref_1_gameplay.jpg)

- Use this as the main in-game target. The reference images come from other games and demos: use them to compare only, never as game assets.

## Order of work

- Order: 1, 2 and 4 (bugs), then 3 (after the owner decides), 5, paint and glass, 6, 7, 8.
- Before more art, record CPU and GPU frame time at 1080p. Target 60 FPS on an RTX 3050 6 GB.
- Also still unchanged: InvasionGraphicsBudget cuts texture resolution on 6 GB GPUs or 16 GB RAM when a mission is launched.
- For each item, deliver before and after captures from the same viewpoint, the files changed and what was tested.
