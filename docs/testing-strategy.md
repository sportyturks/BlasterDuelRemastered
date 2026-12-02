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
