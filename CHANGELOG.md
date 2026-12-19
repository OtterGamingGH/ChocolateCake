# ChocolateCake 01.08 for PS Vita

Install the VPK over ChocolateCake 01.07 with VitaShell and keep the existing data under `ux0:data/Evolved`. The system requirements from 01.07 still apply.

Single Player now opens Cure Mode, Official Scenarios, Speed Run and Special Plagues. The release includes eight Cure outbreaks and 36 other official scenario definitions. Special Plagues includes Neurax Worm, Necroa Virus, Simian Flu and Shadow Plague. The title menu hides Multiplayer and Stats and Leaderboards.

Move the right stick vertically, pinch, or use the map's plus and minus controls to zoom. The camera draws perspective terrain with a moving ocean and clouds. Square opens the evolution grid. In Cure Mode, select a headquarters, fund initiatives and open the field actions with L.

Trophies opens the in-game achievement catalog. Supported unlocks persist locally. Native PlayStation trophies remain unavailable. Secondary menus use Vita layouts. The audio mixer and campaign flows were tested on a host computer. Playback and rendering on a physical Vita still need confirmation.

## Archived reference from 01.07

# ChocolateCake 01.07

This build targets the original Classic campaign on PS Vita. It adds the anchored gameplay HUD, touchscreen input and local saves. The VPK includes its new media. Existing data stays under `ux0:data/Evolved`.

## Before and after

Every figure below is **host-measured**. Graphics measurements used the managed player on Linux Mono and Mesa llvmpipe at 960 × 544. The same controller trace idled on the animated Classic preview, started a campaign and selected 3×. The table uses the third and sixth 60-poll intervals, respectively. A poll and a presented frame are different units. The host output stub replaced the Vita audio device in the separate mixer test.

| Measurement | 01.06 | 01.07 |
|---|---:|---:|
| Animated menu, texture uploads per interval | 40 | 0 |
| Animated menu, texture bytes per interval | 83,558,400 | 0 |
| Animated menu, average / worst poll time | 1.526 / 2.738 ms | 1.269 / 2.944 ms |
| 3× campaign, draws per interval | 5,082 | 736 |
| 3× campaign, client-side **terrain** vertex bytes per interval | 81,154,080 | 0 |
| 3× campaign, average / worst poll time | 4.630 / 6.547 ms | 2.152 / 4.524 ms |
| 3× campaign, update / sim / NGUI / GL / finish, average ms | .078 / .269 / .027 / 1.933 / 2.322 | .086 / .284 / .029 / .778 / .972 |
| 3× campaign, managed heap | 45,146,112 B | 46,718,976 B |
| Warm campaign, gen-0 collections / glyph rasterizations / oversized widget draws | 0 / 0 / 0 | 0 / 0 / 0 |
| Mixer disk reads after first output, 101 buffers | 477,748 B | 0 B |
| Mixer worst fill time in the synthetic run | 178 µs | 27 µs |
| Peak absolute sample / full-scale samples | 32,767 / 5,679 | 32,232 / 0 |
| Largest adjacent-sample jump / largest loop-boundary jump | 31,600 / 17,501 | 753 / 0 |

These timings are single runs and include host scheduling noise. Device FPS, audio deadlines and free Vita memory require the console test. Raw interval results and the separate isolation runs are in evidence/profile-01.07.txt.

## Changes and evidence

1. **Profiling.** Added opt-in native and managed counters. The shipped VPK logs one PROFILE row every 60 input polls with elapsed and exclusive phase timings, draw and upload totals, gen-0 collection changes, heap size, and Vita GPU memory pool availability. The sound reader and mixer report bytes and timing independently. The first interval includes initialization and is unsuitable for a warm comparison.
2. **Menu background.** Keyed the CPU composition and GL texture by page and focused row. Changing a row updates texture storage in place. The original Classic glow continues to animate. The warm menu trace eliminated 79.7 MiB of transfers per 60 polls. Menu draw counts in that interval stayed at 1,040.
3. **Widget cache.** No tested draw submitted the full 4096 × 2048 console atlas. The existing importer reads cropped atlas regions. The largest individual warm widget was 256 KiB in the menu and 512 KiB in the campaign, below the 8 MiB budget. Font and portrait revisions use a subimage upload. No atlas detail was discarded to fit the cache. An untested future widget larger than the budget would still take the upload path.
4. **Map.** Moved 62 terrain batches into VBOs. Grouped bubbles into one draw and moving models into batches of eight. A framebuffer caches the terrain until its country colors or selection change. Vehicles and HUD updates continue independently. The cache needs a 960 × 544 RGBA color attachment (about 2 MiB before driver overhead) and falls back to direct VBO drawing if creation fails. The vitaGL initializer's first 4 MiB argument is the legacy pool. The existing 16 MiB RAM, 48 MiB CDRAM and 2 MiB physically contiguous pools were retained pending hardware memory readings.
5. **Managed UI and simulation.** The active NGUI renderer reuses its submission arrays, static menus redraw on changes, and font glyphs remain cached. Warm NGUI occupied about 0.03–0.05 ms per host poll with zero glyph rasterizations or gen-0 collections. The measured 3× sim cost was about 0.28 ms. The native translator and its floating-point behavior were preserved. All 51 comparison fixtures passed against the supplied x64 DLL and the Vita ARM build.
6. **Audio and CPU3.** Preload ten short cues. A separate producer reads up to 32 KiB of stereo music per refill into a 32-buffer ring. The 48 kHz mixer overlaps cue instances, fades their ends and the loop seam, and limits the sum with headroom. The startup check probes the reserved CPU3 affinity mask and reports how to install CapUnlocker on failure. The native mixer uses that affinity and a higher thread priority. All three Classic appearance/collection cue pairs were exchanged and their PCM files checked against 01.06. The host test repeats and overlaps full-volume cues over a deliberately discontinuous music loop. Device playback is unverified.
7. **Classic HUD and 3D presentation.** Baked 54 sprites from the original HUDScreen with their atlas borders, colors, pivots and anchors. Packed its two visible bands into a single 960 × 136 RGBA texture. The country panel loads one 80 × 80 portrait for the selected country and state. Added the original plane and boat meshes, their UVs and shared texture, 69 serialized sea lanes, 58 airport positions, and Classic bubble artwork and symbols. Lanes follow successive waypoint segments. Camera projection, water, sky, lighting, bubble shading and vehicle takeoff / landing remain approximate.
8. **Controls and saves.** Mapped physical L/R to virtual L2/R2. Front taps activate menu rows, select countries, pop bubbles and operate the Classic overlays. Added pause-menu saving and title-menu loading via the original serializer. Two alternating checksummed files retain a previous complete generation. A scripted touch run selected a starting country, saved on day 22, exited the campaign and reloaded day 22 from the title.
9. **LiveArea and movie.** Generated bg0 from the menu background, icon0 from the Windows executable, startup from the original logo and pic0 from the source opening frame. Converted all 2,309 frames to 960 × 540, 24 fps H.264 with 48 kHz stereo AAC. The native launcher displays the title while loading and plays the movie through AVPlayer with Start/Cross skip. Playback, channel order, colors and boot latency still need hardware confirmation.
10. **Special modes.** The original Fake News updater calls the generic totals and country update functions. Only unused managed wrappers directly reference the two absent exports. Three other Fake News update calls resolve to specialized exports in the supplied plugin. The official scenario now loads with 127 technologies and its simulation advances 150 turns on the host. Its manifesto creation UI and playable campaign remain incomplete. The per-mode evidence is in PARITY.md.

## Cost of the visual changes

In separate host-measured runs, disabling the HUD artwork and portrait layer reduced the last campaign interval from 2.152 to 2.000 ms per poll. Replacing the moving vehicle models with the existing markers gave 1.811 ms. Returning routes to straight center-to-center travel gave 2.074 ms. Bypassing the terrain framebuffer cache gave 6.114 ms. Different route timings can change which vehicles are visible. Treat these as observed interval times, not additive feature costs. Touch and save run on input, and LiveArea and the movie run outside the gameplay loop. The audio benchmark measures the separate output thread. Device-side costs for startup, save I/O and AVPlayer remain open.

The host controller regression, headless renderer, touch/save test, seven standard plague end-condition runs and x64/ARM plugin fixtures passed. The Windows executable stopped during Wine initialization and produced no comparison frame. A pixel-for-pixel Windows comparison, all special modes and physical-console acceptance remain open.
