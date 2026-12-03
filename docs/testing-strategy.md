# Testing strategy

**Status:** M1–M3 are accepted. M4 automated validation passed (85 xUnit cases plus startup and both capped/uncapped flight and combat runs). Developer playtest, physical-controller and real-display checks remain outstanding.

## Milestone gates

Run the build and xUnit suite from the repository root for each implementation milestone. Run the existing Godot .NET startup smoke where applicable, plus the milestone-specific checks in the [roadmap](migration-roadmap.md). Before M3 the Godot scene is a scaffold, so a smoke pass is startup evidence only and manual gameplay is not applicable.

```sh
dotnet build BlasterDuelRemastered.sln
dotnet test BlasterDuelRemastered.sln --no-build
godot --headless --path src/BlasterDuelRemastered.Godot --quit-after 60 res://main.tscn
```

`--quit-after 60` is not a 60-physics-step assertion. Run the M3 counted-step scenario separately:

```sh
godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --flight-smoke
```

It exits after 361 consecutive callbacks (two remastered traces and one legacy-geometry restart step) or reports the first mismatch and exits nonzero. Add `--max-fps 30` before `--path` to repeat with a render cap below the physics rate. The scenario exercises the production fit code with synthetic sizes; use a real window and physical controllers for visual clipping, fullscreen, input and platform checks that headless mode cannot cover.

Legacy smoke fixtures retain the original 4:3 playfield in either display layout. New Modern leagues use a 1366 × 768 playfield whose clip matches the fitted stage; test that resizing preserves the selected preset and that both horizontal edges wrap without decorative margins. For the animated fleet, use `--combat-smoke --expect-hd-set --expect-hd-exhaust` with `--reference-fleet=…`. Compare the printed legacy hashes at default and 30 FPS with procedural fallback and the validated pre-change baseline. Test the visual scale independently of the gameplay preset. For visual acceptance, follow ships and shots near both edges in Modern and Classic in a resized window and fullscreen.

M4.5B acceptance build: 0 warnings or errors, 90 xUnit cases passed, Python artwork tests passed, and Godot headless startup and flight smoke passed at default FPS and at a 30 FPS cap. Headless fleet combat and rendered OpenGL fleet combat (default FPS at scale `1.29`, 30 FPS at `--hd-scale=1.28`) each passed 2,520 callbacks. Procedural combat passed 720 callbacks; an explicit missing atlas also reported procedural fallback. Across these combat runs, both presets matched the pre-refinement SHA-256 baselines:

| Geometry | Combat trace SHA-256 |
|---|---|
| 36 × 27 | `DC23DB7069549C46C2E44466DDBF335970B55A6EC97ADA07FC7E6E91DCDA59BD` |
| 60 × 45 | `21C86FC6159548E4134177B1629819600B2D77AB738CF02CFCAAE81BB7597D4C` |

## M4.5C combat effects validation

Run `godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --combat-fx-smoke` on a debug build. This test feeds ordered presentation fixtures at both geometries and checks laser dimensions, unchanged shot bounds, confirmed fire, multiple same-tick impacts, duplicate-snapshot suppression, recoil and rumble limits/recovery, non-lethal smoke and respawn cleanup, wrap discontinuities, independent effect switches and round resets. A six-source synthetic barrage reaches the 384-particle and 64-burst caps and verifies expiry. It tests effect state, not pixels.

Combine `--combat-fx-smoke` with `--combat-smoke` for the live replay. That replay verifies event counts, unshaken coordinate mapping, HD/fallback and gameplay trace parity. Compare the current four-hit hashes below at default and 30 FPS, with enhancements on and off, in procedural/headless and six-ship HD/OpenGL runs. To test HD, also supply `--reference-fleet=… --expect-hd-set --expect-hd-exhaust`. Add `--no-enhanced-effects --no-screen-shake` to compare against M4.5B visuals without changing the combat rules. A rendered smoke checks that the renderer executed without errors; it does not verify pixels, readability, fullscreen behavior, or shake comfort.

M4.5B and M4.5C are developer-accepted. Before the approved damage rebalance, the effects validation build had zero warnings/errors; all 90 original xUnit cases, the Python artwork suite, Godot headless startup, both 361-callback flight smokes, and missing-atlas fallback passed. All four 720-callback procedural replays and all four 2,520-callback rendered fleet replays matched the M4.5B gameplay hashes in both presets, with effects and shake on and off. Rendered validation used Linux and an RTX 4080 with OpenGL Compatibility at default and capped 30 FPS. The capped particle stress fixture verifies state limits, not worst-case render time. No performance benchmark or Windows/Steam Deck results are claimed.

The separately approved four-hit damage rebalance intentionally supersedes the historical hashes; it did not change collision detection. The accepted suite passes all 92 cases: the original 90 plus two four-hit progression cases, one per geometry preset. The effects smoke checks all three flame tiers and clears them on destruction. The current 180-tick combat trace baselines are `8E6D68B06828DB8F56C23266B22A518B41D3428B9094902AEFD1BF3F5AB2C095` (36 × 27) and `CDC12BDFA3E930FEFABC5C144FE0F2536712DC2CEAF461C40CE6DCEF5E23C6A5` (60 × 45).

Acceptance recheck: both current hashes matched in all four headless procedural runs, across Modern and Classic, with effects and shake enabled or disabled together at default and capped 30 FPS. The full rendered HD matrix above describes the pre-rebalance validation, not a rerun of the final baseline.

## M4.5D audio and haptics validation

Run `godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --combat-audio-smoke` on a debug build. The smoke uses temporary silent 8-bit mono and 16-bit stereo PCM, then deletes the files. It checks sample format preservation, once-only launch and accepted-shot routing, manual and automatic relaunch, panning, independent overlap, same-ship retrigger, explosion pool capacity, missing/invalid fallback, assigned-device pulses and disconnect/restart cleanup. The expected missing/invalid warnings are part of the test. The haptics backend is simulated, so this is not a controller or speaker test.

Implementation validation: build passed with zero warnings/errors; all 92 xUnit cases, the Python artwork checks, headless startup, and both flight smokes passed. Four headless combat runs (audio and haptics enabled or disabled, default and 30 FPS) matched the accepted four-hit hashes for both geometry presets. A rendered 30 FPS six-ship HD replay with external silent PCM at maximum configured volume also matched both hashes. No physical controller or original WAVs were used in automated validation.

**Developer acceptance:** Manual audio playtesting confirmed that the game sounds good. The current sound mapping, playback behaviour, and volume settings are accepted. Further audio balancing, if needed, is deferred to M8. Permanent audio and HD artwork storage and audio redistribution clearance remain deferred.

**Deferred physical controller checks:** With multiple real controllers, verify fire, hit, and destruction pulses on only the assigned player, keyboard input exclusion, independent rumble disable, and cleanup on disconnect, restart, or exit. Simulated haptics checks do not establish behaviour on physical controllers or target platforms.

For M4, run the combat scenario with and without `--max-fps 30`:

```sh
godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --combat-smoke
godot --headless --max-fps 30 --path src/BlasterDuelRemastered.Godot res://main.tscn -- --combat-smoke
```

Each invocation runs four 180-tick traces from normal spawns: two presets, each replayed while switching Classic/Modern and synthetic fit sizes. Compare ships, projectile slots, events and busy explosions per callback. Verify event delivery totals independently of drawing and compare the emitted per-preset SHA-256 traces across invocations. The capped run also checks that multiple physics callbacks occurred within a process frame. See [M4 validation](migration-roadmap.md#m4-validation).

## Regression contracts

| Contract | Evidence |
|---|---|
| Fixed step | One Core step per submitted command batch and per active-round physics callback at 60 Hz. Render-only frames and repeated reads advance no steps; multiple callbacks between draws do not drop events. Test help/counter behaviour separately from normal combat and flyout; stalls must not produce larger steps. |
| Controlled replay | Use in-memory fixtures with initial rules/roster, round identity, tick-indexed slot commands and control edges, plus a versioned seed or scripted raw draws once RNG is used. Compare ordered state, events and outcomes by tick; detect extra or missing draws. Verify snapshots do not alias live state. No runtime replay serialization. |
| Local multiplayer and input independence | For [ADR-003](decisions/ADR-003-input-and-multiplayer.md), verify all four human-capable slots with simultaneous and mixed keyboard/gamepad commands at the M3 adapter boundary. The same mapped commands yield the same trace; device IDs, disconnects and UI changes cannot reassign simulation identities. In M4–M5 verify stable ship/projectile slots through reset/reuse and AI's original sequential observation and next-step turn order. Check for stuck commands on device/focus loss separately. |
| Display independence | Inject identical tick commands and RNG through the actual Godot adapter across Modern/Classic, render frame caps, live resize, windowed/fullscreen and quality changes. Compare per-tick state, events and outcome without recreating the round. Check Full HD, QHD, 4K, ultrawide, 720p and Deck 800p; independently verify layout, clip, pivots, HUD and pointer mapping. |
| Numeric regression | Assert identities, tick counts, integer AABBs, branch outcomes, RNG draws, event order and scores exactly. Start short numeric fixtures at 0.001 logical units or degrees absolute (heading distance modulo 360). Use 0.01 only at named longer checkpoints with measured accumulated drift; justify exceptions per fixture. Test exact and just-inside/outside boundaries separately. Tolerance cannot excuse a different hit, wrap, or transition. Do not assume cross-platform bitwise determinism. |
| Legacy behaviour and changes | Keep source-derived characterization, measured legacy observations and approved 60 Hz regression baselines distinct. Compare legacy trajectories at equivalent simulated times and at event boundaries, not at equal tick counts. Record any intentional change with its source reference, prior/proposed outcome, reason, approval and fixture in or alongside the [legacy behaviour register](legacy-behavior-register.md). A passing candidate test is not approval. |

Use the [gameplay fixtures](gameplay-specification.md#xunit-characterization-fixtures) and [timing precision notes](simulation-timing.md#precision-and-regression) rather than rederiving gameplay formulas in tests.

## M5 AI validation

The solution build passed with zero warnings/errors and **127 xUnit cases** (all 92 retained plus 35 AI cases). AI fixtures cover ordered observations, next-step turns, launch and respawn, target/aim/rally boundaries, deadline and draw ordering, all rosters, and seeded replays. The Python artwork suite, Godot startup, flight, effects, and audio/haptics assertions passed. The audio fixture verifies AI cues without AI vibration and a human controller pulse when an AI hits its ship. Both intentional missing/invalid fixture warnings remain expected. An intermittent Godot object-leak warning appeared on synthetic audio-smoke shutdown but did not recur in seven final standalone reruns. No original audio was used in automated testing.

Run the debug AI smoke (six AI, 1,200 ticks per preset; seed defaults to `1`):

```sh
godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --ai-smoke
godot --headless --max-fps 30 --path src/BlasterDuelRemastered.Godot res://main.tscn -- --ai-smoke --no-audio --no-vibration --no-enhanced-effects --no-screen-shake
```

Each compares per-step Core state, AI observations and ordered events with standalone Core, and checks delivery to visual effects. The two headless runs and a rendered Linux OpenGL run with the external HD fleet, debug AI HUD and temporary silent PCM matched **within each geometry**, while toggling Modern/Classic and layout sizes. The no-AI flight and combat smokes pin the old roster; both current [four-hit combat hashes](#m45c-combat-effects-validation) matched exactly at default and capped 30 FPS.

| Geometry | 1,200-tick Godot AI SHA-256 | 36,000-tick six-AI Core replay: fires / impacts / destructions |
|---|---|---|
| 36 × 27 | `BAE4D874C8E45795944B986F437FAA20DE764955B26D9F14910DEB80CE46E18F` | 6,823 / 523 / 705 |
| 60 × 45 | `A70BB84266FF380E39A17F9F2CC532F28524639F6DA854A059D0AF3CB5AE3CC2` | 6,207 / 1,114 / 1,047 |

Both ten-minute simulated battles and two 2,400-tick mixed-roster fixtures replayed exactly for the same seeds and commands. This establishes repeatability in the tested environment, not cross-platform bitwise equality or parity with the original RNG.

**M5 acceptance:** The developer's manual gameplay testing passed. The acceptance recheck passed all **127 xUnit cases**, including the original 92 regression cases and the deterministic AI replay cases. The previously validated Godot replay results above remain the baseline. Advanced AI, difficulty levels, predictive aiming, projectile evasion and tactical improvements are deferred to M8.

## M6 league validation

The build passed with zero warnings/errors. All **139 xUnit cases** passed (127 retained and 12 new), as did the Python artwork suite and Godot startup, flight, combat, effects, audio/haptics, and AI checks. The continuous-mode combat and AI traces matched all four accepted hashes at default and capped 30 FPS.

```sh
godot --headless --path src/BlasterDuelRemastered.Godot res://main.tscn -- --league-smoke
godot --headless --max-fps 30 --path src/BlasterDuelRemastered.Godot res://main.tscn -- --league-smoke --no-audio --no-vibration --no-enhanced-effects --no-screen-shake
```

The league smoke uses six AI ships, a five-point round target and a two-point league target. It compares tick state, ordered events and results against standalone Core in both geometry presets while toggling Modern and Classic. It covers active restart, ignored end-phase restart, next round, new league, duplicate progression requests and synthetic keyboard/controller confirm edges. It also checks that the live scoreboard stays visible through flyout, the dedicated screen shows standings and the correct action at completion, and the live scoreboard returns when play resumes.

With two-hit league damage, all 140 xUnit cases passed. The fixed 30 FPS league smoke completed nine rounds over 8,179 callbacks, ending the 36 × 27 league after six rounds and the 60 × 45 league after three. Continuous combat and AI hashes stayed unchanged. Effects and audio smokes verify maximum flames and smoke after the first surviving league hit, shooter audio without firing vibration, victim-only hit vibration and stronger destruction vibration.

**Developer acceptance (2026-12-03):** M6 is accepted as the current baseline and may be revisited later. Physical controller vibration testing remains deferred.

## M7 menu flow validation

```sh
godot --headless --path src/BlasterDuelRemastered.Godot -- --menu-flow-smoke
godot --headless --fixed-fps 30 --max-fps 30 --path src/BlasterDuelRemastered.Godot -- --menu-flow-smoke
```

The fixture isolates preferences in a temporary `user://` file. It checks display confirmation and timeout, restore defaults, CLI precedence, schema fallback, separate human selections and readiness, simulated disconnect, held input, missing fleet fallback, and leaving and starting another session. It compares spectator state after pause and confirmed restart against a standalone `MatchSession` and checks league points are awarded once. The deliberately malformed settings fixture produces a ConfigFile parse error before falling back to defaults. Use the existing M1–M6 smokes for direct-game replay, effects and audio parity.

Manual acceptance still covers real controller focus and vibration, authored fleet previews and audio on authorised local assets, window rollback on a real display, and readability on desktop, TV and Steam Deck across supported aspect ratios.
