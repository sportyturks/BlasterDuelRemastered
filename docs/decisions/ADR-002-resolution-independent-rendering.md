# ADR-002: Resolution-independent rendering

**Status:** Accepted by the developer  
**Date:** 2026-12-02

## Context

The original game draws to a 1024 x 768 back buffer and uses that coordinate space for gameplay. Presentation should use the full capabilities of modern displays without changing gameplay proportions or opening additional combat space. [ADR-001](ADR-001-fixed-simulation-timestep.md) still governs the simulation clock.

## Decision

Use Godot's **Canvas Items** stretch mode for native-resolution 2D rendering, not an upscaled 1024 x 768 render target. Uniformly fit the logical arena within the available drawable area. The initial arena is the legacy **1024 x 768 logical arena** in both presentation modes:

| Mode | Presentation | Gameplay |
|---|---|---|
| **Modern Widescreen (Option B, default)** | Use spare display space for decorative backgrounds, HUD and player information. On displays with less spare space, adapt the UI rather than stretch the arena. | Original arena and rules. Presentation outside the arena does not expose additional combat space. |
| **Classic (Option A, alternative)** | Preserve the original 4:3 layout; pillarbox or letterbox as needed. Still render at native resolution. | Identical to Modern Widescreen. Switching presentation does not modify or recreate gameplay state. |
| **Expanded Widescreen (Option C, future)** | A genuine 16:9 combat arena, not a display setting. Additional configurations and custom levels may be considered later. | Not part of initial migration. Expanding the arena requires separate gameplay design, balancing, validation and developer approval. Increasing width alone is not a balancing strategy. |

Both presentation modes target Full HD, QHD, 4K, ultrawide, 720p and Steam Deck 800p.

Keep physical display resolution, presentation mode, graphics quality, logical arena configuration and gameplay rules separate. Godot owns layout, display transforms, decorative layers, input mapping and quality settings. Core owns the logical arena and rules; it must not read display dimensions, Godot objects or asset paths. Godot physics processing schedules fixed **60 Hz** Core steps. Rendering reads simulation state and must neither advance it nor mutate it.

## Phase 1D: asset migration implications

The [approved asset migration plan](../asset-migration.md) uses the **arena** in 4:3 in both modes; only Classic preserves the full legacy screen layout. Record each asset's source pixel region, logical draw size, anchor and pivot separately. Collision bounds remain Core data, not derived from texture dimensions, import scale or sprite pivots.

Design for native 4K from the beginning. Prefer cleared high-resolution masters or original replacements where practical; an upscaled legacy bitmap is not a higher-resolution master. Preserve bank and explosion frame order and their timing regardless of texture resolution. Use the same logical regions and pivots across quality tiers. Keep gameplay-relevant effect state in Core, including the explosion lifetime that gates crash penalties; cosmetic animation or quality settings must not affect scoring or consume Core RNG during rendering. Modern decorations and HUD assets may use the surrounding display area. Classic should preserve legacy crops and HUD placement. These decisions do not authorize converting or redistributing legacy media.

The proposed 4× master targets are 240 × 180 per ship frame, 128 × 64 per projectile, 512 × 512 per explosion frame, 64 × 64 per particle cell and 256 × 256 for the launch shield. These are not mandatory runtime sizes. Consider PSD, MAX and rendered source reuse only after verifying lineage and rights. Keep working masters and uncleared assets outside the Godot runtime project and release exports.

## Phase 1E: target architecture implications

Start with one Core-owned logical arena configuration and named arena-dependent rules. Preserve their original values, comparisons and update order; do not derive every threshold from width and height or add a custom-level framework. Phase 1E should trace these dependencies before proposing the configuration shape. References below are relative to `.legacy-reference/Assignment4/`.

| Dependency | Legacy baseline to carry into Phase 1E |
|---|---|
| Spawning | `x = 70 + 162 * slot`, `y = 750`, heading 270 degrees. (`Rebel_Ship.cpp:8-27,75-91`.) |
| Wrapping and crashes | `x > 1049` wraps to `-40`; `x < -50` wraps to `1024`. Crash at `y < 0`, or `y > 660` when active. These checks occur before movement. (`888888.cpp:650-681`.) |
| Fire and projectile bounds | Ship fire uses `10 < x < 1014`; projectile anchor uses `0 < x < 1024`, `0 < y < 700`; the separate `y > 690` branch is target-loop dependent. Do not equate any of these with the decorative viewport boundary. (`888888.cpp:226-353,608-627,844-908`; `weapon.cpp:49-52`.) |
| AI rally positions | General rally X is in `[0,1024)` and Y in `[200,600)`. Near-edge chase breaks use Y thresholds 50 and 550 and their own rally bands; nearby X samples are not clamped. (`EnemyAI.cpp:63-73,163-195`.) |
| Winner flyout | Starts at `x = -100`, `y = 100 + 50 * slot`; completion checks all ships at `x >= 1024` in the original slot order. (`888888.cpp:631-649,980-992`.) |

For presentation, fit the arena uniformly with `min(availableWidth / 1024, availableHeight / 768)`. Godot maps drawing and any arena pointer input through the corresponding transform; resizing changes that transform and UI layout, not the arena configuration. Clip arena drawing to the fitted region so offscreen wrap margins and the winner flyout do not become visible combat space in Modern. Treat quality independently of layout and simulation.

## Acceptance criteria

- Replay identical initial state, per-tick inputs and controlled RNG. Compare Core state and outcomes across **Classic and Modern**, display resolutions and aspect ratios, rendering frame rates, live resizing, fullscreen/windowed switching, and graphics quality. Presentation changes must not reset the round, advance extra steps or consume Core RNG.
- Check uniform scaling, clipping, pivots, HUD legibility and input mapping at Full HD, QHD, 4K, ultrawide, 720p and Steam Deck 800p. Test in-place mode switches and resize during gameplay. Native-resolution presentation must not change sprite geometry, collisions, animation timing or the 60 Hz simulation.
- Use Core regression tests for original arena boundary semantics and deterministic replay, and Godot integration checks for presentation transitions and coordinate mapping. Compare replays by tick, not by render frame.
