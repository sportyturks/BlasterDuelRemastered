# Migration roadmap

**Status:** M1–M3, M4.5A–D and **M5 — Enemy AI** are accepted. **M6 — Scoring, Round Victories and League Management** is developer-accepted as the current baseline. M7 is approved but has not started; implementation requires M6 to be committed and merged and the M7 branch to be created from that revision.

The first playable build is **M3 local flight**. It does not depend on weapons, AI, or league completion. Follow the [target architecture](target-architecture.md), the [gameplay specification](gameplay-specification.md), and the [behaviour register](legacy-behavior-register.md). File names below are proposed.

| Milestone / prerequisite | Work and proposed files | Regression and review gate |
|---|---|---|
| **M1 — Core foundations** / authorized | Implemented immutable `ArenaRules`, fixed `SimulationTiming`, `PlayerCommand` and `TickInput`, and an inert `RoundSimulation` with `RoundSnapshot`. External commands occupy human-capable slots 0–3; the arena retains all six ship spawn positions. | Exact step count, slot order, independent flags, snapshot isolation and repeatable tick traces passed. See [M1 validation](#m1-validation). No gameplay RNG or saved replay format. |
| **M2 — Ship flight** / accepted | Implemented `ShipState`, `ShipFlight`, and isolated `ShipSnapshot` values. Six ships spawn and advance using ordered flight commands, the approved 60 Hz launch conversion, and pre-movement wrap and crash checks. | 49 tests passed, including all 31 M1 cases. The developer accepted the [measured launch differences](simulation-timing.md#m2-launch-comparison); retain the implementation unchanged. See [M2 validation](#m2-validation). |
| **M3 — Playable local flight** / accepted | `main.tscn` uses `Main.cs` as the round host with `LocalInput.cs` and `ArenaView.cs`. It renders all six ships from Core snapshots and provides Modern/Classic presentation, diagnostics, and restart. `FlightSmoke.cs` checks the same scene with scripted commands. | All 58 xUnit tests and both 361-callback Godot smoke scenarios passed. See [M3 validation and controls](#m3-validation-and-controls) for the outstanding manual checks. |
| **M4 — Weapons and damage** / M2–M3 | Core `ProjectileState.cs`, `RoundCombat.cs`; Tests `CombatTests.cs`; Godot `CombatSmoke.cs`. Two stable weapon slots per ship, inclusive AABBs, damage, respawn and explosion busy state. See [combat design](combat-design.md) and `weapon.cpp:31–67`. | Ordered traces and approved corrections validated automatically. Developer playtest and acceptance remain pending. |
| **M5 — Enemy AI** / accepted | `RoundRoster`, `EnemyAi`, and `RandomSource` implement the approved [AI spec](gameplay-specification.md#enemy-ai). The interactive prototype defaults to 1 human and 5 AI. | Developer gameplay testing passed, as did [all 127 regression cases and deterministic AI replays](testing-strategy.md#m5-ai-validation). |
| **M6 — Scoring, Round Victories and League Management** / accepted | Core `MatchSession`, `RoundScoring` and `RoundOutcome` implement [round and league rules](gameplay-specification.md#round-and-league). Godot adds a scoreboard and results controls. | See [validation and acceptance](testing-strategy.md#m6-league-validation). |
| **M7 — Menus, Ship Selection and Complete Game Flow** / merged M6 | Start at the main menu. Add game setup, ship selection, settings, help, credits, pause and results navigation. Commit selection outside drawing; readiness is advisory. | Exercise the full flow with keyboard and controller, including pause/resume and results navigation, without changing Core gameplay. |
| **M8 — Fidelity** / M7; evidence collection can start earlier | Tests `LegacyTraceTests.cs` and reference fixtures. Compare the [timing and precision expectations](simulation-timing.md#precision-and-regression) at equivalent simulated times and at event boundaries. | Review representative legacy/remaster traces where runtime evidence is available. Exit when material mismatches are resolved, approved, or explicitly marked unverified. No parity claim from static analysis alone. |
| **M9 — Remaster presentation** / M7–M8 and per-asset clearance | Godot `ShipVisual.cs`, `RoundAudio.cs`, themes and cleared `assets/`; review ships/effects, UI/backgrounds, and audio/packaging separately. Follow [asset migration](asset-migration.md) and the [rights register](asset-rights-register.md). | Check pivots, frame order, filtering, HUD, audio overlap, performance and exports on desktop/Deck. Exit when both modes pass and all shipped assets are cleared or replaced. |

## Review gates

Apply the [testing strategy](testing-strategy.md#milestone-gates) at each milestone. In particular, M3 adds a tick-counted Godot adapter smoke, mixed-device local input checks and presentation-invariance replay. Record manual acceptance and regression evidence independently for each milestone.

## Decisions and risks

| When | Review before closing the milestone |
|---|---|
| M3 | Validate device routing and focus/device-loss clearing without silently adopting automatic pause. Verify clipping and avoid double-applying the window transform. |
| M5 | Verify AI cadence, finite aim fallback and shared draw order against fixtures. Keep M4's approved fresh bounds, slot-specific gate, ground retirement and shot persistence. |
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

No architecture deviation. The M1 snapshot contained only round identity, step number and the last submitted input.

## M2 validation

The solution build passed with **0 warnings and 0 errors**. xUnit passed **49 tests** (31 M1, 18 M2; 0 failed or skipped). Godot 4.7.2 .NET initialized `res://main.tscn` and exited successfully; this was a scaffold smoke, not an interactive or display-resolution test.

`RoundSnapshot.Ships` exposes six isolated, stable slot-ordered views. Source ordering, numeric conventions and the approved 400 units/s and 400 degrees/s rates are retained. The [flight trace](simulation-timing.md#m2-flight-trace) shows launch, steering, cruise, wrapping and reset. Explosion-gated penalties, banking cadence, and other later-milestone rules remain out of scope.

## M3 validation and controls

From the repository root, build and launch with Godot .NET:

```sh
dotnet build BlasterDuelRemastered.sln
godot --path src/BlasterDuelRemastered.Godot res://main.tscn
```

| Slot | Turn left | Turn right | Launch / fire intent |
|---|---|---|---|
| P1 | Left arrow | Right arrow | Up arrow |
| P2 | A | D | W |
| P3 | G | J | Y |
| P4 | P | L | M |

Keyboard bindings use physical QWERTY positions. A gamepad uses D-pad Left/Right or left stick X (deadzone 0.35), with its south button to launch in manual mode. Connected pads fill the first free slot in connection/enumeration order, one device per slot. Keyboard and pad input can be combined in a slot. Disconnect clears that pad; focus loss clears all held input without pausing. F2 toggles Modern/Classic, F3 toggles the HUD, F4 switches ship geometry and restarts, F5 restarts, F6 switches launch mode and restarts, and F11 toggles fullscreen. Restarts take effect on the next physics callback.

`project.godot` explicitly sets the 60 Hz physics rate, `main.tscn` as the startup scene, and a 1280 × 800 Canvas Items layout baseline with a 1120 × 700 initial window. The existing `expand` stretch aspect is unchanged. The presentation fits and clips the 1024 × 768 arena in canvas space, moves the HUD into spare space when it fits, and shows black bars in Classic. The host checks Godot's tick rate at startup. The accepted Core acceleration is unchanged. Direct snapshot rendering is in use; interpolation, AI and firing are deferred.

**Accepted M3 baseline:** Manual launch remains the prototype default for P1–P4; P5–P6 always auto-launch without AI. In legacy automatic mode all six launch automatically. Core defaults to the 36 × 27 remastered geometry (60%) and offers the 60 × 45 legacy option (100%) via F4 and round restart in either presentation. The size preset is fixed for the round and controls visuals and stored ship bounds. Modern and Classic remain views of the same Core state. See the [geometry and spawn alignment notes](gameplay-specification.md#m3-prototype-refinements) for M4 validation.

| Check | Result |
|---|---|
| Solution build and xUnit | Passed: 0 warnings, 0 errors; all 58 Core tests passed (49 existing, 6 manual-launch and 3 geometry cases). |
| Godot startup | Headless startup passed. An automated Linux OpenGL Compatibility window startup at requested 1280 × 720 also passed; no interactive acceptance was performed. |
| Counted physics smoke | Passed at default and with `--max-fps 30`: 361 consecutive callbacks per invocation, two matching 180-tick remastered traces with exact agreement with standalone Core, followed by a legacy-geometry restart. Presentation/observation did not advance play. |
| Input and presentation invariance | Synthetic keyboard and gamepad routing, held-state clearing, and stable ship order passed. Both modes passed uniform fit, coordinate transform, and clipping configuration checks at representative HD through 4K, 800p, ultrawide and narrow canvas sizes. Switching modes and fit sizes did not change the preset or the tick outcomes. These are geometry/configuration checks, not visual pixel or physical-display tests. |

**Final M3 verification:** Re-ran the full solution build, all 58 xUnit tests, and both counted Godot runs (default and 30 FPS cap). Unit fixtures cover preset dimensions and stored bounds, identical spawn/flight across presets, manual launch/respawn, held-fire protection, snapshot isolation and repeatability. Code inspection confirmed the draw transform maps the scaled local pivot back to `(x+30,y+26)` for any heading. Stored AABBs remain unrotated by design; this is not pixel-level validation.

**Pending manual checks:** Use F4 to compare actual hull/pivot alignment and clipping in both presets, including waiting at spawn and respawn. Exercise live controls, physical gamepads, focus/disconnect, resize/fullscreen, and check HUD placement, frame pacing and responsiveness at 720p, 800p, 1080p, 1440p, 4K and ultrawide.

## M4 validation

| Check | Result |
|---|---|
| Solution build and xUnit | Passed: 0 warnings, 0 errors; 85 tests (58 retained, 27 combat cases). |
| Godot startup and flight | Headless startup passed; flight smoke passed at both default and 30 FPS caps, 361 callbacks each. |
| Godot scripted combat | Passed at default and 30 FPS, 720 callbacks each. Every 180-tick trace recorded 4 accepted fires, 4 impacts, 2 destructions and 16 events. Per-preset replay matched across modes and fit sizes, and the trace hashes matched between FPS caps. Batched callbacks were observed and their events accounted for. |

**Pending developer playtest:** In both presets and presentation modes, check shot/core readability, grazing contacts, health/shield/impact/explosion visibility, held-fire and combat respawn feel, and the outstanding M3 real-device and display checks above. Discrete AABBs can miss fast grazes and the original preset's rotated art does not rotate its AABB. Effects are procedural placeholders; no scored outcomes, legacy particles, or AI are implemented. The Core is ready for M5 work after acceptance and separate authorization.

## M4.5A — HD banking preview

The proof of concept adds a Core bank index and an optional P1-only Godot preview. Procedural art remains the default; F7 toggles the debug preview without restarting. No legacy derivatives were generated: the [local atlas pipeline](asset-migration.md#m45a-hd-banking-proof-of-concept) was exercised with original synthetic frames. Visual acceptance covers transparency, edge filtering and pivot alignment in both geometry presets and presentation modes. Other ships, effects, audio, AI and scoring are out of scope.

Automated validation passed: zero build warnings/errors, 90 xUnit cases (85 retained), headless startup, and both 361-callback flight runs. All three 720-callback combat runs (missing atlas, synthetic HD, synthetic HD at 30 FPS) produced identical per-preset traces, including bank indices. The integration checks also covered all atlas regions, both pivot scales, and mid-round preview toggles.

## M4.5B — HD ship preview (accepted)

The [development preview](asset-migration.md#m45b-original-preview-designs) adds three original art choices for P1 only. They share the M4.5A banking sequence and render transform; no gameplay or Core code changes. Developer review should compare silhouette readability, bank direction, and edge and pivot alignment at both sizes in Classic and Modern layouts.

Validation passed: 90 xUnit cases, the atlas generation test for all 51 frames, Godot startup, two 361-callback flight smokes, two 1,440-callback full-set combat smokes (default and 30 FPS), and a 720-callback missing-atlas smoke. Combat and bank-frame traces matched per geometry across art choices, frame caps, and fallback.

The [six-ship reference fleet](asset-migration.md#six-ship-reference-fleet) extends that preview to all six slots, with F7 cycling P1 and a shared 15% visual-only enlargement for all six reference ships. Verified all 102 frame regions and transparent margins, both 361-callback flight smokes, and matching combat and banking traces across both 2,520-callback fleet runs (default and 30 FPS) and the 720-callback procedural fallback run.

The accepted preview retains scale 1.29 and the validated animated exhaust. The previous arena-sized clip cropped sprites in both modes; Modern's decorative outline made the edge more pronounced. Modern now clips horizontally at the view edges and continues the background behind gameplay into the side margins. Classic retains its centered 4:3 clip and black bars. The logical fit, wrap, and Core are unchanged. The HD fleet intentionally remains external; [permanent storage, packaging and redistribution](asset-migration.md#portable-fleet-proposal-approval-pending) are deferred and require separate approval.

## M4.5C — Combat effects and impact feedback (accepted)

The developer accepted the current [visual settings](asset-migration.md#m45c-procedural-combat-effects) as the baseline. Enhanced effects do not change Core gameplay or collision detection. The accepted baseline also includes the separately approved four-hit projectile balance; it changes damage, not collision detection, and applies with effects on or off. See [validation and remaining limitations](testing-strategy.md#m45c-combat-effects-validation). Further cosmetic refinements and visual balancing are deferred to M8.

## M4.5D — Audio and Tactile Feedback (accepted)

The developer manually playtested and accepted the current sound mapping, playback behaviour, and volume settings. The [external combat audio loader](asset-migration.md#audio-mapping) and independently configurable haptics are the baseline. Physical controller vibration testing, permanent audio and HD artwork storage, and audio redistribution clearance are deferred. Further audio balancing, if needed, is deferred to M8. See [validation and remaining checks](testing-strategy.md#m45d-audio-and-haptics-validation).

## M5 — Enemy AI gameplay acceptance

From the repository root, build and launch with Godot .NET:

```sh
dotnet build BlasterDuelRemastered.sln
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- --humans=1  # 1 human, 5 AI (default)
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- --humans=2  # 2 human, 4 AI
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- --humans=3  # 3 human, 3 AI
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- --humans=4  # 4 human, 2 AI
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- --humans=0  # observe 6 AI
```

In a debug build, F8 or `--ai-hud` shows the roster, seed and each slot's AI target or rally point. F3 controls the whole HUD. `--ai-seed=<uint>` selects the replay seed (default `1`); restart reuses it. F6 still toggles manual/automatic launch for humans; AI always auto-launch. Other controls and external asset arguments are unchanged.

The developer's manual gameplay testing passed, and the current AI behaviour is accepted as the baseline. Advanced AI, difficulty levels, predictive aiming, projectile evasion and tactical improvements are deferred to M8. Physical rumble, real-display behaviour and platform parity are not established by automation.

## M6 — League controls

The direct gameplay scene starts a league; normal project startup now opens the M7 menu. The M5 roster, artwork and audio options still work. Add `--continuous` after Godot's `--` for the older unscored prototype. Development scoring options are `--kill-reward=2`, `--death-penalty=1`, `--round-target=8` and `--league-target=6`; the values shown are the defaults.

After the flyout, a dedicated full-screen results view replaces the arena and shows the standings on a cockpit display. Use **N**, **Enter**, or an assigned controller's **south button** to continue or start a new league. In six-AI observation mode, any connected controller can confirm. A held press cannot advance or launch the next manual ship. **F5** restarts only an active round, keeping completed league points, the round number and its seed. **F4/F6** restart during active play; during the ending sequence or results they change the next round's configuration.

## M7 — Menus and game flow

```sh
dotnet build BlasterDuelRemastered.sln
godot --path src/BlasterDuelRemastered.Godot
godot --path src/BlasterDuelRemastered.Godot -- --direct-game --humans=1
```

In the menu, use D-pad/stick or arrow keys and Tab to navigate, south button or Enter to confirm, and east button or Escape to go back. Player steering and fire bindings select and ready each human pilot independently on the ship screen; controller Start requests league start. During gameplay use Escape/Start to pause; F5 asks before restarting an active round. Leaving an unfinished league requires confirmation. Next Round or Start Another League uses the existing Core session; the rematch retains the same roster, rules and artwork.

Settings live in `user://settings.cfg`. CLI options override saved preferences without writing them back. Display changes require confirmation within 15 seconds. To load local art or audio, use **Settings > Optional Local Assets**, choose an external authorised folder, and apply. Choosing **Remember folder** is optional; Copilot session paths are never saved. The six-atlas PNG/exhaust and WAV formats and existing CLI flags are unchanged. Missing art uses procedural hulls and missing recordings remain silent. Local use does not grant redistribution rights.

## M7.5A — Temporary asteroid arena

The four developer-supplied WebP images are used unchanged in `assets/arena/`. The dimmed starfield is aspect-cropped to fill the arena without tiling. The ceiling is confined to the first 23 logical pixels because the upper anchor crash threshold is at the viewport edge; the lower terrain does not draw above the active ship crash threshold at Y = 660. Neither strip forms a side wall. Modern draws both strips into its side margins; Classic clips to the original arena. The background stays fixed during screen shake.

The Moon stays visible while slowly drifting, and its full disc blocks stars and comet trails. A separate cosmetic random stream controls infrequent comet streaks; both animations freeze when gameplay is paused. The environment is on by default. After Godot's `--`, use `--no-arena-environment` to restore the grid, `--no-moon` to hide the Moon, `--comet-rate=0` to disable animated comets, or `--environment-speed=0` to freeze celestial motion. Rate and speed default to `1` and accept `0–3`; the supplied starfield retains its baked-in streaks.

With enhanced effects enabled, lasers retiring at the ceiling or floor throw smoke, orange sparks and small rock chips from the visible surface. Side exits and ship hits do not trigger this effect. Projectile collision, scoring and audio are unchanged.

New Modern leagues use a fixed **1366 × 768** playfield, with ships wrapping at its actual horizontal edges. New Classic leagues retain **1024 × 768** and the original wrap offsets. The league keeps its chosen arena through resizes, display changes, restarts and rematches; nonmatching window shapes may still show bars. Use `--legacy-arena` after Godot's `--` to force Classic geometry for a direct launch. `--continuous` and the established gameplay smoke fixtures retain the original arena.
