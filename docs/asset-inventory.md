# Legacy asset inventory: Phase 1D

## Scope and measurements

This report records the completed read-only analysis of `.legacy-reference/`. Sizes are exact bytes; dimensions and audio properties come from file metadata. Runtime use was traced through asset names, constructors, and draw/play calls. Source-referenced does not necessarily mean displayed or played. No original executable or Godot import was run.

`Assignment4/Data/` contains **61 BMP, 23 JPEG, 18 WAV, and one `Thumbs.db`** (149,860,465 bytes). Of these, **34 BMP, 16 JPEG, and 15 WAV** are source-referenced (132,137,297 bytes). The remaining **27 BMP, 7 JPEG, and 3 WAV** have no discovered runtime reference. Exclude `Thumbs.db`. All 61 BMPs are uncompressed 24-bit; all 18 WAVs have PCM format tag 1.

## Runtime images and fonts

Asset paths are relative to `.legacy-reference/Assignment4/Data/`; spelling matches disk. Code references are relative to `.legacy-reference/Assignment4/`.

| Asset or group | Dimensions; bytes | Use and source |
|---|---|---|
| `a.bmp`, `x.bmp`, `falconNEW.bmp`, `tie.bmp`, `btie.bmp`, `ntie.bmp`, `shuttle.bmp` | BMP 1024 × 64; 196,664 each | Ship banks in ship-ID order. Seventeen horizontal **60 × 45** regions at `(60 × frame, 0)`, frames 0–16; neutral 8, left steps down, right steps up. `888888.cpp:34–169,479,732–755`. |
| `redLaz.bmp`, `greenLaz.bmp`, `yellowLaz.bmp`, `blueLaz.bmp`, `purpleLaz.bmp` | BMP 32 × 16; 1,592 each | Single rotated projectile. Slots 0–5 select red, green, yellow, blue, purple, yellow. `Rebel_Ship.cpp:37–63`; `888888.cpp:411–417`. |
| `Explosion256x2048.bmp` | BMP **2048 × 256**; 1,572,920 | Filename reverses measured dimensions. Twenty-four **128 × 128** cells: first 12 in row 0, next 12 in row 1, left to right. Remaining columns are not indexed. `888888.cpp:18,399–407,760–772`. |
| `particle.bmp` | BMP 256 × 64; 49,208 | 16 × 16 cells: hit spark `(0,0)`; one burst region per slot at `(16 × slot,48)`; animated strip at `(16 × (frame % 12),32)`. Respective draw sizes are 0.5, 0.5 and 0.8 times current particle dimensions. `888888.cpp:114–116,469–495`. |
| `shield.bmp`; `exhaust.bmp` | BMP 64 × 64, 12,344; BMP 16 × 16, 824 | Shield draws at `(ship.x, ship.y−8)` on even counter values during launch. Exhaust loads but its draw call is commented out. The commented 32 × 64 region does not fit the disk image; it is not a shipped animation. `888888.cpp:19–20,499–504`. |
| `playerBackground.bmp`; procedural stars | BMP 1024 × 128; 393,272. No star image. | Top 1024 × 84 pixels form the bottom strip at `y=684`. Sixty procedural line stars over a black clear form the background; the strip draws over the stars. `888888.h:21–23`; `888888.cpp:17,23–25,359–395,567–584`. |
| `JDTPresent.bmp`, `blasterDuel.bmp` | BMP 1024 × 1024; 3,145,782 each | Introduction loads `JDTPresent.bmp` in both first and second slots, then shows `blasterDuel.bmp`. Drawn at `(0,0)`, clipped by the back buffer rather than resized. `UC_A2_states.cpp:11–65`; `UC/UC_UtilsV2.cpp:73–107`. |
| `interface.bmp`, `help.bmp`, `settings.bmp` | BMP 1024 × 1024; 3,145,782 each | Main menu, help, settings. Menu/help use opaque full-texture blits clipped to screen; settings uses an explicit upper 1024 × 768 region. Gameplay help also blits opaque despite loading with alpha 150. `UC_A2_states.cpp:71–101,243–273`; `888888.cpp:21,359–369`. |
| `7ShipsEnabled.jpg`, `7ShipsDisabled.jpg` | JPEG 2048 × 128; 72,545 / 53,320 | Seven 171 × 128 source cells at `x=171 × (shipId−1)`. Enabled is the centre selection; disabled is loaded twice for left/right neighbours. Four selection quadrants use 512-pixel horizontal and 384-pixel vertical offsets. `UC_A2_states.cpp:451–464,540–542,618–620,696–698,818–820`. |
| `Awing1.jpg`, `Xwing2.jpg`, `Solo3.jpg`, `Tie4.jpg`, `BTie5.jpg`, `NTie6.jpg`, `Shuttle7.jpg` | JPEG 512 × 256; respectively 60,763 / 106,704 / 101,135 / 102,519 / 97,861 / 103,465 / 85,862 | Ship information cards in ship-ID order. First 512 × 213 drawn opaque. `UC_A2_states.cpp:466–479,832–838`. |
| `SelectedAwing.jpg`, `SelectedXwing.jpg`, `SelectedFalcon.jpg`, `SelectedTie.jpg`, `SelectedBTie.jpg`, `SelectedNTie.jpg`, `SelectedShuttle.jpg` | JPEG 512 × 512; respectively 64,384 / 57,943 / 77,365 / 61,369 / 60,551 / 54,424 / 52,462 | Selected-ship panels in ship-ID order; draw the top 512 × 384 with transparency. `UC_A2_states.cpp:481–760,824–830`. |
| `cursor.bmp`; `space.bmp` | BMP 32 × 32, 3,126; BMP 512 × 64, 98,358 | Keyed cursor at mouse coordinates. Selection prompt draws an opaque 320 × 64 crop at `(360,352)`. `UC_A2_states.cpp:89,101,269,789–822,1485,1669`. |
| `frame.bmp`, `black.bmp`, `frame2.bmp`, `Up.bmp`, `Down.bmp` | BMP 64 × 256, 49,208; 512 × 64, 98,358; 512 × 256, 393,272; 32 × 32, 3,128 each for arrows | Menu panels/buttons, settings frame, back button and arrows. GUI scales textures to control bounds. `UC_A2_states.cpp:105–136,271–316`; `UC/UC_gui.cpp:162–179,276–285`. |
| `frame1.bmp`, `edit1.bmp`, `BackFrame.bmp`, `Next.bmp`, `Quit.bmp` | BMP 256 × 128, 98,360 (`frame1`, `BackFrame`); 256 × 32, 24,632 (`edit1`); 128 × 32, 12,344 each (`Next`, `Quit`) | Selection panels and name editor; round/league results panel and buttons. `UC_A2_states.cpp:844–908,1487–1499,1671–1678`. |

No font files are bundled. The program requests Windows `LOGFONT` faces **Times New Roman (height 16), Arial (22), and Courier New (18)** for styles 1–3. Scores and standings use style 3; editor style 0 falls back to style 1. `LOGFONT` height is not a guaranteed Godot font-size match. (`UC/UC_UtilsV2.cpp:28–38,486–529,756–768`; `UC/UC_gui.cpp:328–334`; `888888.cpp:506–546`.)

## Audio

All rows are PCM WAV. Properties are `sample rate / channels / bits`; durations are rounded to milliseconds.

| Files | Bytes; audio properties; duration | Role and source |
|---|---|---|
| `Intro.wav` | 27,878,444; 32,000 / 2 / 16; 217.800 s | One-shot on **main menu and settings entry**, not splash. Stops on exit and restarts on entry. `UC_A2_states.cpp:143–155,320–333`. |
| `duelOfTheFates.wav` | 31,861,804; 32,000 / 2 / 16; 248.920 s | Loops on pilot selection; stops on exit. `UC_A2_states.cpp:918–920,959–963`. |
| `CANTINA.wav` | 2,419,280; 22,050 / 1 / 8; 109.716 s | Loops on round results. `UC_A2_states.cpp:1516–1526`. |
| `VICTCEL.wav` | 47,431,724; 32,000 / 2 / 16; 370.560 s | Loops on league results. `UC_A2_states.cpp:1695–1706`. |
| `electroBang.wav` | 196,904; 32,000 / 2 / 16; 1.538 s | Pilot name confirmation. `UC_A2_states.cpp:918,984–1038`. |
| `explosion2.wav`; `laugh.wav` | 139,592; 32,000 / 2 / 16; 1.090 s. 182,204; 44,100 / 1 / 16; 2.065 s. | Shared round explosion voice for crashes, kills and ship contact; laugh at qualifying victory. `888888.cpp:29–30,172–178,662,860,882,915`. |
| `x-wing.wav`; `tlaunch.wav`; `tlaunch2.wav` | 57,257; 22,050 / 1 / 8; 2.595 s. 259,108; 32,000 / 2 / 16; 2.024 s. 233,356; 32,000 / 2 / 16; 1.823 s. | Launch effects, one buffer per ship. `888888.cpp:34–169,683–693`; `Rebel_Ship.cpp:67–72`. |
| `lazer1.wav`, `lazer2.wav`, `lazer3.wav`, `tlaser.wav`, `xlaser.wav` | All 32,000 / 2 / 16. Bytes: 53,180 / 31,860 / 32,044 / 66,732 / 44,432. Durations: 0.415 / 0.249 / 0.250 / 0.521 / 0.347 s. | Restart the ship's own laser buffer on accepted fire. `888888.cpp:34–169`; `Rebel_Ship.cpp:128–170`. |
| `THEME.wav`; `tlaser2.wav`; `xlaunch2.wav` | 4,326,561; 22,050 / 1 / 8; 196.214 s. 41,504; 32,000 / 2 / 16; 0.324 s. 348,204; 32,000 / 2 / 16; 2.720 s. | No discovered runtime reference. |

Launch/fire pairs: A-wing `x-wing`/`lazer1`; X-wing and Falcon `x-wing`/`xlaser`; TIE and New TIE `tlaunch2`/`lazer2`; TIE Bomber `tlaunch`/`lazer3`; selectable Shuttle `tlaunch2`/`tlaser`. The default **AI Shuttle uses `lazer2`**. No gameplay music was found. (`888888.cpp:34–169`.)

## Supporting and unused media

No runtime source reference was found for these `Assignment4/Data/` images:

| Group | Files and metadata |
|---|---|
| Alternate ship art | `b.bmp`, `falcon.bmp`, `falcon1024x64s45 copy.bmp`, `falcon1024x64s45.bmp`, `topSmall.bmp` (1024 × 64, 196,662–196,664 each); `falcon2048x128.bmp` (2048 × 128, 786,488); `BTie5.bmp`, `Xwing2.bmp` (512 × 256, 393,272 each). |
| Alternate effects | `Explosion.bmp` (2048 × 64, 393,272), `Explosion2x256.bmp` (3072 × 512, 4,718,648), `exhaust1.bmp`, `exhaust2.bmp` (32 × 32, 3,128 each), `hit.bmp` (256 × 32, 24,630), `nparticle.bmp` (512 × 32, 49,208), `particle.JPG` (16 × 16, 707), `orangeLaz.bmp` and `test.bmp` through `test4.bmp` (32 × 16, 1,592 each), `tes4.bmp` (32 × 32, 3,128). |
| Alternate backgrounds and interface | `back.bmp`, `MainFrame.bmp` (1024 × 768, 2,359,352 each); `button.bmp`, `button.jpg` (32 × 32, 3,128 / 2,030); `ButtonFrame.bmp` (256 × 256, 196,664); `edit.bmp` (64 × 32, 6,198), `edit1.jpg` (256 × 32, 11,843), `frame.jpg` (64 × 128, 2,272), `new.bmp` (1024 × 45, 138,296), `startGame.bmp` (128 × 128, 49,208), `State1a.jpg` through `State1c.jpg` (1024 × 768, 19,274–19,357 each). |

`.legacy-reference/Other/` holds **651 files / 519,742,669 bytes**, not loaded by the shipped source. Aggregate bytes include local notices and archives. Dimensions of editable files are not proof of their lineage to the runtime bitmaps.

| Group under `Other/` | Files; bytes | Editable/source material |
|---|---:|---|
| `3dScenes/Awing/` | 29; 9,633,625 | MAX, 3DS, preview images and archive; 17 top-view BMPs at 320 × 240; `Top/Awing.psd` 5440 × 240. |
| `3dScenes/X-wing/` | 59; 87,580,120 | MAX, 3DS, previews, archive, two 17-frame 800 × 600 series, PSD films at 13600 × 600. |
| `3dScenes/Falcon/` | 79; 130,403,543 | MAX, four BMP view groups and six PSDs, including `Cement/FalconNewTiny.psd` at 1020 × 45. |
| `3dScenes/Shuttle/`, `TieBomber/`, `TieFighter/`, `TieFighter2/` | 20 / 20 / 26 / 20; 25,563,538 / 7,463,901 / 26,759,257 / 11,802,732 | MAX scenes, 17-frame views in each group (640 × 480 or 320 × 240), and PSD atlases. `TieFighter/` also has 3DS, JPEGs and ZIPs. |
| `3dScenes/Explosions/` | 240; 139,775,851 | MAX source and 9 PSDs, 230 BMPs under dense/particle/smoke/new sequences. Examples: `Particle/particle.psd` 512 × 32, `new/Explosion256.psd` 6144 × 256. Sequences include 640 × 480 and 256 × 256 frames; disk order alone is not runtime frame order. |
| `3dScenes/Destroyer/`, `Ravenclaw/`, `cCruiser/` | One file each; 544,256 / 299,008 / 470,528 | MAX scenes, no discovered runtime path. |
| `Sound/` and `Sound/SoundData/` | 147 / 8; 35,748,598 / 43,697,712 | 131 MIDI, 15 WAV, 5 MP3, 1 AU, 1 BAP, 2 ZIP. Inspected WAVs range from 5,500 Hz mono unsigned 8-bit to 32,000 Hz stereo signed 16-bit. No runtime source loads these paths. `001_CANTINA2.wav` and `001_THEME.wav` match the corresponding `Data/` WAVs byte-for-byte. |

See [asset migration](asset-migration.md) and the [rights register](asset-rights-register.md) before any reuse.
