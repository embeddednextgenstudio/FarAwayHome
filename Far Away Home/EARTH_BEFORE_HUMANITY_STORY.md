# FAR AWAY HOME — Earth Before Humanity

## Story direction
The player's long-term objective is to survive, establish food security with the companion, salvage and rebuild an experimental Earth-return drive, and return home. The apparent victory becomes a temporal mystery: the drive arrives on prehistoric Earth, long before modern humans.

**Scientific framing:** Humans did not evolve from modern monkeys; humans and modern monkeys share ancestors. The ending depicts plausible early hominins, not a monkey transforming into a human within a lifetime. The precise epoch and species will be chosen later with research.

## Narrative structure
1. **Homecoming:** Recover the research data core and seed vault; unlock the first propulsion archive. This establishes the survival and agriculture loop.
2. **The Greenhouse:** Establish sustainable hydroponics; harvest fruit and restore life-support capacity.
3. **Broken Engines:** Retrieve propulsion coils and shielding from dangerous facilities; build modular upgrades.
4. **The Time Anomaly:** Decode evidence that the transit drive shifts time as well as distance. The companion raises concerns about changing history.
5. **The Last Jump:** Complete ship systems, gather provisions, decide whether to risk the experimental journey.
6. **Earth Before Humanity:** Enter an ancient atmosphere, land safely, observe early hominins without interfering, and discover there is no modern civilization.
7. **Final choice:** Stay and protect the developing world, or attempt another jump toward the player's original era. Neither outcome should imply a scientifically unsupported instantaneous evolutionary transformation.

## What is actually implemented in this PR
- An optional **Earth Return Archive** console placed through **Tools > Far Away Home > Story > Install Earth Return Archive**.
- The archive is gated by the existing Homecoming completion reward flag, and displays a short series of story pages using E / Xbox X.
- No new gameplay scene, cinematic, hominin characters, shipbuilding, finale choice, timeline simulation, or Earth environment has been created yet.

## Setup
1. Merge this PR (and the Homecoming rewards PR #59 if not yet merged), pull and open `Main_Scene`.
2. Run **Tools > Far Away Home > Story > Install Earth Return Archive**.
3. Move the console to a reachable ship location and save the scene.
4. Finish Homecoming's debrief to unlock the archive, then press **E / Xbox X** near it to read the story.

The archive is an early narrative foundation. It does not replace the main gameplay objective UI or solve the separate FPS 12-enemy objective. Unity compile and Play Mode testing remain necessary.
