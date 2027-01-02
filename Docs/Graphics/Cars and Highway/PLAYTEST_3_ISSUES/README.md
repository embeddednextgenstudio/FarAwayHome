# Playtest 3: issues for Codex

Source: 6 min 24 s recording, 974x546. Based on sampled frames only; the latest code was not available.
Priority: P1 breaks the scene, P2 is an obvious defect, P3 is polish.

Looks better, keep: the city deck reads as opaque in the sampled frames, buses and trucks have real shapes, and road markings are clear.

## 1. [P1] Flat grey surface fills the view (2:55)

![Flat grey surface fills the view](images/01.jpg)

- Seen: A large untextured plane covers most of the screen, just after climbing around a tall building. Cause not confirmed.
- Do: Identify the object under the crosshair. Check for a roof or blockout mesh with a missing material, or a camera inside geometry.
- Pass: Rooftops render with finished materials and the player cannot get inside a shell.

## 2. [P1] Tunnel entrance stands as a thin shell (5:49)

![Tunnel entrance stands as a thin shell](images/02.jpg)

- Seen: The portal looks like a loose frame in front of the hill, with open space around it.
- Do: Close the gap between portal and terrain, and give the shell thickness.
- Pass: No sky or back faces are visible around the entrance from the road.

## 3. [P2] Headlights draw as white crosses (3:06)

![Headlights draw as white crosses](images/03.jpg)

- Seen: Parked and stopped cars show white X shapes where the lamps should be.
- Do: Check the headlight mesh, UVs and emissive material on this car model.
- Pass: Lamps have a headlight shape from near and far.

## 4. [P2] Passenger pose looks wrong (2:22)

![Passenger pose looks wrong](images/04.jpg)

- Seen: The legs and lap bunch up into the dashboard area.
- Do: Check seat anchor, leg pose and clipping for this car.
- Pass: A natural seated pose with nothing passing through the car.

## 5. [P3] Traffic is almost all red and purple (3:06)

![Traffic is almost all red and purple](images/05.jpg)

- Seen: Cars blend into each other and into the red landscape.
- Do: Add white, silver, blue, black and yellow paint variants.
- Pass: Neighboring cars are usually different colors.

## 6. [P3] Tunnel interior is flat (6:00)

![Tunnel interior is flat](images/06.jpg)

- Seen: Plain walls and ceiling, with no lamps or sense of depth.
- Do: Add wall panels, ceiling lamps, darker exposure inside and reflections on cars.
- Pass: Speed and distance read clearly inside the tunnel.

## 7. [P3] Ground far below is one flat orange (3:49)

![Ground far below is one flat orange](images/07.jpg)

- Seen: Large areas have no rock, sand or road detail.
- Do: Add slope-blended textures and distance haze.
- Pass: No large single-color area seen from the highway.

## 8. [Check] Yellow shape and thin line near the viewpoint (0:11)

![Yellow shape and thin line near the viewpoint](images/08.jpg)

- Seen: A plain yellow polygon and a long blue line cross the view. They may be intended.
- Do: Identify both objects. Finish their materials, or remove them if they are debug or blockout geometry.
- Pass: Each is recognizable as part of the world, or gone.

## Rules for this round

Fix items 1 to 4 first. Reproduce each one before changing code. Send before and after captures from the same viewpoint, and report frame time.