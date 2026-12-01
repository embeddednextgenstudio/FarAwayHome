# Pedestrian locomotion validation

Runtime validation is pending. In Unity, clear the Console and enter Play Mode.
Select City resident 0099 or another streamed civilian in Scene view with Gizmos enabled.
Record path status, body/agent gap and traversal state.

## Test matrix
- Curb heights: 5, 12, 20, 35, 50, 65 and 80 cm; measure actual collider surfaces.
- Approach angles: straight on, 25, 45 and 65 degrees; repeat from both sides.
- Repeat with male and female UMA residents and both NavMesh and street fallback.
- Observe ten attempts per condition; record success without player push, time stalled, visible foot penetration and landing failures.
- Test two opposing pedestrians, narrow pavement, player blocking the landing, streaming out/in and evacuation.
- Check campfire activities, companion following and mission movement for regressions.

## Performance
Compare identical camera positions and NPC counts before/after using Unity Profiler.
Record median and 95th percentile frame time, main thread, physics, animation and GC allocations.
Compare nearby and distant populations; verify no recurring exceptions.

## Acceptance
Ordinary curbs crossed without player assistance or repeated oscillation; unsafe obstacles rejected; no persistent agent/body divergence, visible foot penetration or new exceptions. No material frame-time regression. Record failures rather than marking unexecuted tests as passed.
