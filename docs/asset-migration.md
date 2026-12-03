# Asset migration: Phase 1D

This plan follows [ADR-002](decisions/ADR-002-resolution-independent-rendering.md). Use the [legacy inventory](asset-inventory.md) for measurements and references and the [rights register](asset-rights-register.md) for release gates. Phase 1D authorizes documentation, not asset conversion or import.

## Presentation and arena

| Mode | Layout |
|---|---|
| **Modern Widescreen (Option B, default)** | Fit the unchanged arena uniformly. The background continues into the horizontal margins and the viewport can show sprite overhang there, but the margins are not additional combat space. Keep the HUD clear of the horizontal wrap area where space permits. |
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

M4.5D uses independent Godot `AudioStreamPlayer` launch and laser voices per ship, with shared WAV resources and same-ship laser restart. Legacy slot pairs 1–6 are `x-wing/xlaser`, `x-wing/xlaser`, `tlaunch2/lazer2`, `tlaunch2/lazer2`, `tlaunch/lazer3`, and `x-wing/lazer1` (all `.wav`), independent of F7 artwork. `tlaser.wav` is recognised and cached if present, but is not assigned in this six-slot mapping. A bounded four-voice explosion pool replaces the original single shared voice. Per-voice stereo panning is based on logical arena X and limited to ±0.28; gain leaves headroom for all 16 voices. The original `SetVolume(1/100)` requests are not calibrated loudness (`UC/UC_CWave.cpp:41–81,88–145`; `Rebel_Ship.cpp:67–72,150–155,231–236`).

Use `--legacy-audio=/absolute/external/directory` after Godot's `--` **only** for WAVs authorised for local playback. No audio is loaded by default. Names are case-sensitive; missing, unreadable, or unsupported clips warn once per file and remain silent. PCM is loaded without normalisation, trimming, resampling, downmixing, or compression; original files are not changed. `--sfx-volume=80` is the default (0–100), and `--no-audio` disables audio independently. `--rumble-strength=100` is the default (0–100); `--no-vibration` disables haptics independently. No replacement sounds, music, victory laugh, or menu confirmation were added.

Use PCM for cleared short effects initially. The four music WAVs total **109,591,252 bytes**; consider Ogg Vorbis for cleared or replacement music after comparing seams, memory use, and audible differences. No conversion was done.

The loader restores a missing alignment byte after an odd-length final PCM data chunk in memory. This fixes the Godot seek error for `x-wing.wav` without changing the PCM samples or the source file.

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

## M4.5A HD banking proof of concept

From the repository root, using the existing Python, Pillow and NumPy:

```sh
dotnet build BlasterDuelRemastered.sln
preview_dir="$(mktemp -d)"
python tools/ship_atlas.py --output "$preview_dir"
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- "--hd-atlas=$preview_dir/ship-atlas.png"
```

Press **F7** to toggle P1's art in the debug host without resetting the round. Missing or invalid PNGs keep the procedural hull. The loader reads an external file at runtime, does not create import resources, and is disabled in release builds. The converter produces a straight-alpha 1240 × 752 PNG plus light/dark proof sheets. It preserves the full 800 × 600 canvas, downsamples through premultiplied alpha to 240 × 180, dilates edge RGB into transparent pixels, and extrudes each frame by four pixels into its 248 × 188 slot. The 5 × 4 grid has three unused slots. Godot samples explicit regions with linear filtering and no mipmaps. HD pivot `(120,104)` maps to `(30,26)` or `(18,15.6)` from the visual upper-left; its world position, collision bounds and projectile geometry are unchanged.

The default conversion generates original synthetic art. **Do not use the Top2 renders without documented local authorization.** Once authorized, pass `--source` with the Top2 BMP directory or flattened `TopXwing2.psd`, and `--authorization-record` with the local permission record. The converter checks that a record is present, not that it grants the required rights. Input order is `Left8…Left1`, `Center`, `Right1…Right8`; this matches the flattened PSD tiles and runtime `Data/x.bmp` poses. Exact historical roll angles remain unverified. If no source alpha is available, the converter removes only exact black connected to the outside, leaving enclosed dark pixels intact. Mixed edge pixels from a baked matte and black pixels connected to the background may still need a corrected source matte; review the proof sheets before use. Keep the inputs and all uncleared derivatives outside Git, the Godot project, shared builds and export packages.

Core advances the bank index from applied steering with left priority at the mapped `%4` gates (`4, 8, 11, 15, 18, 22, 26, 28, 32…`) in the shared legacy counter phase, resets it to 8, and exposes it in the ship snapshot. In the combat smoke, pass `--expect-hd` alongside a valid `--hd-atlas` path to exercise preview and fallback toggles, layout changes, both scales and pivot/region checks. Repeat with `--max-fps 30` before `--path` and compare the emitted trace hashes. Headless checks do not replace visual acceptance of the sprite, edge filtering or real-display alignment.

## M4.5B original preview designs

```sh
dotnet build BlasterDuelRemastered.sln
preview_dir="$(mktemp -d)"
python -B tools/ship_atlas.py --designs --output "$preview_dir"
godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- "--hd-designs=$preview_dir"
```

In the debug host, **F7** cycles P1 through Procedural, Light Interceptor, Medium Fighter, and Advanced Fighter. An unavailable atlas falls back independently without skipping the selection; the HUD reports the fallback. No round restart, gameplay selection, or asset import is involved. F2 switches layouts; F4 switches geometry on restart. The existing external `--hd-atlas` option remains available for single-atlas proofs.

The original designs use a slim teal hull with bright twin engines, broad amber armor with a blunt forward profile, and violet swept fins with cyan accents, respectively. Their authored roll poses are not historical angles. The three atlases and six light/dark proof sheets are generated outside the repository. Each atlas uses the original 17-frame order, 240 × 180 regions, and `(120,104)` pivot.

Run `python -B tools/test_ship_designs.py` to check frame order, padding and distinct compact silhouettes. For the full set in Godot, add `--combat-smoke --expect-hd-set` after `--` alongside `--hd-designs`. This replays the same combat script under all four art selections in both geometry presets, compares banking and full gameplay snapshots, and checks switching art without mutating state.

### Six-ship reference fleet

Run `python -B tools/heavy_fighter_preview.py --reference "/path/to/Heavy Fighter.webp" --output "/path/to/new/external-review-dir"` with the supplied 1448 × 1086 olive Heavy Fighter reference. The converter uses a traced armor matte and a separate color-keyed exhaust layer, then projects the reference pixels over a fixed depth relief and reuses the shared packer. It generates 17 RGBA frames, one atlas, a labeled contact sheet, and light/dark proofs. The roll range is ±34° in 4.25° increments, an artistic choice rather than recovered legacy angles. The projection preserves baked lighting and cannot reveal genuinely unseen surfaces.

Generate the full fleet with `python -B tools/heavy_fighter_preview.py --references "/path/to/supplied-webps" --output "/path/to/new/external-review-dir"`. Each design uses its own traced matte, and the Strike Fighter is rotated nose-up. Keep the references and generated preview files external to the project.

After building, run `godot --path src/BlasterDuelRemastered.Godot res://main.tscn -- "--reference-fleet=/path/to/external-review-dir"`. Slots start as Heavy, Strike, Stealth, Experimental, Advanced, and Vanguard. F7 cycles P1 through those designs and the procedural hull without restarting. Missing atlases fall back per slot. Both geometry presets draw the artwork around the same pivot; procedural hulls and gameplay geometry are unchanged. The single-ship `--heavy-fighter-atlas` path remains available.

For animated exhaust, regenerate into a new local directory with `--separate-exhaust`. Keep each generated `.exhaust.csv` next to its matching hull-only atlas: it stores the two outlet positions and directions projected in each of the 17 bank poses. The preview draws a separate plume behind the hull at those outlets. Older atlases without a companion file retain their baked glow. The new reference draw scale defaults to `1.29` (about 12% larger than the previous `1.15`); pass `--hd-scale=1.25` after Godot's `--` to tune it. This setting changes artwork and exhaust only.

### Portable fleet proposal (approval pending)

The M4.5B fleet is accepted and intentionally remains external. Permanent project-relative storage, packaging, and redistribution are deferred. The preview decodes external PNGs and reads outlet CSVs from the filesystem. The session directory is only a launch argument, not a path embedded in the game. Keep using `--reference-fleet`; missing assets still fall back to procedural art.

After approval, put the six hull-only PNGs and their six matching `*.exhaust.csv` files in `src/BlasterDuelRemastered.Godot/assets/ships/reference-fleet/`. Prefer the explicit CLI override when supplied; otherwise use this project-relative fleet automatically. Load the packaged textures as Godot `Texture2D` resources (lossless, no mipmaps, linear sampling) and read the outlet tables with Godot `FileAccess`. Keep the external PNG loader for overrides and keep `--hd-scale` independent. Include the CSVs in export filters and verify a packed export without any external art paths. A missing or invalid atlas should fall back per ship; invalid outlet metadata should disable that ship's exhaust without affecting its hull.

Recommend committing just those twelve runtime files plus the converter, traced mattes and a provenance record. The exhaust texture is generated at runtime, so it needs no separate image. Keep the six authoritative WebPs in a separately managed source set with filenames, hashes and permission records; add them to a dedicated non-exported source-art directory in Git only if storing and redistributing those masters is explicitly permitted. The converter's `--references … --separate-exhaust` path reproduces the runtime set. Do not commit individual frames, contact sheets, transparency proofs, duplicates, or anything from the legacy snapshot. Preview approval is not distribution clearance: record authorship, licence or permission, redistribution and derivative terms, and attribution before adding either sources or derivatives to Git.

## M4.5C procedural combat effects

The current implementation and visual settings are developer-accepted as the baseline. Further cosmetic refinements and visual balancing are deferred to M8; see the [testing limitations](testing-strategy.md#m45c-combat-effects-validation).

The Compatibility renderer uses two reusable procedural alpha textures and CanvasItem draw commands for the laser core, glows, smoke, and layered fireball, plus line and arc draws for sparks, ripples and the shockwave. Lighting is a soft colour overlay, not dynamic hull shading. No artwork was regenerated or added. The existing exhaust plume and banked outlet transforms are unchanged; enhanced mode adds a soft halo and moves the whole exhaust with the recoiling hull.

Enhanced laser colours are fixed by player slot (blue, green, red, purple, yellow, orange), independent of the selected ship artwork, and carry through to muzzle flashes and impacts. A soft moving light spill and a faint electrical arc travel with each bolt. Explosions open with a bright white flash and warm halo. Sparks vary in count, colour, speed, size and lifetime using cosmetic randomness. White and orange dominate, with some thin, fast neon streaks featuring white tips and orange, amber, cyan or pink halos. Small dark-grey fragments spread out and tumble along gently curving paths, fading at staggered times up to five seconds after the blast.

`CombatVisualSettings.cs` records the accepted defaults: laser length `1.25×`, width `0.48×`, glow `0.55`; damage smoke density `0.55`; recoil `5` logical units over `0.15 s`; rumble `4` units over `0.30 s`. Physical knockback is not implemented. Add `--no-enhanced-effects` or `--no-screen-shake` after Godot's `--` to disable each independently. Use both to compare against M4.5B visuals; the approved four-hit combat rules still apply. Existing `--reference-fleet` and `--hd-scale` usage is unchanged.

Enhanced mode replaces health lines and the HUD energy readout with damage flames and smoke. Healthy ships show neither. From full health, the first, second, and third projectile hits leave 75, 50, and 25 energy. The first leaves a small flame and a thin trail; the second and third have distinctly longer, wider flames and progressively larger, denser, longer-lasting smoke. The fourth hit triggers the destruction fireball; respawned ships start clean.

When two ships collide, their single shared explosion uses the same animation as a projectile kill at twice the visual size and twice the spark, smoke, and debris counts, subject to the existing particle cap.

Effects consume each ordered Core event list once per physics callback and age in elapsed seconds from Godot's physics delta, so batched callbacks do not skip or replay events. The muzzle flash and visible bolt start at the ship's presentation pivot using its pre-turn heading; the bolt blends back to the Core path over its first few moves without changing the firing origin or hitbox. Impact sparks use Core's legacy hit-emitter location (not an exact surface contact point) and the previous projectile heading; a shot with no prior active snapshot uses the shooter's pre-turn heading. Only explosion activations start a blast. Detached smoke and debris persist in arena space while attached effects reset on destruction, relaunch or wrap. Shake offsets draw coordinates only; the fixed background, clip, text, HUD and coordinate mapping are not moved.
