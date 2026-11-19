# Rosey dialogue voices

Select Assets/Audio/Dialogue/Rosey/Rosey Dialogue.asset in Unity. Expand Topics. Drag an imported MP3 or WAV into Opening Voice for the response to a topic. For a reply after a selected player line, expand Choices and use Companion Voice. Player Voice is optional and separate. Edit Opening Line and Companion Reply to match the words spoken in each recording. The supplied recordings were assigned by their filenames, not transcribed.

Both Rosey import variants reference this shared asset, including characters invited from the home computer after renaming. Existing voice slots, lip sync, subtitles and response delays remain active.

Four supplied clips are imported in this folder. A combined 25.8-second mono sample was prepared for the explicitly authorized HeyGen clone. The reusable clone is named Rosey; further voice generation uses the connected service, rather than placing account credentials in the game.

The HeyGen clone is ACTIVE as Rosey. The generated jet ski invitation is imported as Rosey_JetSki_Invitation.wav and assigned to a fifth topic. VoiceManifest.json stores the reusable voice ID and the generated script; it contains no credentials. Runtime tests verified both original and generated playback, profile inheritance on both Rosey variants, matching text for the generated line, and the existing lip-sync source connection.

Edit the shared asset outside Play Mode, then restart or re-invite Rosey to load changes.
