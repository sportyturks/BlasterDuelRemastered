# Blaster Duel Remastered

## Project objective

Faithfully recreate the original 2003 C++ Blaster Duel game
using Godot and C#, before introducing modern enhancements.

## Original source code

The original repository is located at:

../BlasterDuel

The original repository is strictly READ ONLY.
Never modify, delete, rename or commit files in that repository.
Use the original implementation as the source of truth for
gameplay mechanics.
Use the read-only local `.legacy-reference/` snapshot for source
consultation during migration; do not access the sibling repository.

## Technology stack

- Godot 4.7.2 .NET edition
- C#
- .NET 10 SDK
- .NET 8 target framework
- Godot Compatibility renderer
- xUnit
- Git
- Fedora Linux
- JetBrains Rider

## Architecture

See the approved [target architecture](docs/target-architecture.md),
[migration roadmap](docs/migration-roadmap.md), and
[testing strategy](docs/testing-strategy.md). The
[legacy behaviour register](docs/legacy-behavior-register.md) is the
source of truth for unresolved gameplay-visible changes.

### BlasterDuelRemastered.Core

- Engine-independent gameplay logic.
- No dependencies on Godot or presentation frameworks.
- Contains game rules, simulation, player state, weapons,
  scoring, collision logic and match management.
- Prefer deterministic behaviour where practical.
- Keep gameplay logic independently testable.

### BlasterDuelRemastered.Godot

- References Core.
- Responsible for rendering, audio, user interface, scenes,
  controller input and platform integration.
- Acts as an adapter between the engine and Core.
- Do not duplicate gameplay rules from Core.

### BlasterDuelRemastered.Tests

- References Core.
- Contains unit tests and gameplay regression tests.
- Verify original gameplay behaviour before modernising it.

### Fixed simulation timestep

- Advance gameplay at a fixed 60 Hz (`1/60` second per step) in Core, independent of Godot, wall-clock time, and rendering.
- Schedule Core steps from Godot's physics processing, never from the render loop. Display refresh rate must not alter gameplay speed.
- Preserve legacy gameplay speed and behaviour where practical. In Phases 1B and 1C, analyse tick-dependent movement, acceleration, projectiles, cooldowns, animation, AI, random probabilities, and match timers individually. Account for precision, collision behaviour, and update ordering; do not apply a universal multiplier.
- Keep simulation independently testable and deterministic where practical. See [ADR-001](docs/decisions/ADR-001-fixed-simulation-timestep.md).

### Resolution-independent presentation

- Use native-resolution Godot Canvas Items rendering with uniform scaling. Modern Widescreen (Option B) is the default; Classic (Option A) preserves the 4:3 layout with bars as needed. Both use the same 1024 x 768 logical combat arena. Extra screen space is for Modern backgrounds and HUD, not combat. Support Full HD, QHD, 4K, ultrawide, 720p and Steam Deck 800p.
- Keep display dimensions, presentation mode and graphics quality in Godot, separate from Core's logical arena configuration and gameplay rules. Centralise arena-dependent rules and preserve legacy boundary semantics. Expanded 16:9 combat is future work requiring separate balancing and approval.
- Design for native 4K with high-resolution masters where practical. Treat 4× master sizes as artwork targets, not runtime requirements. Separate texture resolution, logical draw size, anchor, pivot and collision geometry; keep animation and the fixed 60 Hz simulation independent of rendering. Keep working masters and uncleared assets outside the Godot runtime project and release exports.
- For identical tick inputs and controlled RNG, Core outcomes must be invariant across modes, resolutions, frame rates, resize, fullscreen/windowed display and quality settings. See [ADR-002](docs/decisions/ADR-002-resolution-independent-rendering.md).

### Input independence

- Preserve local multiplayer with basic keyboard and gamepad controls, four human-capable slots and AI participation. Godot maps physical devices to tick-based commands; Core keeps stable player, ship and projectile identities, explicit step numbering, controlled RNG and original AI ordering.
- Keep presentation snapshots read-only and isolated from simulation. Use in-memory replay tests without assuming cross-platform bitwise determinism. Advanced controller management, runtime replay serialization and networking are out of scope. See [ADR-003](docs/decisions/ADR-003-input-and-multiplayer.md).

## Development principles

1. Preserve original gameplay before adding new features.
2. Analyse existing C++ behaviour before translating it.
3. Avoid unnecessary abstractions and dependencies.
4. Use modern, readable, strongly typed C#.
5. Prefer composition over unnecessary inheritance.
6. Keep nullable reference types enabled where practical.
7. Avoid Windows-specific APIs.
8. Consider future AOT and console compatibility.
9. Avoid dynamic code generation and unnecessary reflection.
10. Document significant architectural decisions.
11. Do not assume the behaviour of undocumented legacy code.
12. Review asset licensing before redistribution.

## Target platforms

Initial:
- Linux
- Windows
- Steam Deck

Future:
- Nintendo Switch
- Nintendo Switch 2
- macOS

Console support requires separate platform validation.

## AI workflow

- Analyse and plan before implementing major changes.
- Request approval before architectural changes.
- Make small, reviewable changes.
- Do not modify unrelated projects or system configuration.
- Never access credentials or unrelated personal files.
- Never install dependencies without approval.
- Never commit, push or publish without approval.
- Never disable security or sandbox restrictions.
- Report uncertainty rather than invent legacy behaviour.
- Only one AI agent should modify a working tree at a time.

## Validation commands

Run from the repository root:

dotnet build BlasterDuelRemastered.sln

dotnet test BlasterDuelRemastered.sln --no-build

godot --headless \
    --path src/BlasterDuelRemastered.Godot \
    --quit-after 60 \
    res://main.tscn

All applicable validation must pass before a task is complete.

## Current development phase

Phase 1E and M1–M3 are accepted. See [M3 validation and outstanding manual checks](docs/migration-roadmap.md#m3-validation-and-controls).
M4 is pending implementation; do not begin until explicitly authorized.
