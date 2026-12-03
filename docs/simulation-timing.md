# Simulation timing: Phase 1C

## Decision and measurement baseline

[ADR-001](decisions/ADR-001-fixed-simulation-timestep.md) sets **one 60 Hz gameplay simulation** (`ΔR = 1/60 s`). Godot physics processing schedules engine-independent Core steps. Rendering can read or interpolate presentation state without mutating Core or affecting step frequency. Keep the original collision algorithm and update order initially.

The original requested `ΔL = 0.015 s` per Win32 timer update. All legacy durations and rates below are nominal; actual delivery and frame cadence are unmeasured. Use `r = ΔR / ΔL = 10/9` to convert a constant velocity expressed per legacy update, not as a universal multiplier. (`UC/UC_main.cpp:131–136,209–234,345–348`; references below are relative to `.legacy-reference/Assignment4/`.)

**Approved:** fixed 60 Hz, nominal linear speed and rotation conversions, rendering independence, and the nonlinear launch conversion accepted at M2 review. Other deadline, visual, and random-trial mappings below are proposals, not blanket approval for gameplay changes. For minimum waits, propose the first step at or after the deadline, `ceil(N × ΔL / ΔR) = ceil(9N/10)`. For repeated events map absolute deadlines from a phase origin rather than rounding each interval in isolation. Keep predicate placement and ordering; a deadline reached during movement does not authorize an earlier action before movement.

## Movement and fire

| Rule and source | Nominal legacy model | 60 Hz conversion and regression target |
|---|---|---|
| Rotation (`888888.cpp:732–755`) | 6°/update = **400°/s**; turn before moving. | **Approved:** `±20/3°` per update, preserving left priority. Assert 400° after 60 held steps within float tolerance. Check curved paths separately: equal-time headings do not guarantee identical paths or AI integer-angle decisions. |
| Linear displacement (`Rebel_Ship.cpp:176–212`; `weapon.cpp:41–67`; `888888.cpp:650–679,972–992`) | Ship cruise **6** units/update = **400 units/s**; projectile **15** = **1,000 units/s**; end slowdown **0.5** = **33⅓ units/s**. Flyout rate computes an integer score quotient first. | **Approved:** **20/3**, **50/3**, and **5/9** units/step respectively, or equivalent per-second rates times `ΔR`. Compute the legacy flyout quotient before converting. Scale no coordinate threshold or box. Compare equal-time straight travel and characterize wrap, crash, and hit differences around boundaries. |
| Nonlinear launch (`Rebel_Ship.cpp:75–114,176–195`) | In units per legacy update, `v′ = a v + b`, `a = 1.03`, `b = 0.0206`. From zero the 77th growth update gives about **6.000039**, crossing 6 after nominal **1.155 s of growth**. A fresh launch has a separate zero-speed update; activation/clamp occurs on the update after crossing. | **Approved at M2:** `aR = a^r ≈ 1.0333884`, `bR = b(aR−1)/(a−1) ≈ 0.0229267`. Keep `v` in legacy speed units for the recurrence and multiply only its contribution to displacement by `r`; keep its threshold at 6. Growth step **70** crosses at about **6.15555**, followed by activation/clamp on the next update. Fresh startup uses one 60 Hz step; respawn normally skips it. Preserve the implemented overshoot, clamp ordering, activation timing, and launch displacement as regression expectations. |
| Cooldown and lifetime (`weapon.h:21`; `weapon.cpp:31–67`; `Rebel_Ship.cpp:128–170,197–213`; `888888.cpp:844–908`) | Slot 1 threshold: **20 successful projectile moves = 300 ms**. An idle predecessor bypasses the gate. There is no slot 0 global cooldown, and expiry is spatial. | Propose **18 successful moves**, preserving reset, increment, and gate ordering. Test 17/18 eligibility, bypass and held fire; do not age an unmoved or reset shot. The larger displacement can change expiry by a step or skip overlap. Test collision before ordinary retirement after an edge crossing. |

## AI, animation, and match clocks

| Rule and source | Nominal legacy model | 60 Hz proposal and regression target |
|---|---|---|
| AI cadence (`888888.cpp:593–627,714–727`; `EnemyAI.cpp:85–139,212–280`) | Steering once per active update. Counter cycle **1..30,0** is 31 updates (**465 ms**). `%15` gates fall at ticks **15, 30, 31, 46, 61, 62…**, with gaps of 225, 15, and 225 ms across the cycle. `30` decrements precede the check that sees zero and requests refresh. | Steer once per 60 Hz step with original sequential observations and next-step turn flags. Map gate deadlines to steps **14, 27, 28, 42, 55, 56…**; do not replace them with a uniform 225 ms timer. If deadlines coalesce, process due counter events in order without replaying physics. Legacy help increments the counter but skips gates and resets to zero on resume when `>30`; do not replay gates missed during help. Test phase, expiry on the check after zero, and launch/help transitions. |
| Bank, launch shield, explosion and particle frames (`888888.cpp:19–20,499–504,732–785`) | Bank moves one frame toward 0/16 or back to 8 at `%4`; `shield.bmp` is visible while launching at even counter values. `exhaust.bmp` loads, but its draw call is commented out. Explosion and the two explosion particle emitters use `%2` and/or `%4` gates. Ordinary gaps **30/60 ms** shorten at rollover to **15/45 ms** respectively. Explosion starts at frame 0, reaches 23, and clears on the **24th** eligible gate. | Map gates from the same 465 ms phase. First `%4` deadlines land on **4, 8, 11, 15…**, `%2` on **2, 4, 6, 8, 9…**. Shield visibility reads launch state and counter parity; it does not advance either. Keep the explosion's scoring-relevant busy state in Core; rendering reads it. Test frame endpoints, rollover, effect creation after animation, and crash penalty while busy versus after clear. |
| Particles and stars (`particles.cpp:61–117,126–139`; `888888.cpp:567–584,658–676,847–904`) | Stars move by **1–5 units/update**; particle spawn velocity is an integer draw `1..speed−1` (1–5 for `speed=6`, always 1 for `speed=2`). Each moving particle uses one age unit and scales size by `1−age/lifeSpan`; width `<2` sets age to the lifespan. Budgets **200, 500, 1000, 5000, 10000** count work, not milliseconds. | Scale constant cosmetic displacement by `r` if advanced per 60 Hz tick. Characterize legacy shrink/hide timing by emitter density and age order; use elapsed presentation age or event deadlines on the existing update path as needed. Do **not** create a second gameplay simulation frequency or replay physics for cosmetics. Keep RNG draws at the originating gameplay phase until characterized. Test an emitter of ten particles consuming ten age units in its first full legacy pass, and compare hide and shrink traces. Do not equate cosmetic particle lifetime with the scoring-relevant explosion gate. |
| Intro and UI (`UC_A2_states.cpp:49–64,966–973`; `UC/UC_gui.cpp:333`) | Intro thresholds **60/120/180** ticks = **0.9/1.8/2.7 s**. Selection blink toggles every **20** ticks = 300 ms. Cursor uses `%10 < 5` = 150 ms cycle, nominally 75 ms on. | Use presentation deadlines independent of rendered frame count. A 60 Hz timebase gives intro steps **54/108/162**, blink every **18**, and a 9-step cursor cycle with step-quantized phases around 75 ms. Test transition times under different draw rates. |
| Round end and flyout (`888888.cpp:631–649,791–815,965–992`) | Increment end counter **100** times; the following update starts flyout, after a nominal **1.5 s counted wait**. All ships must reach `x >= 1024`. From `−100`, in exact arithmetic, speed 3 requires **375** moves; score 8 with default target gives speed 12 and needs **94**. | Propose **90 counted updates**, then start flyout at the equivalent branch point with its immediate first move. Converted speeds give **338** and **85** moves respectively, including that first move. Crossing need not coincide with transition because checks are pre-move and slot-ordered. Test wait boundaries, pause/resume, the last slot's crossing, and exactly-once finalization. |
| Random events (`888888.cpp:567–627`; `EnemyAI.cpp:97–139`; `particles.cpp:61–86`) | Fallback fire is a conditional modulo trial, nominally `1/15` per eligible draw; true `shoot` skips it. The X gate runs after the draw. Targeting selects a chase attempt for two of three residues per **retarget**, not per tick. Modulo draws need not be exactly uniform. | For independent, continuously eligible trials, `pR = 1−(1−pL)^r ≈ 0.073794` for `pL=1/15` preserves the probability of at least one event over equal nominal time, not exact counts or RNG order. Compare with nominal 15 ms-equivalent **trial deadlines within the existing scheduler**, without adding a simulation frequency. Do not rescale retarget choice probabilities. Script shared draw sites, ordering and short circuits before deciding on a firing conversion or separate RNG streams; evaluate event rates separately from replay. |

## Precision and regression

**M6 implementation:** After the deciding collision pass, movement-only updates begin immediately. Count 90 subsequent slowdown updates; the 91st performs ordinary drift first, then the flyout reset and its first move. Projectiles get both coordinate advances on this entry step, as in the source, with no second collision pass, AI decision or clock. Poll for all six `x >= 1024` before each slot moves on later flyout updates; finish that update before publishing results.

**M5 implementation:** The AI cadence mapping above is approved. A 279-step phase contains 310 nominal fallback deadlines and 30 duration gates, including the consecutive legacy gates at counter 30 and 0. Check rally arrival, then due duration gates, then decide once per active AI ship in slot order after collisions and before its movement. True `shoot` skips all fallback trials; otherwise make each due draw before applying the existing fire gates, even when a first draw succeeds. Coalesced successes yield one fire request using the current 60 Hz state. The probability-rescaling alternative was not adopted. M5 does not implement gameplay help. See the [behaviour register](legacy-behavior-register.md#2-approved-modernizations) for the approved gameplay-only RNG.

Keep the legacy radians constant, float operation order where practical, truncation toward zero, inclusive integer AABBs and sequential AI observations as initial reference semantics. Different 60 Hz sample positions can alter crossings, overlaps, and aim thresholds even with exact average speed. Compare traces at equivalent elapsed times and at event boundaries, not at equal tick counts. Do not adopt swept collision, extra combat substeps, `atan2`, or Godot physics as silent parity fixes.

Use separate xUnit categories for source characterization and 60 Hz conversions. Replay deterministic inputs with controlled random streams and compare state and outcome under different read/render cadences. Verify rates, deadlines, float tolerances, rounding and any approved deviations. Record differences in the [behaviour register](legacy-behavior-register.md); real Win32 timing and exact legacy RNG parity remain unverified.

## M2 launch comparison

`LegacyLaunchReference` models the requested 15 ms interval with the source recurrence and float storage. It is not a recorded legacy execution. `FlightTests` compares growth at equal nominal growth times (10 legacy steps vs. 9 steps at 60 Hz per 150 ms), and models respawn by letting the flight code perform a boundary crash. The crash tick counts as the first respawn update.

| Metric | Nominal legacy | Approved M2 60 Hz conversion | 60 Hz minus legacy |
|---|---:|---:|---:|
| Fresh activation | Tick 79, 1.185 s | Tick 72, 1.200 s | +15.000 ms (+1.266%) |
| Respawn activation | Tick 78, 1.170 s | Tick 71, 1.183333 s | +13.333 ms (+1.140%) |
| First growth speed (legacy units) | 0.020600 | 0.022927 | +0.002327 (+11.295%); unequal step durations |
| Peak speed immediately before clamping (legacy units) | 6.000039 | 6.155549 | +0.155510 (+2.592%) |
| Distance to activation (both cases) | 159.128113 | 164.945190 | +5.817078 (+3.656%) |
| Slot 0 anchor at activation | (69.999390, 590.871887) | (69.999367, 585.054810) | (−0.000023, −5.817078) |

Both use threshold 6 and clamp on the update **after** crossing. The overshoot above threshold is about 0.000039 legacy speed units versus 0.155549 at 60 Hz. The same-time growth comparison passes at the sampled checkpoints, but discrete integration and activation differ. The developer accepted these measured differences at M2 review; retain the implementation unchanged. See the [approved modernizations](legacy-behavior-register.md#2-approved-modernizations).

## M2 flight trace

Slot 0 starts at `(70, 750)`, heading `270°`. Speeds below are logical units per second; wrap and crash are separate seeded Core fixtures.

| Step | Anchor after movement | Heading | Speed / phase |
|---|---|---:|---|
| Round tick 1 | (70.00000, 750.00000) | 270° | 0, launch initialization |
| Round tick 2 | (70.00000, 749.97455) | 270° | 1.52845, launching |
| Round tick 71 | (69.99939, 591.72150) | 270° | 410.36993, still launching |
| Round tick 72 | (69.99937, 585.05481) | 270° | 400, active |
| Round tick 73, left held | (69.22539, 578.43323) | 263.33334° | 400, active |
| Wrap from `(1049, 200)` | X: 1049 → 1055.66663 → −33.33333 | 0° | 400; wraps before movement on the second step |
| Crash from `(100, 660)` | Y: 660 → 666.66669 → 749.97455 | 90° → 270° | Active on the first step; reset and first growth on the second |
