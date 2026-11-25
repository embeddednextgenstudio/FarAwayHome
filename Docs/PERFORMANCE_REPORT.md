# Far Away Home performance baseline

Target is 1920 × 1080, 60 FPS, SDR. At 60 FPS, CPU and GPU frame time each need to fit within 16.67 ms.

No before-or-after frame-time capture has been recorded for this batch. Use a fresh Windows player and record CPU, GPU, RAM, build profile, quality preset, resolution and driver. Capture median and 95th percentile CPU and GPU frame time, allocations, draw calls and memory for the opening, Glass Meridian on foot, a drive and a street incident.

Existing crowd limits are 100 streamed city identities with at most 10 active full avatars. Street incident timing allows one incident at a time. These are configuration limits, not measured performance results.

## Reference hardware recorded in the Editor

Intel Core i5-13450HX, GeForce RTX 3050 6 GB Laptop GPU, and 16 GB RAM. Rendering backend and driver should be recorded during the first standalone capture.
