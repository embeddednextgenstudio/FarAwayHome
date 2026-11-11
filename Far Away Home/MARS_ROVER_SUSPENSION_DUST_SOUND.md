# Mars rover: animated suspension, wheel dust and engine sound

## Install
1. Merge PR and pull changes into Unity 6.
2. Open `Main_Scene`.
3. Choose **Tools > Far Away Home > World > Add Rover Suspension Dust and Sounds**.
4. Save the scene and enter Play Mode. Drive the existing rover as usual.

The installer is repeat-safe: it rebuilds only the dust emitter objects, reuses the existing `MarsRoverEffects` component, and preserves your Cyber Explorer styling, companion, windows, wheels, controls and camera.

## Effects
- **Six-wheel visual suspension:** Each wheel bobs independently by a few centimeters as the rover travels. The original wheel spin remains. This is cosmetic suspension; it does not use WheelColliders or change terrain collision.
- **Subtle Martian dust:** Six small particle emitters sit near the tires, produce more dust at higher speeds, and stop emitting when parked. Dust colors match the red Martian terrain.
- **Electric rover engine:** An original synthesized electric motor hum is generated at runtime. Pitch and volume rise with speed and throttle.
- **Tire rumble:** A second synthesized loop grows louder while moving.
- **Optional real recordings:** Assign imported clips to `Engine Loop` and `Tire Loop` on `MarsRoverEffects` if you prefer realistic vehicle samples. Clips should be seamless loops.

## Tuning
Select `FAH Mars Exploration Rover` and find `Mars Rover Effects`:
- Suspension Travel: default 0.075 m
- Suspension Frequency: default 3.5
- Dust Max Emission: default 15 particles/s per wheel
- Dust Start Speed: default 1.5 m/s
- Engine Volume: default 0.38
- Tire Volume: default 0.18

Dust uses world-space particles so the plume remains behind as the rover moves. Audio is spatialized, audible near the rover even when outside.

## Limitations
This is a **visual suspension**, not physically simulated springs or per-wheel terrain raycasts. It cannot make wheels individually conform to steep terrain. Dust is a lightweight procedural particle effect. Synthesized sound is an original placeholder; imported audio loops can provide higher realism. No Unity Editor compile or Play Mode test has been run remotely.
