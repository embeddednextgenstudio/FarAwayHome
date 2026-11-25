# Vesper 3D star map

## Open the map

In Free Roam, board the Vesper and approach the Command Bridge console. Press **N** or **D-pad Up**. The same controls open navigation while piloting in orbit. With Mars selected, choose a spaceport, plot a course, then confirm. **Escape** or **B** returns to the ship. **Delete** or **X** clears the plotted course.

Drag the map or use WASD or the right stick to rotate. Scroll or use **+ / −** or **LB / RB** to zoom. Click an object or select it from the list. Keyboard arrows and the D-pad move between bodies and their landing sites. After landing, leave through the existing hangar airlock. Return to the same port terminal to board again.

## Implementation audit

- The two playable ports, their arrival anchors, the Vesper interior, orbit patrol, camera handoffs and landing sequences already exist in `Main_Scene`. The star map uses that flight state machine. A flight between registered ports keeps the existing same-scene transit and landing.
- FieldTerminal owns the cursor, clock and modal input. The new ship page shares its visual language but keeps the district map and Mars globe available on their existing controls. Navigation is gated during the Homecoming opening. The panel reuses current mission objectives when available.
- The destination catalogue is `Assets/FPS/Resources/MarsTravel/SolarSystem.json`. Add bodies after their parents and use stable IDs. Helix and Meridian are the two scene-bound landing corridors. Other entries are informational until their playable environment and route exist.
- The existing Free Roam snapshot stores the plotted landing ID alongside the dock, orbit pose and occupancy. Older saves have an empty route. A save captured during launch or landing returns to the last completed dock with the route still available for confirmation. Real discovery progression, interplanetary scene loading and fuel are outside this batch.
- The concert fix filters audience spawn rays to nearby support surfaces and calibrates the animated model to its grounded actor using the lowest mapped ankle or toe. The stage hair tint now stays inside the SDR color range.

## Editor checks

Use **Tools → Far Away Home → Space Travel → Preview star map** to rotate or zoom the live render without opening Play Mode. **Validate star map** checks catalogue IDs and moon parents, port bindings in the open main scene, build-scene eligibility, save compatibility, vehicle route serialization, actual rendered pixels and independent body picking. In headless mode it skips the graphics check.

Unity 6000.6.4f1 compiled the gameplay, main and Editor assemblies. The validator passed in Edit Mode with Main_Scene open, including the real render target, Mars and Phobos picking, rotation and zoom, the two existing spaceport bindings, and the ship snapshot round-trip. A temporary concert preview also corrected a 1.4-metre model offset to 3 centimetres of boot clearance on both Joy and Molly. The live Editor stayed in its existing mode.

The remaining gameplay checks cover both directions of flight from the bridge and orbital helm, manual return through the airlock and reboarding, controller ownership, save/reload at a plot and during transit, and a smoke pass in Homecoming, Penal Colony, Hyper Racing and Free Roam. Play the concert at Helix and inspect several imported rigs through a dance change.

## Research and design notes

The map uses the Solar System as a schematic, with exaggerated moon separation and an orbital layout sized for navigation. The catalogue uses NASA’s descriptions for categories and environmental context. The exoplanet material is a separate reference for future systems beyond Sol. [NASA Solar System](https://science.nasa.gov/solar-system/) · [NASA Planetary Fact Sheet](https://nssdc.gsfc.nasa.gov/planetary/factsheet/) · [NASA Exoplanets](https://science.nasa.gov/exoplanets/)

The Heleus reference suggested treating space itself as the central composition. Vesper uses its own horizontal navigation layout, sparse stars, warm solar lighting, cool orbit lines, a mint route and amber locked states. MY.GAMES’ article emphasizes composing around a focal point and reserving contrast for the current action. In Far Away Home, that suggests checking objective readability in representative 1080p SDR captures before adjusting global exposure or adding more emissive surfaces. [Heleus reference image](https://static.wikia.nocookie.net/masseffectandromeda_gamepedia_en/images/8/88/Heleus_Cluster.png/revision/latest?cb=20191021213828) · [MY.GAMES lighting and color](https://mygames_dev.artstation.com/blog/Lzz8q/using-light-and-color-in-game-development-a-beginner-s-guide)

WeaverDev’s procedural animation project is a reference for terrain-aware contact. The concert change keeps the authored dance clips and corrects the height of the rendered rig against the support position. If walk and slope contact is expanded later, individual foot targets and stable planted steps are the next useful comparison. [WeaverDev’s procedural animation project](https://weaverdev.itch.io/procedural-animation-tutorial)

Unity’s enemy AI guide describes sense-think-act loops, readable states and telegraphed attacks. The useful Far Away Home follow-up is to test existing invasion transitions from patrol to suspicion to engagement, preserve clear audio and animation tells, and give boss phase transitions explicit conditions with readable recovery windows. This batch leaves the invasion and patrol decision logic as authored. [Unity enemy AI design guide](https://unity.com/blog/how-enemy-ai-works-video-games)

