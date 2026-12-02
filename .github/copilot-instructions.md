# BlasterDuelRemastered - GitHub Copilot Instructions

Read and follow AGENTS.md in the repository root.

## Mandatory architecture

- Core: engine-independent C# gameplay logic.
- Godot: presentation, rendering, audio and input.
- Tests: xUnit gameplay and regression tests.
- Godot and Tests reference Core.
- Core must never reference Godot.

## Legacy migration

The original C++ repository is located at ../BlasterDuel.

Treat the original repository as strictly read-only.
Never modify, rename, delete or commit its files.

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

Legacy source analysis only.
Gameplay implementation requires developer approval.
