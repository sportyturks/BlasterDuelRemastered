# BlasterDuelRemastered - GitHub Copilot Instructions

Read and follow AGENTS.md in the repository root.

## Mandatory architecture

- Core: engine-independent C# gameplay logic.
- Godot: presentation, rendering, audio and input.
- Tests: xUnit gameplay and regression tests.
- Godot and Tests reference Core.
- Core must never reference Godot.
- Keep the simulation at a fixed 60 Hz and independent of rendering ([ADR-001](../docs/decisions/ADR-001-fixed-simulation-timestep.md)).
- Render at native resolution using Godot Canvas Items with uniform scaling. Default to Modern Widescreen (Option B), with extra space for backgrounds and HUD. Classic (Option A) retains the 4:3 layout with bars as needed. Both share the original 1024 x 768 arena. Support Full HD, QHD, 4K, ultrawide, 720p and Steam Deck 800p; presentation, resolution, quality and window size must not affect gameplay.
- Centralise logical arena rules in Core without coupling them to display size or graphics quality. Keep texture resolution, logical sprite dimensions, pivots and collision geometry separate. Expanded arenas are future work requiring separate approval. Follow the asset and deterministic replay requirements in [ADR-002](../docs/decisions/ADR-002-resolution-independent-rendering.md).
- Use scalable UI and fonts and consider high-resolution artwork masters for native 4K. Keep working masters and uncleared assets outside the Godot runtime project and release exports.
- Follow [ADR-003](../docs/decisions/ADR-003-input-and-multiplayer.md): keep device management in Godot and tick-based commands, stable identities, original AI ordering and controlled RNG in Core. Keep presentation snapshots isolated and read-only. Basic local keyboard/gamepad play is in scope; advanced controller management, networking and runtime replay serialization are not.

See the approved [target architecture](../docs/target-architecture.md), [roadmap](../docs/migration-roadmap.md) and [testing strategy](../docs/testing-strategy.md). The [legacy behaviour register](../docs/legacy-behavior-register.md) governs unresolved gameplay-visible changes.

## Legacy migration

The original C++ repository is located at ../BlasterDuel.

Treat the original repository as strictly read-only.
Never modify, rename, delete or commit its files.
Consult only the read-only local `.legacy-reference/` snapshot during migration.

Analyse and document original gameplay before implementing
the C# equivalent.

Do not invent undocumented legacy behaviour.

## Workflow

- Use plan mode for significant changes.
- Obtain approval before implementing migration plans.
- Make small, reviewable changes.
- Do not install dependencies without approval.
- Do not commit or push without approval.
- Preserve cross-platform compatibility.
- Consider future console and AOT compatibility.
- Never bypass sandbox or permission restrictions.

## Validation

dotnet build BlasterDuelRemastered.sln

dotnet test BlasterDuelRemastered.sln --no-build

godot --headless \
    --path src/BlasterDuelRemastered.Godot \
    --quit-after 60 \
    res://main.tscn

## Current phase

Phase 1E and M1–M3 are accepted. See [M3 validation and outstanding manual checks](../docs/migration-roadmap.md#m3-validation-and-controls).
M4 is pending implementation; do not begin until explicitly authorized.
