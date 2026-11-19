# Lake and home activities

All additions are local in Assets/Main_Scene.unity.

## Home eight-ball
Both homes have a Helios table in the shared living room. Bring a companion nearby and approach the table. E / Xbox X begins; a nearby available companion joins, otherwise it is practice. A/D or left stick aims; W/S or left-stick Y controls power; Space / A shoots. C / RB changes camera. Esc / B exits. F10 / right-stick click opens photo mode.

Sixteen physical balls use standard-sized spheres, continuous collision detection during shots, cloth friction, rail restitution, pocket sensors and numbered solid/stripe materials. House eight-ball rules include open-table assignment, alternating turns, first-contact fouls, cue scratches, ball in hand, and early-eight loss. Cueing and opponent stances are procedural; spin/English and captured character animations remain follow-up work.

## Lake Helix
The lake is east of Glass Meridian at world (1450, -5.84, 0), joined by a boardwalk near (1327, -5.2, 0). E / A boards the player jet ski; WASD or triggers + left stick drives; Space / B brakes; R / X starts or cancels a three-lap race; E / A at low speed returns to the dock. Right mouse / right stick orbits the camera. F10 / right-stick click opens photo mode. Nearby available companions ride opponent skis; NPC riders fill vacancies. Eight numbered buoy gates must be passed in order. The dock swim panel uses E / X to invite or return nearby companions.

The water uses three directional wind-wave components with dispersion timed for Martian gravity, shared by rendering, vehicle buoyancy and swimming. It includes refraction, Fresnel reflection, shoreline foam, wakes, and spray. This is an analytic wave model, not a volumetric fluid solver.

## Conversations
Look toward a nearby companion and use Q / D-pad Up. One command panel owns input; six-row pages keep home commands readable. Talk opens a separate one-to-one close-up. Arrows / stick select, Enter / A confirms, Esc / B backs out. Existing dialogue text and optional voice slots are preserved.

## Verification
Unity script and water-shader compilation passed. A controller-input replay completed all three lake laps in 107.441 seconds and wrote a separate validation best-time key. A real companion boarded an AI ski. Mounted photo mode paused and resumed the race. The player controller walked from the city approach onto the dock. Lake swimming tracked a sampled wave height within 0.04 m at the observed instant.

Pool checks covered Xbox X entry, a live physical break, pocketed balls, automatic opponent turns, cue-ball scratch / ball in hand, photo-mode entry and exit, and restored player controls. Three nearby companions produced one command panel; topic selection and response choices were inspected in Game view. Test save keys are separate from normal progression and removed after validation.

Visual inspection used the existing 2560 x 1440 Unity Game view. No 1080p/60 FPS claim is made.
