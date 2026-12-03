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
| Ship and projectile geometry presets | **M3 default and M4 combat geometry approved.** F4 restarts with the other preset, independently of presentation mode. The 60% preset uses a 36 × 27 hull and 20 × 10 projectile with a visible 8 × 8 contact core. The 100% preset preserves original hull and projectile bounds. See [geometry](combat-design.md#coordinates-and-geometry). |
| Projectile balance | M6 league play deals 50 damage instead of the original 60: the first hit starts maximum smoke and flames with enhanced effects enabled, and the second destroys a full-health ship. Continuous compatibility mode retains the previously approved 25 damage and graduated effects. Ship contact, crashes and collision geometry are unchanged. |
| Projectile bounds, occupancy, and ground retirement | **Approved for M4, both presets.** Initialize or refresh bounds on accepted fire, derive occupancy from actual slots, and retire idempotently. Strict `y > 690` now applies once after ordered collisions and before movement, independent of targets and owner state. This changes same-tick and ground-edge outcomes relative to the defect-prone source path. |
| Manual and automatic held fire | **Approved for M4.** A separate active-flight press arms manual held repeat until reset. Automatic mode allows repeat on the first already-active tick without an interlock. Preserve the 300 ms secondary-slot gate as 18 successful movements, not a global cooldown. |
| M5 AI timing and randomness | **Approved for M5.** Map duration gates and nominal 15 ms fallback trials onto the 60 Hz step. Coalesced trials consume all eligible draws in order but yield at most one fire request. Share one v1 seeded SplitMix64 stream across AI slots; omit legacy cosmetic draws. Preserve modulo sites and short circuits, not the C RNG sequence. F5/F4/F6 restarts reuse the configured seed. |
| Read-only rendering | Commit selection outside rendering and supply explicit input to Core. Approved: remove render-time gameplay mutation. Not yet approved: change which pilot selections are accepted on a particular user action. |
| Separate session and round | Core owns round outcome and league awards. Award each eligible pilot exactly once per completed round; result screens report, never award. |
| M6 league progression | **Approved for M6.** Preserve the deciding collision pass, latched league route, last qualifying shooter as flyout winner, and final-score qualification for awards. Distinguish the flyout winner from the league champion; if the league route was latched but no pilot reached the final league target, report a league ending without a champion. Use the approved 90-step wait and ordered flyout. New rounds use `base seed + round number - 1` modulo 2³²; active-round restarts reuse the seed and never award points. |
| Simple ownership and deterministic fixtures | Do not port leaks or uninitialized data. Use explicit lifetimes, deterministic inputs and controlled random streams. No ECS, dependency injection container, unnecessary multithreading, or native C++ extensions. |

The developer accepted the current M5 AI policy after manual gameplay testing. Keep its targeting, steering, cadence and randomness as the baseline. Advanced AI, difficulty levels, predictive aiming, projectile evasion and tactical improvements are deferred to M8; this deferral does not approve any particular change.

## 3. Undefined behaviour and implementation defects

| Finding | Required handling or candidate correction |
|---|---|
| First-use projectile bounds can be uninitialized. Firing/reset does not rebuild the AABB; reused slots can carry stale bounds. (`sprite.cpp:8–19`; `weapon.cpp:31–67`; `888888.cpp:844–849`.) | Never read uninitialized values. A defined invalid-box state until first movement is a candidate for first use. Treat **deterministic stale reuse** separately: refreshing reused bounds on firing would change some hit results and needs approval. |
| AI aim can divide by zero on axes, and coincident positions can lead to a non-finite result reaching integer conversion. (`EnemyAI.cpp:212–280`.) | **Approved for M5:** At coincidence retain the previous aim, or the initial `−1` sentinel. Preserve defined axis/quadrant behaviour; no `atan2` substitution. |
| Legacy selection writes gameplay records from rendering; result screens award league points on entry. (`UC_A2_states.cpp:481–532,559–760,1503–1515,1682–1694`.) | Remove those side effects under the approved architecture. Characterize selection timing separately; put league award into exactly-once Core finalization. |
| Application, GUI, projectile, AI, particle and texture ownership defects; early graphics failure can run cleanup before the app object exists. | Do not port these defects. See [Phase 1B ownership findings](legacy-architecture.md#ownership-and-shared-state). |

## 4. Gameplay-visible changes requiring approval

M4 combat corrections are recorded in [approved modernizations](#2-approved-modernizations). Other pending changes remain separate.

Document a reference fixture and compare outcomes before adopting any of these corrections. None of the proposals below overrides the approved initial collision and update order.

| Legacy observation | Proposed change to evaluate, not approved |
|---|---|
| A winning hit does not end the collision pass; later kills and penalties can disagree with the banner or final standings. (`888888.cpp:791–815,872–944`; `UC_A2_states.cpp:1503–1515,1682–1694`.) | M6 retains this ordering. Early termination or a different outcome rule still requires characterization and approval. |
| Rapid selection, backtracking and Space can produce different legacy records depending on a draw; Space has no global all-ready guard. (`UC_A2_states.cpp:481–532,559–760,966–1046,1320–1396`.) | Commit on an explicit input/update boundary as approved. Do not add a ready requirement or pick new cancellation semantics without approval. |
| 60 Hz sampling, deadline mapping and shared random draws can alter observable combat. | M5's specific cadence, trial mapping and RNG separation are approved above. Other changes to cadence, aim/collision algorithms or the scoring-relevant explosion lifetime still require characterization and approval. |

## 5. Remaining runtime validation

| Question | Evidence needed |
|---|---|
| How closely does nominal legacy timing match the running game? | Timestamp delivered updates, draws, key repeat, help/resume and focus changes. Separate scheduler observations from replayable rule traces. |
| What changes at 60 Hz even with matched nominal rates? | Compare equal-time launch positions and activation, curved flight, boundary and AABB crossings, weapon availability, explosion-gated crash scoring and winner flyout. |
| How much does shared RNG drive combat divergence? | Capture seeded draw order and eligibility across AI, stars, particle creation, fallback shots and accepted shots before deciding whether to split streams. Exact legacy C RNG parity has not been demonstrated. |
| Which input and same-tick edge cases were visible? | Exercise rapid join/back/start, verify whether the `boolReady` mouse route is reachable, and record reused bounds, ground-slot retirement, same-tick scoring and tie displays. Do not treat arbitrary first-use memory contents or non-finite angle conversions as reference outcomes. |
