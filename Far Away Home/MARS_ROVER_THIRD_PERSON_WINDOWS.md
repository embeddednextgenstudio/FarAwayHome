# Rover passenger pose, windows and third-person camera

## Upgrade an existing rover
1. Merge PR and pull in Unity.
2. Open Main_Scene, save a backup, and choose **Tools > Far Away Home > World > Add Two Seat Mars Rover**.
3. The installer upgrades **FAH Mars Exploration Rover** in place. It does not duplicate the vehicle.
4. Inspect the transparent windows and roof, then enter Play Mode.

## Driving view
- **PC F / Xbox A**: enter or exit rover when near.
- **WASD / left stick**: drive.
- **Hold right mouse button and drag**: orbit the third-person camera.
- **Xbox right stick**: orbit camera.
- Third-person camera replaces the earlier cockpit camera while driving. FPS weapon cameras are disabled until exit.

## Companion
- The rover now drives the assigned **Companion Sitting Clip** directly using Unity's Playables API, bypassing walking/idle transitions while seated. The normal Animator Controller is restored on exit.
- Assign an **in-place, looping, humanoid sitting animation** to the rover's **Companion Sitting Clip**. Loop Time and Loop Pose are appropriate.
- The installer lowers the default **Companion Seat Offset** to Y -1.05 to help keep her head inside the cabin. Adjust this field and **Companion Seat Euler** in Inspector for your specific animation/rig. Check that feet and hips don't clip through the rover.
- Existing companion ground/NavMesh exit handling remains.

## Windows
- Hides the old opaque cabin shell and opaque windshield; creates a framed cabin with transparent front, side and rear panes, plus roof and door sills.
- Generated material is saved in Assets/FarAwayHomeGenerated/Rover Transparent Window Glass.mat.
- If the glass looks opaque or pink in your renderer, check URP Lit material Surface Type=Transparent, Alpha=0.22, and blend settings.

## Limitations
- Procedural cabin geometry, not a detailed custom vehicle model.
- Chase camera orbit is input-driven, not automatic Halo camera recentering yet.
- Sitting animation must be imported and assigned; no bundled third-party animation.
- Unity compile and Play Mode tests have not been performed remotely.
