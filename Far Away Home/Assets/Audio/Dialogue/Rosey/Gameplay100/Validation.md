# Validation — Rosey gameplay pack

## Audio checks

- 100/100 HeyGen requests completed successfully using the existing authorized Rosey clone, ID `8c42882f467d4f15890e7c8ceea5b295`.
- 100 distinct output URLs. Total returned duration: 256.4303628117914 seconds.
- All returned word transcripts match their scripts after punctuation normalization.
- 100 WAV files downloaded as 44.1 kHz, mono, 16-bit PCM.
- Unity installer checks each imported duration against the service duration within 0.04 seconds and verifies non-silent readable waveform data.
- Clips load on demand; the pack is not preloaded at game startup.
- The shared profile contains 100 gameplay lines and retains all 15 existing conversation topics.

## Editor and Play Mode checks

Unity 6000.6.4f1, existing Main_Scene, existing game systems and assets. Editor Game view was QHD, scaled to fit the editor window. This was not a standalone build or a 1080p/60 fps benchmark.

- C# compilation and Unity Console error checks performed after implementation.
- Outgoing Rosey call, incoming queued call, on-screen answer, reply selection including jet ski invitation, portrait view, and hang-up were exercised.
- Live phone lip movement measured a peak mouth amount of 0.269 during a sampled greeting. Home dialogue playback measured peak mouth amount 1.0.
- Ally handset world dimensions checked at approximately 0.07 x 0.14 x 0.009 metres despite a 100x imported hand-bone scale.
- Corrected companion weapon attachment: world scale 100 to 1, muzzle distance from actor approximately 51 metres to 1.2–1.6 metres.
- Armed Rosey registered 22 hits / 2 drone kills in a sampled practice run. A fresh unarmed Rosey borrowed the practice blaster and registered 30 hits / 3 kills; stopping practice restored her previous unarmed configuration and removed the loan.
- Existing player weapon `HandleShootInputs` returned successful fire during the practice test.
- Dance and awake-home context detection and corresponding audio selection verified. Home chatter correctly stayed suppressed during a rest state, then returned after the follow/wake command.
- Swimming context detected after using the actual PoolActorSwimmer setup; clean swimming exit exercised.
- Actual jet ski boarding/race start tested. Rosey boarded an AI race craft and selected JetRace context. Race cancel and player dismount exercised.
- Range placement revised after in-game tests found buildings in the initial sites. Final placement was checked against active and inactive building colliders, moved outside streamed building plots but inside the world boundary, and its local NavMesh rebaked.
- Temporary validation actors and volumes existed only in Play Mode. The saved scene contains the range and map waypoint, not test actors.

## Limits and follow-up

- All clips received automated content, duration, and waveform checks; a complete listening review of all 100 recordings has not been performed.
- Walking/running classification, race-finish queueing, remote incoming-call scheduling, and full controller navigation were implemented but not exhaustively exercised end to end.
- Home, swimming, dance, and race checks exercised representative paths; not every companion model or animation variant was tested.
- Other allies' voice coverage depends on their existing dialogue assets. Their phone replies may be text only. Player replies are text choices.
- Phone presentation uses simple procedural handset geometry and a low-resolution live portrait, not a bespoke authored cinematic animation.
- No standalone player build or broad city performance benchmark was run for this change.
