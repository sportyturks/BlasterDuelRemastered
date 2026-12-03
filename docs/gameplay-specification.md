# Gameplay specification: Phase 1C

Source references are relative to `.legacy-reference/Assignment4/`. This is a static specification, not a measured run of the original executable. Slot indices are zero-based. The playfield is 1024 x 768, with positive X right and positive Y down. See [Phase 1B](legacy-architecture.md) for the application lifecycle, [simulation timing](simulation-timing.md) for the 60 Hz conversions, and the [behaviour register](legacy-behavior-register.md) for defects and proposed changes.

## Players, ships, and flight

There are always six ships. Slots 0–3 are human when selected, otherwise AI; slots 4–5 always use AI. Entering pilot selection resets selections, round points, and league points, and sets names to `LUKE`, `EWOK`, `BEN`, `EMPEROR`, `ANAKIN`, and `BOBBA`. Starting the next round from results does not re-enter selection. (`888888.cpp:34–116`; `UC_A2_states.cpp:1368–1389,1404–1414,1529–1550`.)

| Slot | Turn left | Turn right | Fire | Default AI ship |
|---:|---|---|---|---|
| 0 | Left arrow | Right arrow | Up arrow | X-wing |
| 1 | A | D | W | X-wing |
| 2 | G | J | Y | New TIE |
| 3 | P | L | M | Shuttle |
| 4 | — | — | — | TIE Bomber |
| 5 | — | — | — | A-wing |

Slot 3 really uses P for left and L for right. Held steering and fire are sampled per active update and require ship state `1`. Left wins when both turn flags are set. Q returns to the menu, F1 toggles gameplay help, and Escape quits at the host level. Help suspends normal and flyout updates; the host timer and round counter still increment. (`888888.cpp:212–353,714–755`; `UC/UC_main.cpp:131–160`.)

Selectable ship IDs 1–7 are A-wing, X-wing, Falcon, TIE, TIE Bomber, New TIE, and Shuttle. They differ in sprite and sound assets, not flight, energy, collision dimensions, damage, or projectile capacity. Projectile colours by slot are red, green, yellow, blue, purple, and yellow. (`888888.cpp:34–109,132–169`; `Rebel_Ship.cpp:8–72`; `UC_A2_states.cpp:818–838`.)

| Rule | Source-confirmed behaviour |
|---|---|
| Spawn and reset | `x = 70 + 162 × slot`: **70, 232, 394, 556, 718, 880**; `y = 750`; heading **270°**; energy **100**; state `0` (launching). New rounds start at score 0. `initPlayer()` restores position, heading, energy, bank frame 8, turn flags and speed, but does not reset score, `stateTime`, or existing projectiles. (`Rebel_Ship.h:22–24`; `Rebel_Ship.cpp:8–35,75–91`.) |
| Launch | The first launch update sets speed and `bulletCheck` to zero and advances `stateTime` from 0 to 1. Later launch updates set `speed = (speed + 0.02) × 1.03` while speed is below **6**; otherwise they enter state `1` and clamp speed to 6. The growth update can overshoot 6 before the next update clamps it. A respawn normally starts with `stateTime == 1`, skipping the initial zero-speed update. Launching ships move but cannot be hit until active. Their even-counter overlay draws `shield.bmp`; `exhaust.bmp` is loaded but its draw call is commented out. (`Rebel_Ship.cpp:75–114,176–198`; `888888.cpp:19–20,499–504,681–709,844–849,909–912`.) |
| Steering and motion | Left/right subtracts/adds **6° per legacy update**. Movement then adds `speed × (cos θ, sin θ)`, with `θ = heading × 3.14159 / 180`. Positions, heading and speed are floats. No normal-play braking, drag, manual throttle, or heading normalization. (`888888.cpp:732–755`; `Rebel_Ship.cpp:176–198`; `UC/UC_UtilsV2.cpp:616–619`.) |
| Boundaries | Before movement, `x > 1049` wraps to `−40`; `x < −50` wraps to `1024`. Equality does not wrap. Crash at `y < 0` in any ship state, or `y > 660` while active. No vertical wrap. (`888888.cpp:650–681`.) |
| Crash and health | A boundary crash always resets the ship. Its explosion, particles and death penalty are gated on the ship's explosion sprite having `m_speed < 0`. A projectile subtracts **60** energy: **100 → 40 → lethal**, then reset to 100. Ship contact kills both regardless of energy. No passive regeneration was found. (`888888.cpp:658–679,849–890,909–940`; `Rebel_Ship.cpp:75–85,117–126`.) |

### M3 prototype refinements

These are intentional additions, not legacy behavior. In manual mode, configured human slots wait at their original spawn with zero speed and accept only a fresh fire press to launch. The launch press runs the first launch step. Fresh launch retains the zero-speed step; after a crash or M4 combat death the ship waits again and uses the initialized (71-step) launch sequence on a fresh press. Steering is disabled while waiting and launching. Neither a held button nor a press on the activation tick can fire in manual mode. A fresh press on an already-active tick enables firing and normal held repeat until reset. In automatic mode held Fire can fire as soon as the ship is already active. The no-AI compatibility roster keeps slots 4–5 as passive automatic-launch ships.

The remastered prototype defaults to 36 × 27 logical units (60%); the legacy option is 60 × 45. Core selects one geometry for the whole round, independently of display settings. The ship spawn and reset anchors and the world-space rotation pivot stay fixed. For the smaller hull, the local pivot is (18, 15.6) and the unrotated visual top-left is offset (+12, +10.4) from the simulation anchor. Stored AABBs scale about the same pivot, remain axis-aligned, and truncate toward zero; the legacy preset retains the original bounds. [M4 combat geometry](combat-design.md#coordinates-and-geometry) aligns the projectile center about the same pivot.

## Weapons and collision

The source behavior below is the legacy reference, not a description of its defects in Core. In M4 both presets initialize bounds on every accepted shot, derive occupancy from the slots, and retire idempotently. The 300 ms gate corresponds to 18 successful movements at 60 Hz. The strict `y > 690` check now retires live shots once, after ordered collisions and before movement, independent of owner and target state. Ship resets preserve live projectiles; waiting and launching ships remain invulnerable. See [M4 rules](combat-design.md#combat-and-launch-rules) for events, input and explosion lifetime. Scoring and legacy particle/RNG behavior are deferred.

Each ship has **two reusable blaster slots**. An accepted fire request uses the first eligible idle slot and spawns at `(ship.x + 20, ship.y + 10)`, along the ship heading at fire time. There is no spread or inherited ship velocity. Fired speed is **15 units per legacy update**, not the constructor speed of 10; stored accuracy 100 does not change aim. Fire requires state `1` and `10 < ship.x < 1014`. Human fire precedes turning and collisions; AI fire follows collisions. (`Rebel_Ship.h:22–23`; `Rebel_Ship.cpp:23–27,128–172`; `weapon.cpp:7–46`; `888888.cpp:226–353,608–627,723–795`.)

Slot 0 has no age gate. Slot 1 is eligible if slot 0 is idle or is fired with `m_rate >= 20`. A request fires at most one slot. Fire/reset clears `m_rate`; only successful in-play movement increments it. Firing checks `bulletCheck <= 2` and increments it only if below 2. Retirements decrement it. Keep the slot, age and counter semantics distinct. (`weapon.h:21`; `weapon.cpp:31–46`; `Rebel_Ship.cpp:128–170,197–213`.)

There is no age-based expiry. Before moving a fired projectile, check its anchor against `0 < x < 1024` and `0 < y < 700`; reset it if outside. A shot crossing an edge during movement can reach the next collision pass before ordinary retirement. Projectiles do not wrap or hit one another. The separate `y > 690` branch is inside the target loop: for an active non-self target, if the fired-and-overlapping test is false and the shooter is active, reset the slot and decrement `bulletCheck`. This branch does not require `fired`; it is not a global ground collision plane. (`weapon.cpp:49–67`; `Rebel_Ship.cpp:197–213`; `888888.cpp:835–908`.)

Bounds are axis-aligned and refreshed after movement. `trunc` converts toward zero.

| Object | AABB `(left, top, right, bottom)` |
|---|---|
| Ship | `(trunc(x + 11.25), trunc(y + 11.25), trunc(x + 45), trunc(y + 45))`. Width 45 sets both minimum offsets; height 60 is used in the bottom calculation. |
| Projectile | `(trunc(x), trunc(y), trunc(x) + 32, trunc(y) + 16)`. Independent of sprite rotation and constructor dimensions. |

Overlap holds unless either axis has a strict gap (`A.right < B.left` or the reversed comparison, likewise for bottom/top). Edge and corner contact count. There is no swept collision, impulse, knockback, or engine physics dependency. (`Rebel_Ship.cpp:185–195`; `weapon.cpp:54–67`; `888888.cpp:820–833`.)

### Active update order

```text
Increment round counter; if help is displayed, skip gameplay.
Read human steering/fire, then wrap the round counter if greater than 30.
Apply turn flags and advance gated animation frames.
For each shooter slot 0..5:
    For each projectile slot 0..1, test target slots 0..5 in order.
    Test ship contact for this shooter against slots 0..5 in order.
Update stars.
For each ship slot 0..5:
    Update eligible AI from the current ship positions and states.
    Handle wrap, crash, and launch while the round is active.
    Advance effects, then move ship/projectiles and refresh bounds.
```

Collision reads mutations from earlier iterations. Projectile hits require an active non-self target, not an active shooter. A nonlethal hit consumes the shot. A lethal hit also resets the victim, deducts `die` down to zero, adds `kill` to the shooter, and checks for victory. Ship contact resets and penalizes both active ships without awarding kill points; the reverse pair cannot repeat the same contact because both ships are now launching. Human fire can precede a bounds refresh; do not make undefined first-use bounds a compatibility requirement. See the [behaviour register](legacy-behavior-register.md) for stale bounds, counter anomalies, and same-tick victory effects. (`888888.cpp:587–709,714–795,835–944`; `weapon.cpp:31–46,54–67`.)

## Enemy AI

All AI slots use the same policy; no difficulty setting or projectile avoidance is wired into the round. Each AI slot snapshots six ships' positions, headings and states immediately before its own decision. Earlier ships may already have moved; later ships have not. Rally arrival uses the AI ship's stored box expanded by 20 on each side. Duration checks run at `timerCount % 15 == 0`, including during launch; steering and fire require state `1`. AI turn flags apply on the next update. (`888888.cpp:593–627,650–709`; `EnemyAI.cpp:282–301`.)

```text
On a duration check: decrement if positive; otherwise request retargeting.
When active and a target is missing or needs refresh:
    Draw rand() % 3 and set duration to 30.
    On residue 0 or 2, try the nearest active non-self ship.
    Otherwise, or if none is alive, choose a random rally point.
If chasing a live ship:
    At own y < 50, break off and rally near own X with y in [300,500).
    At own y > 550, break off and rally near own X with y in [200,400).
    Otherwise aim at the target's observed position.
If the chased ship died: reset AI flags and pick a general rally point.
If a target is available: update aim, then choose steering and shoot flag.
```

Nearest uses straight Euclidean distance, not wrapped distance. Equal distances keep the lower slot. General rally draws integer X in `[0,1024)` and Y in `[200,600)`; near-X rally draws from `[trunc(x−300), trunc(x+300))` without screen clamping. Arrival resets AI flags and chooses another rally point, but reset also sets `noTarget` and `UpdateTarget`, so an active decision can refresh immediately. `InitAI()` does not reset duration. (`EnemyAI.cpp:13–51,63–210`.)

Aim uses `atan(dy/dx) × 180 / 3.14159`, adding 180° in either strict left quadrant and 360° in the strict upper-right quadrant. Zero components bypass the quadrant branches. Adopt the angle only if `abs(trunc(new − old)) >= 5`. Steering truncates angles and applies signed `% 360`; add 360 to heading error when `heading < 180` and `target >= 180 + heading`, or subtract 360 when `heading >= 180 + target` and `target < 180`. Error `> 50` turns left; `< −50` turns right; otherwise neither. Turning clears `shoot`; a chase in the deadband sets it, while a rally in the deadband does not explicitly clear it. Axis-aligned and coincident targets are characterization cases; `atan2` is not a drop-in parity substitution. (`EnemyAI.cpp:212–280`.)

Fallback fire is `(shoot || rand()%15 == 0) && 10 < x && x < 1014`. If `shoot` is true the draw is skipped; otherwise the draw happens before the X check, even if a shot cannot be accepted. Slot gating still applies. AI, stars and particles share one C RNG stream. (`888888.cpp:567–627,835–908`; `EnemyAI.cpp:53–55,97–139`; `particles.cpp:61–86,126–129`.)

**M5 remaster (developer-accepted):** The first `N` slots are human (`N=0` through `4`, default `1`); all other ships are AI and auto-launch on start and respawn. Targeting is free-for-all. Ship reset clears pending steering, but the AI brain survives until the round restarts. Rally arrival uses the selected geometry's stored bounds. At coincident anchors, keep the previous aim (initially `−1`) rather than convert NaN. The [approved 60 Hz mapping](simulation-timing.md#ai-animation-and-match-clocks) and [gameplay-only RNG](legacy-behavior-register.md#2-approved-modernizations) replace the Win32 timer and shared cosmetic RNG without changing flight or combat rules. This policy is the baseline; advanced AI, difficulty levels, predictive aiming, projectile evasion and tactical improvements are deferred to M8.

## Round and league

| Setting | Default | UI range |
|---|---:|---:|
| Death penalty `die` | 1 | 0–5 |
| Kill award `kill` | 2 | 1–5 |
| Round target `round` | 8 | 5–99 |
| League target `league` | 6 | 1–99 |

Defaults: `UC/UC_main.cpp:44–48`. Limits: `UC_A2_states.cpp:385–444`.

On a lethal projectile hit, if the shooter reaches `round`, set `pilotWinner`, slow all ships to `0.5` units per legacy update, and set `endLeague` if the shooter already has `league − 1` points, otherwise `endRound`. Continue the current collision pass: later scoring can replace `pilotWinner`; both flags can remain set, with league taking precedence. Later penalties can alter final totals without undoing the triggered transition. No time-limit win, sudden-death tie rule, or separate tied-score tiebreaker was found. (`888888.cpp:791–815,872–892,909–944,972–977`.)

On later end updates, copy scores to the session record and keep moving without normal combat. After 100 count increments, the following end update begins flyout: put all ships in state `1` at `x = −100`, `y = 100 + 50 × slot`, heading `0°`; set speed to `3 + trunc(9 × score / round)` and move them immediately. Subsequent passes check `x >= 1024` for every ship inside the slot loop before the current ship moves. (`888888.cpp:631–649,791–815,965–992`.)

Legacy result screens award one league point to every pilot whose final round score meets the target, including AI. Descending league-point sort retains original slot order for equal totals. The qualifying kill, flyout banner and final standings can identify different pilots in edge cases. The remaster keeps session and league data separate from the individual round and finalizes each round in Core, awarding each qualifying pilot **exactly once**. Rendering and result screen entry never award points. (`UC_A2_states.cpp:1503–1515,1591–1606,1682–1694,1765–1780`.)

**M6 remaster:** League play is the default competitive mode. Each projectile hit deals 50 damage: the first hit leaves 50 energy and starts maximum smoke and flames when enhanced effects are enabled; the second destroys the ship. `--continuous` preserves the earlier four-hit combat and graduated damage effects. Controller vibration in both modes responds to taking a hit or dying, not firing. The deciding tick still resolves every ordered collision, but skips the subsequent AI, wrap, crash and launch phase when a qualifying shot was confirmed. Later ticks accept no combat input and allow existing shots to move and retire without damage. The flyout banner names the last qualifying shooter; the results award points from final scores. A latched league-results route can therefore end a league without a champion if nobody meets the league target.

**M7 presentation:** The main menu configures the same Core league. Ship selection is cosmetic and does not change player slots, audio profiles or collision geometry. Explicit pause suspends all gameplay ticks and stops current sound and haptics; focus loss itself does not pause. Round restart preserves completed league points and is available only in the active phase. See [M7 controls and settings](migration-roadmap.md#m7--menus-and-game-flow).

## xUnit characterization fixtures

Use explicit tick input and controlled random streams. Assert discrete outcomes exactly; compare floats with a stated tolerance against a named reference trace. Keep legacy characterization separate from tests of approved 60 Hz conversions.

| Fixture | Source-derived expectation |
|---|---|
| Spawn and launch | Verify all six anchors, heading 270°, energy 100. Fresh first update stays at zero speed; first growth update gives about 0.0206. Respawn at `stateTime = 1` skips the wait and leaves an in-flight shot intact. |
| Ship choice and controls | IDs 1–7 share flight rules. Both turn inputs choose left; legacy heading 270° becomes 264°. Slot 3 maps P left, L right. |
| Boundaries and crashes | No wrap at X `−50` or `1049`; just outside snaps to `1024` or `−40` before movement. `y = 660` is safe; `y > 660` crashes only in state `1`. At score zero the penalty floors at zero; a busy explosion gates the penalty but not reset. |
| Slot gate and bounds | Slot 1 blocked at slot 0 age 19, permitted at 20 or with slot 0 idle. Reject anchor equality at 0, 1024 or 700 on the relevant in-play axis. Ship `(100,200)` has box `(111,211,145,245)`; a projectile at X `−0.25` truncates left to zero. |
| Collision and response | Touching boxes hit; a one-unit gap misses. Hits produce energy 40 then respawn at 100; a default kill can raise score `6 → 8`. Ship contact deducts once per ship. Cover stale reused bounds, launching targets, inactive shooters' live shots, and the ground branch without relying on uninitialized data. |
| AI and ordering | Script residues 0/2 for chase, 1 for rally. Tied distances prefer lower slot; exactly ±50 is inside the deadband. Later slots observe earlier movement, new turns apply next update, and `shoot == true` short-circuits the fallback draw. |
| Round and league | With default target, a qualifying scorer's pre-award league points 4 take the round route, 5 the league route. Assert same-update ordering and league precedence in a multiple-kill fixture. Final scores `[8,10,7,0,0,0]` award `[1,1,0,0,0,0]` once; repeated result access awards nothing. League ties retain slot order. |
