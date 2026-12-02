# Legacy behaviour register

Phase 1C separates source-confirmed behaviour from approved remaster decisions and changes still needing approval. This is a static assessment; source-confirmed does not mean runtime-verified. Source paths are relative to `.legacy-reference/Assignment4/`. See the [gameplay specification](gameplay-specification.md), [timing register](simulation-timing.md), and [ADR-001](decisions/ADR-001-fixed-simulation-timestep.md).

## 1. Confirmed original gameplay behaviour to preserve

| Behaviour | Evidence |
|---|---|
| Six pilot slots, at most four human, and one shared flight/combat model across seven ship choices. Preserve coded controls, left-turn priority, launch/respawn, wrapping and crash boundaries. | `888888.cpp:34–169,226–353,650–755`; `Rebel_Ship.cpp:75–114` |
| Two projectile slots, predecessor age gate, spatial expiry, damage of 60, and inclusive integer AABB collision. Preserve human input before collisions, collision order, and sequential AI observations before changing algorithms. | `Rebel_Ship.cpp:117–218`; `weapon.cpp:31–67`; `888888.cpp:593–709,714–944` |
| AI chases or rallies using the source's target and steering rules. Fallback fire and target choice have different draw conditions; retain shared RNG ordering as a characterization baseline. | `EnemyAI.cpp:75–280`; `888888.cpp:567–627`; `particles.cpp:61–86` |
| Default scoring, score floors, league qualification, slot-order ties, slow movement after victory and flyout completion. Explosion busy state gates certain crash penalties and is gameplay state, not just a visual. | `UC/UC_main.cpp:44–48`; `888888.cpp:631–681,760–815,872–892,965–992`; `UC_A2_states.cpp:1503–1515,1591–1606,1682–1694` |

## 2. Approved modernizations

| Decision | Boundary |
|---|---|
| Fixed 60 Hz, independent of rendering | Godot schedules steps in physics processing; Core remains engine-independent. Linear speed and rotation conversions are approved. No second gameplay frequency solely for cosmetics. |
| Nonlinear launch conversion | **Approved at M2 review.** Retain the current recurrence, overshoot, clamp on the update after crossing, and activation timing and displacement. Compared with the nominal 15 ms reference, fresh launch activates 15 ms later, respawn activates 13.333 ms later, and both travel about 5.817 logical units farther before activation. See the [M2 launch comparison](simulation-timing.md#m2-launch-comparison). |
| Optional manual launch | **Retained in the accepted M3 baseline.** Human ships wait at spawn on start and crash, start on a fresh fire press, and require a new active-flight press for an eventual weapon request. The accepted 60 Hz acceleration is unchanged and automatic launch remains available. |
| Ship geometry preset | **Remastered default selected at final M3 review.** The 60% preset applies to visuals and stored ship bounds independently of presentation mode. F4 retains the original geometry option via round restart. This selection does not approve M4 projectile geometry. |
| Read-only rendering | Commit selection outside rendering and supply explicit input to Core. Approved: remove render-time gameplay mutation. Not yet approved: change which pilot selections are accepted on a particular user action. |
| Separate session and round | Core owns round outcome and league awards. Award each eligible pilot exactly once per completed round; result screens report, never award. |
| Simple ownership and deterministic fixtures | Do not port leaks or uninitialized data. Use explicit lifetimes, deterministic inputs and controlled random streams. No ECS, dependency injection container, unnecessary multithreading, or native C++ extensions. |

## 3. Undefined behaviour and implementation defects

| Finding | Required handling or candidate correction |
|---|---|
| First-use projectile bounds can be uninitialized. Firing/reset does not rebuild the AABB; reused slots can carry stale bounds. (`sprite.cpp:8–19`; `weapon.cpp:31–67`; `888888.cpp:844–849`.) | Never read uninitialized values. A defined invalid-box state until first movement is a candidate for first use. Treat **deterministic stale reuse** separately: refreshing reused bounds on firing would change some hit results and needs approval. |
| AI aim can divide by zero on axes, and coincident positions can lead to a non-finite result reaching integer conversion. (`EnemyAI.cpp:212–280`.) | Do not reproduce an undefined float-to-integer conversion. A finite guard retaining the last valid aim at coincident positions is a candidate; preserve defined axis/quadrant behaviour in tests rather than silently switching to `atan2`. |
| Legacy selection writes gameplay records from rendering; result screens award league points on entry. (`UC_A2_states.cpp:481–532,559–760,1503–1515,1682–1694`.) | Remove those side effects under the approved architecture. Characterize selection timing separately; put league award into exactly-once Core finalization. |
| Application, GUI, projectile, AI, particle and texture ownership defects; early graphics failure can run cleanup before the app object exists. | Do not port these defects. See [Phase 1B ownership findings](legacy-architecture.md#ownership-and-shared-state). |

## 4. Gameplay-visible changes requiring approval

The [M4 combat proposal](combat-design.md#decisions-and-regression-gates) specifies compact projectile geometry and characterization fixtures, not approved rule changes. Also resolve whether automatic-launch human mode restores legacy held-fire repeat after a fresh active press; manual launch continues to require a new press after activation.

Document a reference fixture and compare outcomes before adopting any of these corrections. None of the proposals below overrides the approved initial collision and update order.

| Legacy observation | Proposed change to evaluate, not approved |
|---|---|
| Reused projectile bounds can be stale. Ground handling can reset unfired slots or decrement `bulletCheck` repeatedly, so the counter need not match slot occupancy. (`Rebel_Ship.cpp:75–91,197–213`; `weapon.cpp:31–46`; `888888.cpp:844–908`.) | Compare stale bounds versus refresh-on-fire, and review exactly-once retirement and deriving occupancy from slots separately. Preserve shots surviving owner death as part of the initial M4 baseline. |
| A winning hit does not end the collision pass; later kills and penalties can disagree with the banner or final standings. (`888888.cpp:791–815,872–944`; `UC_A2_states.cpp:1503–1515,1682–1694`.) | Characterize who qualifies, who is displayed, and which route wins before considering early termination or a different outcome rule. Exactly-once awards alone do not authorize a new winner rule. |
| Rapid selection, backtracking and Space can produce different legacy records depending on a draw; Space has no global all-ready guard. (`UC_A2_states.cpp:481–532,559–760,966–1046,1320–1396`.) | Commit on an explicit input/update boundary as approved. Do not add a ready requirement or pick new cancellation semantics without approval. |
| 60 Hz sampling, deadline mapping and shared random draws can alter observable combat. | Compare clocked traces before adopting non-approved cooldown or AI deadline changes, splitting RNG streams, replacing aim/collision algorithms, or changing the lifetime of the scoring-relevant explosion state. |

## 5. Remaining runtime validation

| Question | Evidence needed |
|---|---|
| How closely does nominal legacy timing match the running game? | Timestamp delivered updates, draws, key repeat, help/resume and focus changes. Separate scheduler observations from replayable rule traces. |
| What changes at 60 Hz even with matched nominal rates? | Compare equal-time launch positions and activation, curved flight, boundary and AABB crossings, weapon availability, explosion-gated crash scoring and winner flyout. |
| How much does shared RNG drive combat divergence? | Capture seeded draw order and eligibility across AI, stars, particle creation, fallback shots and accepted shots before deciding whether to split streams. Exact legacy C RNG parity has not been demonstrated. |
| Which input and same-tick edge cases were visible? | Exercise rapid join/back/start, verify whether the `boolReady` mouse route is reachable, and record reused bounds, ground-slot retirement, same-tick scoring and tie displays. Do not treat arbitrary first-use memory contents or non-finite angle conversions as reference outcomes. |
