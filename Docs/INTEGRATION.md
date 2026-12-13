# Mission 01 flight cinematics: integration guide

Four new scripts. Copy them into `Far Away Home/Assets/FPS/Scripts/Gameplay/` (same assembly as `MarsInvasion`):

| File | What it does |
|---|---|
| `FlightCommsBackdrop.cs` | Fixes the still background behind Maxime on the comms feed: moving slipstream, bank/sway/vibration, cockpit light flicker, red strobe + shake when you are hit |
| `FighterDeathSequence.cs` | Replaces the instant fireball with a directed crash: flame-out, spin in brief slow motion, pilot screaming or ejecting, mid-air breakup, secondary blasts, big final explosion or ground impact |
| `FlightChaosDirector.cs` | Ambient battle: distant jets exploding, flak, burning wreckage flying past the canopy, panicked radio chatter from both sides, occasional cockpit hits |
| `MarsInvasion.FlightCinematics.cs` | Glue partial for `MarsInvasion` (reuses `Speak`, `PlayEnemySound`, `EmitFlightBlast` and your existing materials/audio) |

## Why the background was still (what I found)

`CompanionCameraOverlay` renders Maxime into a small RenderTexture. In orbital comms it uses a **solid colour background and a 1.8 m far clip**, so nothing exists behind her to move. In street comms it uses a skybox, which also never changes. On top of that the feed only renders **6 times a second** (`CaptureInterval = 1.0 / 6.0`) at 384×216, so even a moving background would look like a slideshow.

## Edits to existing files

### 1. `MarsInvasion.Flight.cs`, `ExplodeFighter`
Add as the **first line** of the method:
```csharp
if (PlayCinematicDeath(target, boss)) return;
```
The callers still deactivate the real jet right after; the sequence plays on a visual clone.

### 2. `MarsInvasion.Flight.cs`, `TickDogfight`
Without this, killing the last enemy jumps straight to `BeginCarrierBoarding()` and cuts the crash off.
```csharp
// before
if (enemyHull <= 0f && ActiveEscortCount() == 0)
// after
if (enemyHull <= 0f && ActiveEscortCount() == 0 && !FighterDeathSequence.Busy)
```

### 3. `MarsInvasion.cs`, `SetPhase`
After `phase = next;` add:
```csharp
UpdateFlightChaosForPhase(next);
```
In `Update()`, just before `switch (phase)`, add:
```csharp
flightChaos.Tick();
```

### 4. `MarsInvasion.Flight.cs`, `SetFlightCamera`
The old shake only reached the opening cutscene. Add this line after **each** `cinema.transform.SetPositionAndRotation(...)` in that method:
```csharp
cinema.transform.position += cinema.transform.TransformDirection(FlightShake());
```

### 5. `MarsInvasion.Flight.cs`, where the player takes damage (about line 1471)
After `lastDamage = flightTime;` add:
```csharp
FlightCommsBackdrop.Hit(.6f);
AddFlightShake(.35f);
```

### 6. `CompanionCameraOverlay.cs`
Add a field:
```csharp
FlightCommsBackdrop m_Backdrop;
```
In the per-frame update, right after the line `m_Camera.farClipPlane = IsOrbitalComms ? 1.8f : ...`, add:
```csharp
var wingman = MarsInvasion.WingmanJet;
if (wingman && !m_Backdrop)
    m_Backdrop = FlightCommsBackdrop.Attach(m_Camera, wingman, IsOrbitalComms, gameObject.layer, MarsInvasion.CommsStreakMaterial);
```
Raise the capture rate during flight comms (this is what makes motion read as motion). In the `m_NextCapture = now + (...)` expression, replace the final `CaptureInterval` with:
```csharp
(MarsInvasion.WingmanJet ? 1.0 / 24.0 : CaptureInterval)
```
The `Reduced` graphics-budget branches stay as they are.

## Optional assets (everything works without them)

* **Pilot scream**: assign a clip to `Pilot Scream` on the MarsInvasion component. Without it you get the subtitle `[SCREAMING]` and the radio lines.
* Pilot panic lines go through `Speak`, so they get your existing radio filter and distortion automatically. Edit the line arrays at the top of `FighterDeathSequence.cs` and `FlightChaosDirector.cs`; all lines are original.
* Better explosion variety: swap `shipExplosion` for a bank of 3–4 clips.

## Tuning knobs

* `FighterDeathSequence`: `total` (3.6 s boss / 2.3 s wingman), slow-motion floor (`.24` / `.38`), `ejects` odds (45% for wingmen), debris cap (14 chunks), `gravity` (13 over the city).
* `FlightChaosDirector`: the `Rand(...)` timers in `Begin` and `Tick`; `intensity` per phase is set in `UpdateFlightChaosForPhase`.
* `FlightCommsBackdrop`: emission rate (150), flow speed range (16–95), vibration amplitudes.
* Accessibility: all new camera shake is multiplied by your existing `storyboardImpactMotion` slider (0 turns it off).

## Test checklist (not yet run in Unity)

1. Dogfight: Maxime's portrait background streams past, banks when you turn, strobes red when you are hit.
2. Kill an escort: spin, scream/eject, breakup, blast. Kill the commander: longer sequence, then boarding starts after the explosion, not during it.
3. Over the city (`urbanSortie`): wrecks hit rooftops and produce a ground impact.
4. Pause mid-crash, restart the dogfight (R after death), skip the mission: no leftover debris, no stuck `Busy` state.
5. Reduced graphics budget: check frame time with the chaos director on; lower `maxParticles` if needed.
