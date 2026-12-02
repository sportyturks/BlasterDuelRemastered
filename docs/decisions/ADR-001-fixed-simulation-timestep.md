# ADR-001: Fixed 60 Hz gameplay simulation

**Status:** Accepted by the developer  
**Date:** 2026-12-02

## Context

The original game requests a 15 ms Win32 timer (nominally about 66.67 Hz), advances gameplay once per delivered timer message, and renders from the idle branch when a draw is pending. The legacy source neither integrates elapsed time nor guarantees that every requested interval produces an update. The requested interval is a starting point for parity analysis, not a measured runtime baseline. (`.legacy-reference/Assignment4/UC/UC_main.cpp:131-136,209-234,345-348`; [Phase 1A inventory](../legacy-inventory.md).)

Running unchanged per-tick constants at 60 Hz would slow constant-rate motion and lengthen delays. Copying the Win32 scheduler would preserve platform-specific behaviour without establishing a reproducible baseline. A variable timestep or render-driven simulation would make gameplay dependent on frame delivery.

## Decision

- Use a fixed gameplay step of `1/60` second. **Core** owns the simulation and can advance it from explicit tick inputs without Godot, wall-clock reads, or rendering.
- **Godot** schedules Core steps from its 60 Hz physics processing (`_PhysicsProcess`), not its render loop. Rendering reads simulation state independently; any presentation interpolation must not feed back into gameplay.
- Preserve original gameplay speed and behaviour wherever practical. Convert each timing rule according to what it represents, not by applying a universal multiplier. Preserve numerical semantics and update ordering where they affect player-visible outcomes.
- Support determinism where practical: for a given initial state, seed, and tick-input sequence, expect reproducible outcomes in the supported test environment. This is not a promise of bit-for-bit parity across platforms or with the legacy executable.

## Phase 1B and 1C timing analysis

Phase 1B identifies the clocks, their consumers, and the ordering constraints. Phase 1C should turn these findings into per-rule conversion proposals, parity criteria, and explicit deviations. The examples below use the nominal legacy interval and are **analysis baselines, not approved gameplay constants**. Legacy references in this table are relative to `.legacy-reference/Assignment4/`.

| Area | Conversion to investigate |
|---|---|
| Movement and projectiles | Convert constant rates to units per second first. For example, 6 degrees per legacy tick gives 400 degrees/s, and 15 units per legacy projectile tick gives 1,000 units/s. The corresponding 60 Hz steps are about 6.667 degrees and 16.667 units. Compare curved paths, wrapping, boundary crossings, and hits; matching straight-line speed alone is insufficient. (`888888.cpp:650-656,732-751`; `Rebel_Ship.cpp:176-212`; `weapon.cpp:41-67`.) |
| Launch acceleration | `(speed + 0.02) * 1.03` is a recurrence, not a constant acceleration. Derive a candidate that preserves elapsed-time growth, then compare launch delay, trajectory, and the tick on which the ship becomes active. Include the startup branch and speed threshold; scaling only `0.02` does not preserve the curve. (`Rebel_Ship.cpp:75-114`.) |
| Cooldowns and projectile reuse | Track when `m_rate` resets and increments and when the next slot is eligible. Convert the intended delay with an explicit tick-quantization policy, but retain the preceding-slot gate, held-fire ordering, and the distinction between cooldown and slot availability. (`Rebel_Ship.cpp:128-170,195-213`; `weapon.cpp:31-46`.) |
| Animation and effects | Separate tick-driven gameplay presentation from render cadence. Audit ship banking, the launch shield overlay, explosion frames, particle lifetimes, and UI cues. `exhaust.bmp` is loaded but its draw call is commented out. Modulo gates can bunch at counter rollover; particle age advances inside the particle loop, so its configured lifetime is not a count of game ticks. (`888888.cpp:19-20,499-504,714-785`; `particles.cpp:89-117`; `UC_A2_states.cpp:49-64,966-973`.) |
| AI and randomness | Distinguish per-update steering, target-duration checks, and random firing. The `% 15` duration gate runs at counter values 15, 30, and 0 after rollover, not on a uniform 15-tick interval. For an independent, continuously eligible probability `p`, `1 - (1 - p)^((1/60)/0.015)` preserves the nominal probability of at least one event over equal time; it does not preserve shot order or exact RNG sequences. The legacy fallback `rand() % 15 == 0` is conditional, and AI, stars, and particles share a random stream. Document eligibility, draw order, and any intentional stream changes. (`888888.cpp:567-627,714-727`; `EnemyAI.cpp:53-55,85-139`; `particles.cpp:61-86,126-129`.) |
| Match and screen timers | Convert count-based waits from the point they actually start. The `endCount >= 100` gate suggests a nominal 1.5-second delay (90 steps at 60 Hz), but branch order and the subsequent condition that all ships cross `x >= 1024` also determine the transition. Preserve score-dependent flyout speed, including legacy integer division semantics, and distinguish gameplay help from the host tick counter. Track intro and other UI timings separately from match rules. (`888888.cpp:631-649,714-729,791-815,965-992`; `UC_A2_states.cpp:49-64`.) |
| Precision, collision, and update order | Characterize float accumulation and integer bounds, inclusive AABB overlap, human input before collisions, AI decisions after collisions, and movement/bounds refresh after the collision pass. Larger per-step displacement at 60 Hz can change collision results even at matched wall-clock speed. Compare traces before choosing precision or changing collision algorithms. (`888888.cpp:226-353,593-709,714-944`; `Rebel_Ship.cpp:176-212`; `weapon.cpp:54-67`.) |

## Consequences and verification criteria

The remaster intentionally differs from the legacy scheduler. Durations that fall between 60 Hz steps need a documented rounding or scheduling rule, and exact per-tick legacy trajectories are not guaranteed. Compare controlled traces at equivalent simulated times for position, launch and firing thresholds, AI decisions, collision outcomes, and match transitions. Verify that changing render cadence does not change the result of the same tick input sequence or the gameplay step rate under normal load.

This ADR approves the clock and its architectural boundary only. It does not approve particular conversion constants, implementation of gameplay, or changes to the legacy snapshot.
