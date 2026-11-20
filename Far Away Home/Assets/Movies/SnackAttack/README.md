# Snack Attack

Original 20-second dialogue-free dinosaur cartoon for Far Away Home.

Moss investigates a bucket of popcorn, knocks it over, then chases Pip as the smaller dinosaur steals the snack.

Deliverables:
- SnackAttack.mp4: 1280 × 720, 24 fps, H.264, stereo AAC.
- SnackAttack.blend: editable Blender 5.2 project, original modelled characters and set, procedural materials, lighting, camera, and keyframed animation.
- SnackAttack-original-audio.wav: original synthesized score and comic foley, 48 kHz stereo.
- ../snack_attack.py and ../snack_sound.py: reproducible scene and audio generators.

All geometry, character designs, staging, animations, and synthesized audio were created for this short. No reference movie footage, third-party characters, sampled music, or cloned voices were used.

Render: Blender 5.2.3 LTS, Eevee, 480 frames, 1280 × 720.
Encode: FFmpeg libx264, yuv420p, AAC 48 kHz; loudness normalization at -18 LUFS / -2 dBTP.

The MP4 is also copied into the Unity project's Assets/Movies/SnackAttack folder. Cinema-screen playback wiring is separate from generating/importing this movie.
