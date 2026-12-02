# ADR-003: Input independence and future multiplayer

**Status:** Accepted by the developer  
**Date:** 2026-12-02

## Context

The initial migration preserves local multiplayer. The [gameplay specification](../gameplay-specification.md#players-ships-and-flight) defines six ship slots: slots 0–3 can be human and otherwise use AI; slots 4–5 always use AI. Future controller and online features should not require gameplay rules to know which device or peer supplied a command.

## Decision

- Keep physical input in Godot. Basic keyboard and gamepad mappings feed the same engine-neutral gameplay commands for a given pilot slot. Core receives no device IDs, key codes, peer IDs, or Godot types. Keep original local play and stable slot order.
- Keep AI in Core. AI decisions use the same gameplay intent vocabulary (steer and fire) but remain at their original update points. Do not collect AI commands alongside human commands at the start of the tick: that would change when AI observes and acts on game state.
- Use stable simulation identifiers. A pilot is identified by its slot within a session; a ship by its slot within a round; a projectile slot by its owner ship and weapon slot within that round. Respawn and projectile reuse do not reassign those slots. Include round identity when referring to entities across rounds, and do not confuse a reusable slot with a unique firing occurrence.
- Number fixed 60 Hz simulation steps explicitly, with a round identity to distinguish tick sequences across rounds. Keep the step index separate from gameplay counters and from display frames. Record initial state, tick-indexed commands and control edges, and controlled RNG inputs for reproducible tests.
- Keep gameplay state explicit and independent of nodes, devices, clocks, and render callbacks. Expose read-only presentation values and ordered events. A future restorable snapshot would also need internal state that affects subsequent steps, such as stored bounds, timers, pending AI decisions, and RNG state; a render snapshot is not a sync format.

These decisions complement [ADR-001](ADR-001-fixed-simulation-timestep.md) and [ADR-002](ADR-002-resolution-independent-rendering.md). They make replay and future state synchronisation easier to design; they do not guarantee cross-platform bitwise determinism or commit the project to a network model.

## Deferred

Future controller work can add custom mappings, controller assignment and hot-plugging, per-player profiles, and haptics in the platform adapter. A future multiplayer phase can evaluate LAN and internet play, private lobbies, mixed local/online play, cross-platform play, and client prediction, interpolation, or rollback. The authority model, protocol, transport, and state format remain undecided.

Do not select or install networking libraries or add networking-specific interfaces, network or synchronisation protocols, runtime replay serialization, matchmaking, dedicated servers, rollback, or advanced controller management during the initial migration. See the [target architecture](../target-architecture.md), [migration roadmap](../migration-roadmap.md), and [testing strategy](../testing-strategy.md).
