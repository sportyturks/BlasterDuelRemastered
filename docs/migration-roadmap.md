# Migration roadmap

**Status:** Approved in Phase 1E. **M1 is implemented and validated; final developer acceptance is pending. M2 has not started.**

The first playable build is **M3 local flight**. It does not depend on weapons, AI, or league completion. Follow the [target architecture](target-architecture.md), the [gameplay specification](gameplay-specification.md), and the [behaviour register](legacy-behavior-register.md). File names below are proposed.

| Milestone / prerequisite | Work and proposed files | Regression and review gate |
|---|---|---|
| **M1 — Core foundations** / authorized | Implemented immutable `ArenaRules`, fixed `SimulationTiming`, `PlayerCommand` and `TickInput`, and an inert `RoundSimulation` with `RoundSnapshot`. External commands occupy human-capable slots 0–3; the arena retains all six ship spawn positions. | Exact step count, slot order, independent flags, snapshot isolation and repeatable tick traces passed. See [M1 validation](#m1-validation). No gameplay RNG or saved replay format. |
| **M2 — Ship flight** / M1 | Core `ShipState.cs`, `ShipFlight.cs`; Tests `FlightTests.cs`. Implement spawn, launch candidate, steering, cruise, wrap and boundary reset per [flight spec](gameplay-specification.md#players-ships-and-flight) and `Rebel_Ship.cpp:75–114,176–212`. | Review a flight trace for spawn, left priority, strict wrap/crash thresholds, launch overshoot and activation. Exit when nominal rates pass and candidate deviations are recorded, not silently clamped away. |
| **M3 — Playable local flight** / M2 | Godot `RoundHost.cs`, `LocalInput.cs`, `ArenaView.cs`, and a placeholder flight/smoke scene. Provide basic keyboard and gamepad input for all four human-capable slots, including mixed local devices. Keep routing outside Core and defer advanced controller features. Add Modern/Classic layout and a restart path. AI behaviour lands in M5. | Fly, wrap, crash and restart with keyboard and pads; verify simultaneous slot input does not cross-route. Identical mapped commands must produce the same per-tick output regardless of device source, render cadence or display mode. Verify clipping and resize/fullscreen without recreating the round. |
| **M4 — Weapons and damage** / M2–M3 | Core `ProjectileState.cs`, `RoundCombat.cs`; Tests `CombatOrderTests.cs`. Add two stable weapon slots per ship, firing, expiry, inclusive AABBs, damage, respawn and explosion busy state. See [weapons and collision](gameplay-specification.md#weapons-and-collision) and `weapon.cpp:31–67`. | Land hits in a local placeholder setup. Verify both slots, order, cooldown mapping, first-use versus reused bounds, ground handling and shots persisting after owner death. Exit with ordered traces and separate approval records for changed outcomes. |
| **M5 — Six-ship combat** / M4 | Core `EnemyAi.cs`, `RandomSource.cs` as needed; Tests `AiOrderTests.cs`, `SharedRandomTests.cs`. Fill unused human-capable slots and both permanent AI slots. Reuse gameplay intent values without moving AI ahead of collisions. See [AI spec](gameplay-specification.md#enemy-ai) and `EnemyAI.cpp:63–301`. | Play against AI in a six-ship match. Verify slot identity, sequential observations, next-step turns, rollover, fallback short-circuiting and shared draw order with scripted randomness. Exit with repeatable mixed human/AI combat. |
| **M6 — Round and league** / M5 | Core `MatchSession.cs`, `RoundOutcome.cs`; Tests `RoundOutcomeTests.cs`, `LeagueTests.cs`. Implement scoring, end wait, flyout and exactly-once awards per [round and league rules](gameplay-specification.md#round-and-league). | Complete a placeholder league. Compare same-step scoring, route precedence, flyout and stable ties; repeated result reads must not award. Verify a new round identity on `Next` without resetting league standings. |
| **M7 — Complete game flow** / M6 | Godot `AppFlow.cs` and intro, menu/help, settings, pilot selection and results scenes. Preserve [legacy routes](legacy-architecture.md#game-state-transitions); commit selection outside drawing. | Exercise full flow using basic local inputs, including join/back/start, help/resume and results navigation. Exit without adding an unapproved all-ready rule or draw-dependent selection commit. |
| **M8 — Fidelity** / M7; evidence collection can start earlier | Tests `LegacyTraceTests.cs` and reference fixtures. Compare the [timing and precision expectations](simulation-timing.md#precision-and-regression) at equivalent simulated times and at event boundaries. | Review representative legacy/remaster traces where runtime evidence is available. Exit when material mismatches are resolved, approved, or explicitly marked unverified. No parity claim from static analysis alone. |
| **M9 — Remaster presentation** / M7–M8 and per-asset clearance | Godot `ShipVisual.cs`, `RoundAudio.cs`, themes and cleared `assets/`; review ships/effects, UI/backgrounds, and audio/packaging separately. Follow [asset migration](asset-migration.md) and the [rights register](asset-rights-register.md). | Check pivots, frame order, filtering, HUD, audio overlap, performance and exports on desktop/Deck. Exit when both modes pass and all shipped assets are cleared or replaced. |

## Review gates

Apply the [testing strategy](testing-strategy.md#milestone-gates) at each milestone. In particular, M3 adds a tick-counted Godot adapter smoke, mixed-device local input checks and presentation-invariance replay. Record manual acceptance and regression evidence independently for each milestone.

## Decisions and risks

| When | Review before closing the milestone |
|---|---|
| After M1 | Final developer acceptance is pending. No timing, RNG, asset, or platform-export decision was required for the inert shell. |
| M2–M3 | Compare the launch candidate's overshoot, travel and activation. Validate device routing and focus/device-loss clearing without silently adopting automatic pause. Verify clipping and avoid double-applying the window transform. |
| M4–M5 | Resolve first-use bounds, cooldown, AI cadence, finite aim fallback and shared draw order against fixtures. Do not merge defined stale bounds, ground handling or shot persistence into unrelated cleanup. |
| M6–M7 | Review end-wait conversion and same-tick winner/route distinctions. Establish explicit selection commit timing without introducing a ready gate or changing Back/Start behaviour without approval. |
| M8 | Record observed timer delivery, focus/key repeat, RNG and edge-case behaviour where a reference run is possible; separate runtime evidence from source-derived expectations. |
| M9 | Verify rights before shipping each asset; measure visual/audio fidelity and performance before locking quality settings. Neither clearance nor presentation research blocks placeholder development. |

Use the [legacy behaviour register](legacy-behavior-register.md#4-gameplay-visible-changes-requiring-approval) as the sole register of unresolved gameplay-visible changes. Network authority, transports, rollback, matchmaking, servers, runtime replay serialization and advanced controller management are outside M1–M9. Console feasibility is separate future work.

## Initial M1 task

After authorization, define the legacy arena, source-neutral slot commands, and an inert fixed-step Core shell with explicit round identity, tick number and read-only output. Add an in-memory replay fixture for step count, ordering, snapshot isolation and repeatability. Do not add gameplay, Godot configuration, networking, or dependencies.

## M1 validation

| Check | Result |
|---|---|
| `dotnet build BlasterDuelRemastered.sln` | Passed; 0 warnings, 0 errors. |
| `dotnet test BlasterDuelRemastered.sln --no-build` | 31 passed, 0 failed, 0 skipped. The in-memory replay verifies the initial snapshot and every submitted step. |
| Godot .NET headless smoke | Godot 4.7.2 initialized `res://main.tscn` and exited successfully. Scaffold startup only; no gameplay or physics-step verification. |

No architecture deviation. The M1 snapshot contains only round identity, step number and the last submitted input; richer presentation state and events are deferred until needed. For M2, the approved nominal linear and rotation conversions stand, while the nonlinear launch conversion remains a candidate: compare growth, displacement, overshoot and activation against the [timing specification](simulation-timing.md#movement-and-fire). Do not start M2 without authorization.
