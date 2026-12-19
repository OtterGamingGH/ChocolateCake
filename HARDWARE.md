# ChocolateCake 01.08 for PS Vita

Install the VPK over ChocolateCake 01.07 with VitaShell and keep the existing data under `ux0:data/Evolved`. The system requirements from 01.07 still apply.

Single Player now opens Cure Mode, Official Scenarios, Speed Run and Special Plagues. The release includes eight Cure outbreaks and 36 other official scenario definitions. Special Plagues includes Neurax Worm, Necroa Virus, Simian Flu and Shadow Plague. The title menu hides Multiplayer and Stats and Leaderboards.

Move the right stick vertically, pinch, or use the map's plus and minus controls to zoom. The camera draws perspective terrain with a moving ocean and clouds. Square opens the evolution grid. In Cure Mode, select a headquarters, fund initiatives and open the field actions with L.

Trophies opens the in-game achievement catalog. Supported unlocks persist locally. Native PlayStation trophies remain unavailable. Secondary menus use Vita layouts. The audio mixer and campaign flows were tested on a host computer. Playback and rendering on a physical Vita still need confirmation.

## Archived reference from 01.07

# ChocolateCake 01.07 Vita checks

Keep the existing 01.01 data and textures under `ux0:data/Evolved`. The VPK supplies the new HUD, routes, models, opening movie and audio. The profiled build resets `ux0:data/ChocolateCake/runtime.log` each launch. Copy the log before launching again.

| Check | Procedure | What to record |
|---|---|---|
| CPU3 and boot | Install CapUnlocker under *KERNEL and reboot. Launch from the LiveArea. | Expect the original icon, menu background and logo, followed by the opening video. The log should show mixer affinity `0x00080000`. If the plugin is absent, expect readable install instructions and a clean exit. |
| Opening movie | Play with sound, then relaunch and skip once with Start or Cross. | Note boot time, any black interval outside the movie, A/V drift, colour, and time taken to reach the title. |
| Menu animation | Leave Single Player on Classic for 30 seconds, change rows twice and return. | In warm idle intervals, expect `uploads=0`, `tex_bytes=0`, `over_8m=0` and `glyphs=0`. Row changes can upload once. Record `avg_us` and `worst_us` alongside the visible glow. |
| Classic at 1× and 3× | Choose a country and run at each speed for a minute. Pan the cursor, select another country, and inspect the corners. | News at upper left, date and speed at upper right, Disease and World in the bottom corners. Selected-country art and population totals belong in the middle. Report flipped terrain, stale selection tints, opaque rectangles or missing ships and aircraft. |
| Render cost | Record three consecutive PROFILE lines at each speed, and again late in a busy campaign. | `client_mesh_bytes=0` means the terrain stayed in VBOs. Compare draws, `sim_us`, `gl_us`, `swap_us` and free CDRAM/RAM across runs. A small cache at steady occupancy is expected. A falling free-memory trend on repeated visits needs investigation. |
| Controls | Navigate by touch, pop a bubble, open Disease and World, change speed, then use physical R to select a country. | One action per tap release. Check that the lower screen panels consume taps without selecting terrain behind them. Physical L/R supply L2/R2. Use the D-pad for evolution tabs. |
| Audio | Listen during menu scrolling, game entry, overlapping bubble pickups and several minutes around a music loop. | Appearance and pickup should sound distinct. Expect `output_read_bytes=0`, positive `reader_bytes` across several intervals, and `audio_starves=0` in steady playback. A 1,024-frame buffer at 48 kHz lasts 21.33 ms. Any `mix_worst_us` near 21,333, persistent starvation, crackle, dropouts or a pop at the seam warrants a timestamp. |
| Saves | Save during Classic on two different days. Exit, relaunch and choose Load Game. Compare the date, country, DNA, cure and evolution state. Continue until the next event. | Log should name the saved and restored days. Record discrepancies, storage errors or a stall during serialization. |
| Session length | Continue through a busy map, change countries, return to the title, and start a second game. | Report growing `heap`, repeated GC spikes, texture eviction, silent music, renderer fallback or crashes. Include the console model and last intact PROFILE interval. |

`avg_us` and `worst_us` measure the interval between input polls. A skipped redraw can still count as a poll. The phase values are average microseconds per poll. The first interval includes startup activity. The device's blocking swap, AVPlayer decoder, native audio port and CPU3 scheduling require hardware verification.
