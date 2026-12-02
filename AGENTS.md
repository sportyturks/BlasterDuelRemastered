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

Phase 0: Development environment and legacy source analysis.

Do not begin gameplay implementation until the original
architecture, dependencies, assets and game mechanics have
been documented and the migration plan has been approved.
