# Legacy inventory: Phase 1A

## Scope and provenance

This preliminary inventory uses only the local `.legacy-reference/` snapshot, not the original `../BlasterDuel` repository. The snapshot's [`README.md`](../.legacy-reference/README.md) identifies Blaster Duel as a 2003 university assignment. **Legacy Git commit: unknown.** The local snapshot has no `.git` metadata, and the remaster's Git history has no entry for the snapshot path.

The analysis inventoried directories and filenames first, then inspected relevant C++ sources, headers, Visual Studio build definitions, and historical text build logs. It compared runtime asset names against `Assignment4/Data/` without reading binary content. `Other/` holds supporting art and audio material; binary assets, generated build outputs, and IDE metadata were excluded from the source count. No legacy build or executable was run. Legacy file references below are relative to `.legacy-reference/Assignment4/` unless otherwise noted.

## Source inventory and counting methodology

| Directory | Source and header inventory | `.cpp` | `.h` | SLOC |
|---|---|---:|---:|---:|
| `Assignment4/` | `.cpp`/`.h` pairs: `888888`, `Enemy`, `EnemyAI`, `particles`, `Rebel_Ship`, `sprite`, `UC_A2_gameCode`, `UC_A2_Level`, `UC_A2_levelClass`, `UC_A2_states`, `weapon`; header only: `myClass.h` | 11 | 12 | 3,820 |
| `Assignment4/UC/` | `.cpp`/`.h` pairs: `CWave`, `UC_CWave`, `UC_Dir`, `UC_gameClass`, `UC_gui`, `UC_main`, `UC_surface`, `UC_surfList`, `UC_UtilsV2` | 9 | 9 | 2,181 |
| **Total** | | **20** | **21** | **6,001** |

These are all 41 C++ source and header files in the snapshot. They match `Assignment4.vcproj:108-240` when compared case-insensitively. `UC_A2_Level.cpp` is empty but is listed in the project and included in the file count.

| File type | Physical lines | Blank | Comment-only | SLOC |
|---|---:|---:|---:|---:|
| `.cpp` | 6,132 | 798 | 289 | 5,045 |
| `.h` | 1,277 | 257 | 64 | 956 |
| **Total** | **7,409** | **1,055** | **353** | **6,001** |

SLOC counts physical lines containing code after stripping `//` and `/* ... */` comments while preserving string and character literals. Whitespace-only lines are blank; nonblank lines that contain only comments are comment-only. SLOC includes preprocessor directives, code with trailing comments, and final lines without a newline. It does not measure compiled or reachable code.

## Compiler, build system, and entry point

**Microsoft Visual C++ .NET 2003 (VC++ 7.1)** built the game through a Visual Studio solution and `.vcproj` project targeting Win32, with Debug and Release configurations. The solution format is `8.00`, the project format is `7.10`, and the Debug log records `cl.exe`, `link.exe`, and the Visual Studio .NET 2003 Platform SDK path. The project enables Managed Extensions, and the recorded Debug command uses `/clr`. The entry point and platform code inspected use Win32 and DirectX; no separate managed game framework was identified. (`Assignment4.sln:1-16`; `Assignment4.vcproj:2-40,63-83`; `Debug/BuildLog.htm:13-59`.)

**The entry point is `WinMain`** in `UC/UC_main.cpp:56-69`. It creates a window and calls the initialization routine, which sets up Direct3D and sound and constructs `MYCLASS` (`GameCode`). `GameCode::init()` creates the state handlers and enters the introduction. Once initialization succeeds, `WinMain` enters the Win32 message loop. A timer requested at **15 ms** drives `timerTick()`; rendering occurs from the idle branch when requested. The requested interval does not establish an exact fixed simulation rate. (`myClass.h:8-13`; `UC_A2_gameCode.cpp:14-44`; `UC/UC_main.cpp:131-158,209-234,335-350`.)

## Platform libraries and third-party dependencies

| Area | Legacy dependency and evidence |
|---|---|
| Graphics and text | **Direct3D 8 / D3DX 8**, plus `dxerr8` for diagnostics. The game uses a 1024 x 768 back buffer, textured 2D primitives, color-keyed image loading, alpha blending, and D3DX fonts. (`UC/UC_main.cpp:297-327`; `UC/UC_surface.cpp:35-49,102-104`; `UC/UC_UtilsV2.cpp:178-191,756-768`.) |
| Audio | **DirectSound 8** for sound buffers and playback; **WinMM** multimedia I/O for loading WAV data. `CWave` and `UC_CWave` ship as source. (`UC/UC_main.cpp:242-255`; `UC/CWave.cpp:39`; `UC/UC_CWave.cpp:53`.) |
| Input | **DirectInput 8** for the foreground-exclusive system mouse; **Win32 keyboard messages and virtual-key codes** for keyboard input. No controller API was identified. (`UC/UC_main.cpp:139-160,260-287`; `UC_A2_states.cpp:207`.) |
| Platform services | **Win32** window creation, focus handling, message dispatch, timers, and dialogs; Windows-specific asset paths. (`UC/UC_main.cpp:94-235,346,383-384`; `myClass.h:13`; `UC/UC_Dir.cpp:9-21`.) |

The Debug linker explicitly lists `d3d8.lib`, `d3dx8.lib`, `dxerr8.lib`, `winmm.lib`, `dsound.lib`, `dinput8.lib`, and `dxguid.lib` in addition to Windows system libraries. Beyond Microsoft's compiler/runtime and Windows/DirectX SDKs, no separately linked third-party code dependency was identified. The bundled `UC/` code does not require a separate package in the recorded build; that does not establish its provenance or redistribution rights. (`Assignment4.vcproj:35-40`; `Debug/BuildLog.htm:23`.)

## Missing dependencies, blockers, and unresolved findings

| Finding | Impact or outstanding verification |
|---|---|
| **The legacy build is not self-contained.** The required SDK headers and import libraries are external. Debug records a historical success but uses machine-specific absolute include paths. Release lacks the corresponding include and linker settings in the checked-in project. Its historical log reports 10 missing-header errors. The cited headers, including `UC_surfList.h` and `myClass.h`, are present in the snapshot; the errors show a search-path problem, not missing game source. (`Assignment4.vcproj:24-37,63-83`; `Debug/BuildLog.htm:50-59`; `Release/BuildLog.htm:43-85`.) | A clean legacy rebuild remains unverified. These constraints do not require adding DirectX to the remaster. |
| **Windows path assumptions mask case mismatches.** The project uses `Uc\` for the on-disk `UC/` directory, and source includes differ in case. Runtime loading uses an absolute `MYDIR` path. Of 65 distinct literal asset filenames scanned (excluding two filename format strings), 56 matched exactly and nine matched only case-insensitively, including `intro.wav` vs. `Intro.wav` and `cantina.wav` vs. `CANTINA.wav`. No literal filename was confirmed missing. (`Assignment4.vcproj:117`; `UC/CWave.cpp:6`; `myClass.h:13`; `UC/UC_Dir.cpp:9-35`; `UC_A2_states.cpp:143,1516`.) | Use project-relative resource paths with exact casing. Full runtime asset coverage and decoder compatibility remain unverified; the scan compared filenames, not binary contents. |
| **Redistribution rights are unverified.** No top-level license was found in the snapshot, and code references assets such as `duelOfTheFates.wav` and `cantina.wav`. (`.legacy-reference/README.md`; `UC_A2_states.cpp:918-919,1516`.) | Confirm code and asset provenance and permissions before redistribution. Asset presence is not permission to ship. |

## Initial migration feasibility

**Feasible as a source-based port, not a direct build conversion.** The existing Godot project references Core, targets `net8.0` for desktop, and specifies `Godot.NET.Sdk/4.7.2`. The Godot project selects the Compatibility renderer, and the xUnit project already references Core. (Repository-relative: `src/BlasterDuelRemastered.Godot/BlasterDuelRemastered.Godot.csproj:1-7`; `src/BlasterDuelRemastered.Godot/project.godot:34-35`; `tests/BlasterDuelRemastered.Tests/BlasterDuelRemastered.Tests.csproj:14-26`.)

The main extraction point is `u888888_class`, which combines input handling, rendering, movement, ticks, collisions, and results (`888888.cpp:226,359,587,714,820-835,965`). Keep simulation and match rules in **Core**, map rendering, audio, input, and UI to **Godot**, and capture original behavior in **Tests**. Fidelity work should establish tick and input ordering, numeric and random behavior, viewport and sprite compositing, and audio timing before treating replacements as equivalent. The source supports this split, but runtime parity and target-platform behavior remain unverified.
