# Asset migration: Phase 1D

This plan follows [ADR-002](decisions/ADR-002-resolution-independent-rendering.md). Use the [legacy inventory](asset-inventory.md) for measurements and references and the [rights register](asset-rights-register.md) for release gates. Phase 1D authorizes documentation, not asset conversion or import.

## Presentation and arena

| Mode | Layout |
|---|---|
| **Modern Widescreen (Option B, default)** | Use spare display area for native-resolution decorative backgrounds, a responsive HUD and player information. Fit and clip the unchanged arena uniformly; spare space is never additional combat space. Adapt the UI when horizontal space is limited. |
| **Classic 4:3 (Option A)** | Preserve the original screen layout and cropping. Pillarbox or letterbox where needed, while rendering at native display resolution. |
| **Expanded Widescreen (Option C)** | Future gameplay mode, not a presentation option or part of this migration. Requires separate arena design, balancing and approval. |

Use Godot **Canvas Items** mode in both initial modes, not a low-resolution render target upscaled to the display. Support Full HD, QHD, 4K, ultrawide, 720p and Steam Deck 800p. For the area allocated to the arena, use a uniform fit of `min(availableWidth / 1024, availableHeight / 768)`. Map arena pointer input through the inverse transform. Resizing, quality changes, fullscreen/windowed transitions and switching presentation must not change the arena, advance extra simulation steps, consume gameplay RNG, or reset gameplay state.

Core owns the single initial **1024 × 768** logical arena and centralised gameplay rules, including asymmetric wrap, crash thresholds, fire and projectile bounds, spawn positions, AI rally bands and winner flyout. These are not inferred from display size, texture size, or decorative bounds. Do not introduce a custom-level framework. Keep fixed **60 Hz** simulation and render-independent timing per [ADR-001](decisions/ADR-001-fixed-simulation-timestep.md).

## Native-resolution artwork

Record source pixel regions, logical draw dimensions, anchors, pivots, and frame order separately. Collision geometry remains in Core. The following **4× artwork targets are not required runtime texture sizes**:

| Asset | Legacy logical cell | Proposed master |
|---|---:|---:|
| Ship bank frame | 60 × 45 | 240 × 180 |
| Projectile | 32 × 16 | 128 × 64 |
| Explosion frame | 128 × 128 | 512 × 512 |
| Particle cell | 16 × 16 | 64 × 64 |
| Launch shield | 64 × 64 | 256 × 256 |

Consider the existing higher-resolution PSDs, MAX scenes and rendered views only after verifying rights and matching camera, silhouette, crop, origin and frame order. A larger editable file or an upscaled bitmap is not proof of a suitable master. Use scalable, redistributable fonts, responsive controls and native-resolution backgrounds. Keep working masters and uncleared assets outside the Godot runtime project and release exports.

## Rendering and import mapping

Legacy references are relative to `.legacy-reference/Assignment4/`.

| Concern | Legacy behaviour and Godot mapping |
|---|---|
| Geometry | The original back buffer clips 1024 × 1024 splash art at 768 pixels; do not fit the entire artwork into a 4:3 rectangle. Replicate Classic crops via explicit texture regions and clipping. (`UC/UC_main.cpp:315–327`; `UC/UC_UtilsV2.cpp:73–107`.) |
| Origins and rotation | Ship top-left anchor has a pivot offset `(30,26)`, projectile `(16,8)`. Use a `Node2D` pivot and region-enabled `Sprite2D`. The legacy helper reverses the sign of its input relative to Godot rotation, so initial unflipped Godot rotations are `heading + 90°` and `heading`. Compare cardinal headings; do not blindly copy the legacy −0.5-pixel vertex offset. (`888888.cpp:411–417,479`; `UC/UC_UtilsV2.cpp:381–395,644–661`.) |
| Atlas regions and timing | Use explicit `Sprite2D` regions or `AtlasTexture` rectangles. Do not divide padded sheets evenly with `hframes/vframes`. Preserve bank, explosion, particle and selection order. The even-counter launch overlay is `shield.bmp`; `exhaust.bmp` is loaded but not drawn. Rendering observes effect state; the explosion busy lifetime that gates crash penalties remains in Core. (`888888.cpp:399–407,469–504,658–679,732–785`.) |
| Colour key and alpha | D3DX loads ARGB with the supplied key, then can replace nonzero alpha. Most keyed art uses opaque black; results backing uses white. Typical alpha bytes: explosion 200, shield 160, menu frame 128, control backgrounds/arrows 160, edit field 150, result backing 128; Settings and selection panel wrappers use 0. Transparent draws use `SRCALPHA/INVSRCALPHA`; opaque paths ignore alpha. Preserve the key and opacity per use rather than making all black pixels transparent. The opaque arena strip passes key value 0, not opaque black. Use lossless RGBA textures for cleared keyed art. Compare keyed JPEG edges for halos. (`UC/UC_surface.cpp:89–155`; `UC/UC_UtilsV2.cpp:97–99,172–184,440–452`; `UC_A2_states.cpp:105–136,271–316,844–908,1487–1499`.) |
| Filtering | D3DX requests one mip level and default load filtering; no explicit sampler override was identified. Legacy runtime sampling remains unverified. Compare nearest, lossless, no-mipmap import as a baseline with linear sampling for rotation and non-integer display scales. Check atlas bleed before choosing padding, region clipping or a filter. (`UC/UC_surface.cpp:99–104`; `UC/UC_UtilsV2.cpp:172–184,228–240,440–452`.) |
| Composition | Black clear → stars → bottom strip → per-slot explosion, bolts, energy/team lines, hit particles, ship, remaining particles, shield, scores/banner. Preserve per-slot overlap order; a global bolts-first pass differs. Classic scores are at `(170 + 162 × slot,730)`, winner at `(450,50)`. Standings columns start at X 200/400/600 and rows at `245 + 70 × i`. Use `CanvasItem` draws or ordered layers and `Control` nodes with scalable fonts and verified baselines. Modern can augment or relocate HUD elements without changing Core. (`888888.cpp:359–559`; `UC_A2_states.cpp:1431–1478,1612–1662`.) |

| Compatibility class | Treatment |
|---|---|
| Directly importable | Unkeyed BMP/JPEG and PCM WAV are format-compatible under the [Godot image](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_images.html) and [audio import](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_audio_samples.html) documentation. Use exact casing. Compatibility is not a successful import test or clearance. |
| Lossless conversion and transparency | Convert cleared keyed art to RGBA PNG if needed. This retains decoded pixels after key processing, not detail already lost by JPEG. Leave unkeyed art in its original format absent a reason to convert. |
| Atlas configuration or extraction | Configure exact cells for bank, explosion, particle and selection art. Extract only if explicit regions are insufficient. Keep PSD/MAX/3DS working files out of the game. |
| Replacement | Prefer original or explicitly licensed artwork, sound and scalable serif/sans/monospace fonts where clearance is absent. Do not copy installed Windows fonts. |
| Additional investigation | MIDI, AU, BAP, archives and unused media are excluded from runtime import. Any future reuse requires independent format and rights review. |

## Audio mapping

Use non-positional `AudioStreamPlayer` voices because the visible DirectSound path does not spatialize them. Use a screen music voice that starts at offset zero and stops on exit: menu/settings are one-shot; selection and both results states loop. Give each ship independent launch and laser voices so shared streams can overlap across ships. An accepted fire restarts that ship's laser. Use one shared explosion voice and one laugh voice per round to match the original buffer layout; do not default to unlimited overlapping copies. The legacy `SetVolume(1/100)` requests are not calibrated loudness: return values are ignored and the descriptor does not request volume control. (`UC/UC_CWave.cpp:41–81,88–145`; `Rebel_Ship.cpp:67–72,150–155,231–236`.)

Use PCM for cleared short effects initially. The four music WAVs total **109,591,252 bytes**; consider Ogg Vorbis for cleared or replacement music after comparing seams, memory use, and audible differences. No conversion was done.

## Runtime structure and open validation

```text
src/BlasterDuelRemastered.Godot/assets/
  ships/
  projectiles/
  effects/
  backgrounds/
  ui/
  audio/
    music/
    sfx/
  fonts/
```

Only cleared runtime derivatives and import settings belong here. The Godot adapter maps ship IDs and gameplay events to resources; Core has no asset paths or Godot dependencies.

**Open:** Asset lineage and licensing, legacy filtering and colour-key edges, pivot/crop/baseline fidelity, music loops and voice overlap still need evidence. Measure texture memory, fill rate, frame time and audio memory on target desktop and handheld hardware before selecting runtime atlas sizes or quality tiers. Compare both modes at the target resolutions and replay identical tick inputs and controlled RNG across display changes to confirm identical Core outcomes. No runtime or performance claims were validated in Phase 1D.
