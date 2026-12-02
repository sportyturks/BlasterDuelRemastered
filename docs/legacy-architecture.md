# Legacy software architecture: Phase 1B

## Scope and approved direction

This report describes the original game from static analysis of the read-only `.legacy-reference/` snapshot. [Phase 1A](legacy-inventory.md) covers the source inventory, build, and platform dependencies. References below are relative to `.legacy-reference/Assignment4/`. Source-confirmed order and conditions are distinguished from runtime behaviour that has not been measured.

The remaster will use a **fixed 60 Hz simulation (`1/60` second per step)**, scheduled by Godot physics processing and implemented in engine-independent Core. This is an intentional departure from the legacy nominal 66.67 Hz timer. Preserve nominal gameplay speed and durations through appropriate mathematical conversions, not by preserving old tick counts or applying one multiplier. [ADR-001](decisions/ADR-001-fixed-simulation-timestep.md) records the decision and the conversion work still to be validated.

## Class responsibilities

| Class or type | Responsibility and dependencies | Source |
|---|---|---|
| `UC_GameClass` | Common virtual lifecycle and input interface for the application, screens, and levels. `pollKeyboard()` exposes the host's shared key array. | `UC/UC_gameClass.h:12-35`; `UC/UC_gameClass.cpp:14-33` |
| `GameCode` | Extends `UC_GameClass`. Allocates the state engine and screen objects, initializes fonts and a stock texture list, and forwards callbacks to the active screen. `loadStockTextures()` is empty. | `UC_A2_gameCode.h:50-68`; `UC_A2_gameCode.cpp:27-87` |
| `StateEngine_class` | Tracks current and previous screen IDs and pointers. Switches among global screen instances and calls their cleanup and initialization hooks; does not delete screen objects. | `UC_A2_gameCode.cpp:106-178` |
| `state1_class` | Introduction; owns splash textures and advances the intro by delivered ticks. | `UC_A2_states.cpp:11-65` |
| `state2_class` | Main menu and local help view; owns menu assets and music and dispatches Play, Settings, Help, and Quit. | `UC_A2_states.cpp:71-237` |
| `state3_class` | Settings; edits shared death penalty, kill award, round target, and league target. | `UC_A2_states.cpp:243-445` |
| `state4_class` | Pilot and ship selection; manages four local selection flows, name edits, previews, and session reset. Writes ship selection to `results[]` from `render()`. | `UC_A2_states.cpp:451-799,805-920,966-1396` |
| `state5_class` | Gameplay screen; owns a new `MYLEVEL` (`u888888_class`) on every entry and delegates input, ticks, rendering, and cleanup. | `myClass.h:8-9`; `UC_A2_states.h:145-154`; `UC_A2_states.cpp:1399-1423` |
| `state6_class` / `state7_class` | Round and league results respectively. Both award league points and sort a standings copy. State 6 can start another round; state 7 returns to the menu. | `UC_A2_states.cpp:1483-1606,1667-1780` |
| `state8_class` | Debug stub. `transitTo(8)` skips initialization; `transitToDebug()` actually selects state 6. Neither debug route has a discovered gameplay caller. | `UC_A2_states.cpp:1783-1798`; `UC_A2_gameCode.cpp:40-41,125-158` |
| `UC_A2_LevelClass` / `UC_A2_level_class` | Distinct `UC_GameClass` subclasses. The former provides assignment-level hooks and is the actual base of `u888888_class`. The latter is an effectively empty alternate declaration with no discovered runtime role. | `UC_A2_levelClass.h:7-34`; `UC_A2_levelClass.cpp:8-49`; `UC_A2_Level.h:5-13`; `888888.h:15` |
| `u888888_class` | Concrete round; creates ships, AI, effects and assets, reads input, advances combat and results, draws the arena, and requests screen transitions. | `888888.h:15-85`; `888888.cpp:14-129,212-359,587-944,965-992` |
| `Sprite` | Common position, heading, dimensions, speed, frame, and bounding-box fields. Also instantiated directly for stars, explosions, and particles. | `sprite.h:5-47`; `888888.cpp:23-25,113-116`; `particles.cpp:80-86` |
| `Rebel_Ship` / `Weapon` | Both extend `Sprite`. A ship holds launch/alive state, energy, score, steering, sounds, and reusable projectile slots. A weapon holds firing state, motion, bounds, and reuse state. Both contain presentation resources. | `Rebel_Ship.cpp:8-72,75-229`; `weapon.cpp:7-67` |
| `EnemyAI` / `Enemy` | Each AI holds six local `Enemy` records with copied ship data; it selects targets and produces steering/firing decisions without owning the actual ships. | `EnemyAI.cpp:13-35,85-210,282-291`; `Enemy.h:4-16`; `888888.cpp:593-627` |
| `Particle` | Effect emitter holding `Sprite` pointers and a texture; creates, moves, shrinks, and hides effect sprites. Shares the RNG stream with gameplay. | `particles.h:8-41`; `particles.cpp:53-115,126-139` |
| `UC_GUIControl`, `UC_GUIFrame`, `UC_GUIButton`, `UC_GUIEdit`, `myButton` | Base control supplies bounds, focus, visibility, and texture. Frames register children and route input; buttons handle activation and edits handle text. `myButton` dispatches by global state ID to the screen's `doIt()`. All eight screen classes derive from `UC_GameClass`, not from the GUI classes. | `UC/UC_gui.h:9-113`; `UC/UC_gui.cpp:112-187,290-390`; `UC_A2_gameCode.cpp:180-197` |
| `UC_surface`, `UC_texture`, `UC_surface_list`, `UC_texture_list` | Resource wrappers and indexed collections. Textures handle colour keys, alpha, and pixel access. Lists delete stored wrappers; `GameCode` creates a texture list. | `UC/UC_surface.h:10-68`; `UC/UC_surface.cpp:89-171`; `UC/UC_surfList.cpp:11-80`; `UC_A2_gameCode.cpp:27-65` |
| `CWave` / `UC_CWave` | `CWave` loads WAV bytes and format. `UC_CWave` uses it temporarily to populate a sound buffer, then manages playback and releases the buffer. | `UC/CWave.cpp:11-90`; `UC/UC_CWave.cpp:13-81,100-158` |
| `ShipData` | Shared six-slot session record: pilot identity, selection, round points, and league points. Selection, simulation, and result screens all write it. | `UC/UC_main.h:16-24,40-44`; `UC_A2_states.cpp:481-491,1368-1389,1503-1515`; `888888.cpp:965-970` |

### Class dependency diagram

`ScreenStates` groups the eight screen subclasses. Filled diamonds indicate intended containment, not complete legacy cleanup.

```mermaid
classDiagram
    UC_GameClass <|-- GameCode
    UC_GameClass <|-- ScreenStates
    UC_GameClass <|-- UC_A2_LevelClass
    UC_GameClass <|-- UC_A2_level_class
    UC_A2_LevelClass <|-- u888888_class
    GameCode *-- StateEngine_class
    GameCode ..> ScreenStates : allocates
    GameCode *-- UC_texture_list
    StateEngine_class --> ScreenStates : current and previous
    ScreenStates ..> ShipData : selection and results
    ScreenStates ..> u888888_class : state 5 owns each round
    ScreenStates ..> UC_GUIFrame : menu and results controls
    u888888_class *-- Rebel_Ship
    u888888_class *-- EnemyAI
    u888888_class *-- Particle
    u888888_class *-- Sprite : stars and explosions
    u888888_class ..> ShipData : reads selection and writes scores
    u888888_class ..> StateEngine_class : requests transitions
    Sprite <|-- Rebel_Ship
    Sprite <|-- Weapon
    Rebel_Ship *-- Weapon
    EnemyAI *-- Enemy : copied ship records
    Particle *-- Sprite
    UC_GUIControl <|-- UC_GUIFrame
    UC_GUIControl <|-- UC_GUIButton
    UC_GUIControl <|-- UC_GUIEdit
    UC_GUIButton <|-- myButton
    UC_GUIFrame o-- UC_GUIControl : registered children
    myButton ..> StateEngine_class : reads active ID
    UC_GUIControl *-- UC_texture
    UC_texture_list *-- UC_texture
    UC_surface_list *-- UC_surface
    u888888_class *-- UC_texture
    u888888_class *-- UC_CWave
    Rebel_Ship *-- UC_texture
    Rebel_Ship *-- UC_CWave
    Weapon *-- UC_texture
    Particle *-- UC_texture
    UC_CWave ..> CWave : loads WAV into buffer
```

## Game execution lifecycle

```mermaid
sequenceDiagram
    participant H as Win32 host
    participant G as GameCode
    participant S as State engine
    participant A as Active screen
    participant R as u888888_class (gameplay only)

    H->>H: WinMain creates window, graphics, and sound; seeds RNG
    H->>G: Construct app object, clear held keys, initialize
    G->>S: Create engine and screens; transitTo(1)
    S->>A: Initialize introduction
    H->>H: Request 15 ms timer and enter message loop
    loop Until WM_QUIT
        alt Keyboard message
            H->>H: Update held key; Escape posts quit
            opt Non-Escape keydown while enabled
                H->>G: keyhit
                G->>A: keyhit
                opt Gameplay active
                    A->>R: Immediate Q or F1 handling
                end
            end
        else WM_TIMER
            H->>H: Increment host tick count
            opt Callbacks enabled
                H->>G: timerTick
                G->>A: timerTick
                alt Gameplay active
                    A->>R: Advance round
                else Mouse-driven screen
                    A->>A: Poll relative mouse and dispatch click
                end
            end
            H->>H: Set renderNow
        else Queue empty, rendering enabled and draw pending
            H->>G: Clear renderNow and render
            G->>A: Render and present, or delegate to round
        end
        Note over S,A: If requested, transition runs synchronously inside the input or tick callback
    end
    H->>H: Disable callbacks and kill timer
    H->>G: Clean active screen and app resources
    H->>H: Unacquire mouse, release device resources, close window
```

`WinMain` enters the loop only after successful graphics initialization, but invokes cleanup regardless. Graphics and sound setup precede `GameCode::init()`; mouse initialization is deferred until the first mouse-driven screen. `transitTo()` ignores the same ID, disables callbacks, saves previous references, cleans the old screen, assigns and initializes the new screen, then enables callbacks. The nested GUI `Clear()` helper also toggles the same global flag, so the guard is not scoped or reference-counted. (`UC/UC_main.cpp:56-69,209-234,260-350,356-374`; `UC_A2_gameCode.cpp:27-56,111-144`; `UC_A2_states.cpp:97-105`; `UC/UC_gui.cpp:232-258`.)

## Game state transitions

```mermaid
stateDiagram-v2
    [*] --> Introduction
    Introduction --> MainMenu : 180 delivered intro ticks
    MainMenu --> MainMenu : Toggle help or Back from help
    MainMenu --> Settings : Settings
    Settings --> MainMenu : Back or Q
    MainMenu --> Selection : Play
    Selection --> MainMenu : Q
    Selection --> Gameplay : Space if not consumed by text input
    Gameplay --> Gameplay : F1 toggles help
    Gameplay --> MainMenu : Q
    Gameplay --> RoundResults : Round won and flyout complete
    Gameplay --> LeagueResults : League won and flyout complete
    RoundResults --> Gameplay : Next or N; new round instance
    RoundResults --> MainMenu : Quit or Q
    LeagueResults --> MainMenu : Quit or Q
    MainMenu --> [*] : Quit or Q
```

**Menu and settings.** Menu help is a flag within state 2, not a separate state. Settings writes shared scoring options directly. Escape posts application quit from the host regardless of the current screen. (`UC_A2_states.cpp:158-198,336-444`; `UC/UC_main.cpp:148-158`.)

**Selection.** On entry, `setPilots()` resets all six records, including league points. Each human slot has local join, ship selection, name entry, and ready phases. Space at the end of `keyhit()` transitions without a global all-ready check, unless input handling returns first. The timer checks `boolReady` and `doIt()` can set it, but the inspected screen registers edit controls, not `myButton`s, so a mouse route to this transition is unconfirmed. Rendering the name-entry phase sets `selected` and `selectedShip`; the setup a round receives can depend on whether a render ran before the start input. (`UC_A2_states.cpp:481-532,559-760,844-920,966-1046,1320-1396`; `UC_A2_gameCode.cpp:184-197`.)

**Results.** A scoring kill at or above the round target starts the end sequence. The killer's pre-award league points determine whether the destination is state 6 or 7. Both result screens then award one point to each eligible slot meeting the round target, copy the standings, and sort by league points; equal totals retain slot order. `Next` builds a new round without re-entering selection, so league standings persist. This describes the legacy implementation, not where scoring will live in the remaster. (`888888.cpp:872-892`; `UC_A2_states.cpp:1404-1414,1503-1550,1591-1606,1682-1725,1765-1780`.)

## `u888888_class`, timing, and simulation

The level owns six ships, AI for non-human slots, stars, explosions, particles, textures, and sounds. It reads shared input, match rules, and pilot records; reaches inside ship, projectile, AI, and effect objects; draws the arena, HUD, help, and winner sequence; and requests screen transitions from keyboard and tick callbacks. This is the primary extraction point, not a separation to copy directly. (`888888.h:15-85`; `888888.cpp:14-129,226-353,359-559,567-709,835-892`.)

| Concern | Source-confirmed legacy behaviour |
|---|---|
| Scheduler and drawing | `SetTimer(..., 15, NULL)` requests a 15 ms interval. Each delivered `WM_TIMER` increments the host counter and requests a draw; gameplay ticks once if enabled. There is no elapsed-time integration or missed-tick catch-up. The queue must be empty before drawing and multiple updates can collapse into one draw via `renderNow`. Actual presentation cadence under load is unverified. (`UC/UC_main.cpp:131-136,209-234,345-348`.) |
| Input | Keyboard messages update held keys before dispatching immediate keydown actions. The host does not filter repeats. Active gameplay samples held keys for human steering and fire; mouse-driven screens poll relative motion and button state during ticks. (`UC/UC_main.cpp:139-160`; `UC_A2_states.cpp:177-237`; `888888.cpp:226-353`.) |
| Active tick order | Increment `timerCount`; process human input; reset the counter to zero when it exceeds 30. Apply turns and selected animation updates. Run projectile/ship and ship/ship collisions **before** movement using stored integer bounds. `moveSprites()` then updates stars and visits ships in slot order: refresh AI snapshots and steer/fire, handle wrap/crash/launch, update particles, then advance ships and projectiles and refresh bounds. New AI turn flags apply on the next tick, and later AI slots can see positions already changed by earlier slots. A new human shot can enter collision processing before its bounds are refreshed. (`888888.cpp:567-709,714-944`; `Rebel_Ship.cpp:128-218`; `weapon.cpp:31-67`.) |
| Fixed increments and counters | Turning adds/subtracts 6 degrees per tick. Ship and projectile displacement use per-tick speeds; launch follows `(currentSpeed + 0.02) * 1.03`; `m_rate` increments during projectile movement. Animation and AI use modulo gates on a resetting counter. Particle age increments inside the particle loop, not once per tick or per millisecond. Splash changes at ticks 60/120/180, selection blinks every 20 ticks, and the edit cursor uses the host count. Wall clock seeds RNG but does not scale movement. (`888888.cpp:605-607,714-785`; `Rebel_Ship.cpp:93-112,176-212`; `weapon.cpp:41-67`; `particles.cpp:89-117`; `UC_A2_states.cpp:49-64,966-973`; `UC/UC_gui.cpp:333`; `UC/UC_main.cpp:338`.) |
| End sequence | `freezePlay()` sets ship speed to `0.5`; it does not stop updates. End ticks publish scores and continue movement without the normal collision pass. At `endCount >= 100`, ships line up and fly out at score-dependent speeds computed using integer division. Transition waits for every ship to reach `x >= 1024`. The collision pass that flags the win is not aborted immediately. (`888888.cpp:631-649,791-815,878-892,965-992`.) |
| Help and focus | F1 toggles gameplay help. While visible, `timerCount` increments but normal and end-sequence updates are skipped. The help view still renders; the F1 branch does not stop sound or the host timer. Focus and move/resize messages affect mouse acquisition, not game state. `WndProc` does not explicitly pause simulation or clear held keys on focus loss. Actual background/fullscreen behaviour remains unverified. (`888888.cpp:212-221,359-371,714-729`; `UC/UC_main.cpp:94-162`.) |
| Shared randomness | AI, stars, and particle spawning consume the same C RNG stream. Removing cosmetic draws or changing tick cadence can change the draws that reach AI. The consequences for parity must be investigated before separating the streams. (`888888.cpp:567-627`; `EnemyAI.cpp:53-55,97-105`; `particles.cpp:61-86,126-129`.) |

## Ownership and shared state

| Lifetime | Legacy ownership and cleanup findings |
|---|---|
| Application | Host globals include device pointers, keyboard and mouse state, rendering flags/counters, scoring settings, and `results[6]`. `GameCode` allocates the engine and eight screen objects once; active pointers alias them. Shutdown cleans the active screen and deletes the engine and texture list, but does not delete `myGame` or the eight screen objects. Early graphics failure can reach `myGame->cleanUp()` before the object exists. (`UC/UC_main.cpp:26-51,56-69,297-339,356-374`; `UC_A2_gameCode.cpp:13-56,111-178`.) |
| Screen entry | Screen objects persist, but textures, GUI objects, and sounds are recreated on entry. `UC_initDImouse()` overwrites shared device pointers without first releasing the previous interfaces. `UC_GUIFrame` registers children but its destructor does not delete them; Settings cleanup omits its frame. Synchronous transitions can clean up screen resources from inside the click dispatch stack. (`UC_A2_states.cpp:97-155,266-334,805-963,1483-1526,1667-1706`; `UC/UC_main.cpp:260-287`; `UC/UC_gui.cpp:138-160,218-264`.) |
| Round and entities | State 5 cleans and deletes its level on exit. The round omits the `bang` texture; ship cleanup deletes projectile textures but not `Weapon` objects; `EnemyAI` allocates six records without a corresponding destructor; particle respawning overwrites sprite pointers and cleanup omits the emitter texture. `results[].selected` governs which AI pointers are allocated and later deleted. (`UC_A2_states.cpp:1404-1414`; `888888.cpp:14-116,172-206`; `Rebel_Ship.cpp:231-243`; `EnemyAI.cpp:13-35`; `EnemyAI.h:15-68`; `particles.cpp:53-86`.) |

The remaster must not reproduce these memory leaks or resource-management defects. Give simulation state and presentation resources explicit owners; screen transitions must respect callback lifetime.

## Approved migration boundaries

| Project | Responsibility |
|---|---|
| **BlasterDuelRemastered.Core** | Own a round simulation with explicit fixed-step input, rules, player slots, AI, movement, projectile reuse, ordered collisions, scoring, and round outcomes. Own league standings across rounds. Finalize each completed round once and award each eligible slot's league point **exactly once for that round**; reopening or redrawing results must not award again. Preserve original collision and AI update ordering initially, including per-slot observation order. Keep gameplay-relevant end-sequence state in Core so the UI does not decide when a round advances. |
| **BlasterDuelRemastered.Godot** | Schedule 60 Hz Core steps via physics processing; handle physical input and focus, menu/help/selection/results screens, drawing, and asset lifetimes. Commit selection explicitly outside rendering before starting a round. Rendering may read or interpolate presentation state but must never advance simulation or mutate gameplay state. Result screens display Core's outcome and standings rather than applying league rules. |
| **BlasterDuelRemastered.Tests** | Use controlled seeds and tick-input traces to test movement and timing conversions, held input, projectile reuse and pre-movement bounds, AI slot order, score floors, league thresholds and ties, exactly-once awards, and end-sequence completion. Test that different render cadences cannot change outcomes for the same tick inputs; check real scheduling and presentation separately from Core unit tests. |

Use the two natural lifetimes: **session data across rounds** and **one simulation per round**. Pass plain settings and input in and read state and outcome out. Do not copy the assignment hierarchy or add an ECS, a generic state framework, or a dependency container for this extraction.

## Technical risks and unresolved questions

| Risk | Required follow-through |
|---|---|
| **Nominal speed vs. 60 Hz quantization** | Preserve elapsed-time rates and delays, not the original number of updates. Analyse movement, nonlinear launch acceleration, projectile speeds and cooldowns, animation, AI cadence and probabilities, and match timers per [ADR-001](decisions/ADR-001-fixed-simulation-timestep.md). Reference wall-clock cadence, key-repeat behaviour, focus, and presentation delay have not been measured. |
| **Collision and numeric fidelity** | Keep the original algorithm and ordering initially. Compare traces for integer casts/division, float accumulation, pre-movement bounds, rollover gates, and larger per-step displacement at 60 Hz before proposing precision or collision changes. |
| **Render-dependent selection** | Source confirms render-time writes and no global all-ready guard at the final Space branch. Characterize rapid input, backtracking, and starting without a draw so the read-only render path preserves the intended flow. The `boolReady` mouse route remains unconfirmed. |
| **Shared RNG** | Establish how gating, draw order, and cosmetic draws affect gameplay under controlled seeds before splitting simulation and presentation randomness. A probability conversion alone does not preserve event order. |
| **Gameplay-visible legacy defects** | Document and characterize each before deciding whether to preserve or correct it. Examples include a newly fired shot checked with old bounds and scores still changing during the collision pass that flags a win. Resource leaks are excluded from parity; the debug path has no demonstrated runtime requirement. |
