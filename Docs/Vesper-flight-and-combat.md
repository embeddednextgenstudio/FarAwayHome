# Vesper flight and combat

Both cities share Main_Scene. The exterior travels between the ports while the crew walks on a fixed deck. The existing Vesper OBJ supplies the exterior. The runtime binds the giant ship's Central Atrium, Command Bridge and Hangar, and builds navigation from the interior colliders on first boarding. The city streamer follows the exterior while piloting. Returning to the deck engages station keeping. The existing free-roam snapshot carries the dock, orbital pose and occupancy as optional fields for backward compatibility.

## Controls

Step onto either Vesper dock. E or gamepad X calls the ship if the berth is empty. Press again after docking to board and launch in cockpit view. F or Y boards the walkable interior while docked. At the bridge, the same control launches the ship or resumes orbital piloting. W/S or the left stick sets throttle. The mouse or right stick steers. Q/R or the bumpers roll. Sprint boosts. C or R3 changes camera, F or Y leaves the helm, and Tab or A selects the other city. Fly within 510 metres of the orbital approach and press E or X to land. Use the hangar terminal to disembark.

## Combat

Hoverbots and turrets interrupt attacks at critical health. Aim directly at a staggered enemy within 2.6 metres and press V or L3 to start a short weapon strike. The final hit checks range and line of sight again and uses the existing Health damage path. Invasion units use their own combat director and drop pending attacks during stagger. The mission commander retains its scripted retreat. Skinned robot armor is baked in the pose at death. Debris capacity is shared across robots.

## Verification

Unity 6000.6.4f1 compiled the gameplay, AI, runtime and Editor assemblies. Programmatic Play Mode checks on the desktop project exercised boarding at the occupied port, party arrival, launch, orbital sky, leaving and resuming the helm, blocked orbital disembarkation, landing at both ports and exit placement. A hoverbot entered stagger at 20 percent health. Calling the destruction path on the actual turret produced three physical armor pieces from its three skinned meshes.

The initial checks used direct gameplay calls and shortened cinematic durations. A follow-up test used queued E-key presses from outside the terminal radius on each rebuilt dock. Helix summoned the Vesper from Meridian and launched. Meridian also launched after the return landing. Both launches reached orbit with the cockpit active. Physical controller input, cinematic framing, full mission progression, airborne save/reload, and prolonged companion navigation still require playtesting. The Editor reported off-NavMesh agents on activation in Meridian and in the test enemy spawn. The robot destruction check measures the armor effect independently of those warnings.

The desktop branch extends seven existing local commits. Draft PR 193 covers the Vesper and robot changes supported by the GitHub main branch. The desktop invasion code, packaged audio and cockpit assets, crew watch and extended save integration use the local baseline.
