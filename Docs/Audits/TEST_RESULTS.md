# Far Away Home test results

## 25 November 2026

| Check | Result |
| --- | --- |
| Unity gameplay assembly using the cached compiler configuration | Compiler exited successfully for changed sources. |
| Main_Scene Editor hierarchy | One Homecoming mission. Seven required object references assigned. Zero missing script components in the inspected hierarchy. |
| Traffic and interaction setup | Twelve traffic cars, including two police cruisers, and one living-world interaction host in the inspected scene. |
| Main branch identity | Local and GitHub branch tip both `6d755a86`. |
| Windows build, performance capture and Play Mode | Pending. Existing Editor scene was dirty before this batch. |

### Runtime regression checklist

- Use an isolated profile to launch Free Roam and Homecoming from IntroMenu.
- In Homecoming, check keyboard E and controller X near a mission objective while a talk, shop or car interaction is also in range. Only the mission action should fire.
- Validate combat, pursuit, orbital return, recorder and debrief with visible objectives. Check death recovery and reward persistence.
- In Free Roam, approach different pedestrians and listen to the three topics. Check that the spoken line matches the subtitle.
- Observe work and break trips. Witness a dispute and a car theft in Glass Meridian, then follow the responding cruiser and verify civilian reactions.
- Capture CPU and GPU frame times at 1920 × 1080 SDR in idle city, driving and during a street incident.

### Additional checks

- The temporary Unity Editor preview passed the Homecoming hostile-count transition. Two reports left the objective at Clear Station. The third advanced it to Retrieve Core. This check exercised stage logic, not input or combat in the main scene.
- Unity resolved all effective build scene assets, the invasion commander and soldier prefabs, the emergency command post, the cast asset and the Homecoming prologue voice.
- The authored NPC voice batch contains 39 locally synthesized clips. The generated audio is bundled with the game and requires no runtime service.
- Unity loaded all 39 NPC clips by their expected resource keys. The WAV check confirmed 24 kHz mono PCM, non-silent audio, and durations from 2.37 to 7.94 seconds.
