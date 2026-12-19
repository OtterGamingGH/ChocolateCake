# Plague Inc : Evolved 01.25 experimental Linux player

For the small 01.25 build, extract the Linux tarball, then unpack ChocolateCake-01.25-data.zip **inside** that folder. You should see `run.sh` and `Evolved/` side by side. Keep the symbolic links in the tarball. From that folder run `./run.sh` to play. The Vita VPK is unnecessary on Linux. If building a standalone package using linux/package.sh, the data is already included. The included Mono runtime uses the host SDL2, OpenGL, libcurl.so.4, zlib, libstdc++ and glibc. Built on Debian 13. The window is 960 × 544. Use a graphical session with a desktop OpenGL compatibility context.

On Linux, install ffmpeg for the startup movie. Press any key or controller button to skip it, or use `./run.sh --skip-intro`. Run `./run.sh --probe-intro` for the whole movie followed by the regular campaign probe. The `--probe-skip` test presses X after frame 12 and captures pic0 before the movie and the prepared title immediately after the skip. Other probes skip the intro. Vita uses AVPlayer and has no FFmpeg dependency.

Choose Single Player → Main Game → Bacteria → Modify Genetic Code → Normal → Name Your Plague. X (Square) continues through setup. In Genetic Code, open the first category with Enter, or change categories with Left and Right. Choose a gene with Up and Down. Confirm an unlocked gene to insert it and confirm again to remove it. New profiles start with empty slots.

Click the name field or press an arrow key to edit with the desktop keyboard. Typing replaces the selection. Use End or Right to append, Backspace to erase, Ctrl+A to select all, Enter to accept or Esc to cancel. A blank entry leaves the old name in place. Outside the editor, Y randomizes and Enter or X continues. Click a country on the map or move the cursor with WASD and press Enter.

With Python 3, run `./run.sh --probe-setup` to test text entry, cancellation, length, Unicode and genes in disposable profiles. This checks desktop input and the shared game code. The Vita build opens its system keyboard.

## Outbreak and custom scenarios

From Main Game in Single Player, press Y (Triangle) to open the tutorial. From Single Player choose Outbreak, open the daily mission, choose a loadout and continue. The game uses the system date and the built-in mission generator. Scores stay local. Online rankings and reward claims are unavailable.

Open Custom Scenarios and press Left or Right to switch between Local, Featured, New and All. Use Up and Down to select a result. Press Y (Triangle) for the next page. Press Enter (Cross) to download, then open the installed entry under Local. Downloads use HTTPS and require a working connection and an accurate system clock. The text files remain available offline. Scenarios that rely on custom images may look different.

## Controls

| Action | Keyboard or mouse | Controller |
|---|---|---|
| Select | Enter, Space or left click | Cross or A |
| Back | Esc | Circle or B |
| Navigate, adjust time | Arrow keys | D-pad |
| Move the map cursor | WASD | Left stick |
| Zoom | Mouse wheel | Right stick vertically |
| Evolution | X | Square or X |
| World | Y | Triangle or Y |
| Select evolution tab | Q / E | L / R |
| Jump to bonus | Tab, then Enter to collect | Select, then Cross |
| Pause menu | P | Start |
| Quit desktop player | F10 or close window | Use the title menu |

Use the pause menu to save before quitting. Saves and settings live in `$XDG_DATA_HOME/chocolatecake-evolved/ux0:data/Evolved` or `~/.local/share/chocolatecake-evolved/ux0:data/Evolved`. The two generations use classic-0.sav and classic-1.sav. The probe uses its own folder.

Run `./run.sh --probe` from a writable directory to perform a short automated playthrough using SDL offscreen and a dummy audio device. The printed folder contains PPM captures, a test save and links to the read-only player data. The test checks the original title, campaign start, audio queue, and save and reload day. The normal launcher uses the live input loop with no frame limit.

This build uses ChocolateCake's Mono player, NGUI and translated native plugin with Radical's input state code. The Steam client and original Unity player are unnecessary. Secondary screens use the Vita layouts. Only the indexed menu asset ranges are included. The small Linux launcher uses the same content and managed code as the Vita build. Install only the data ZIP and VPK on Vita.

## Optional Windows reference

Run `./wine-reference.sh "/path/to/PlagueIncEvolved.exe"` from this folder to try your separate original installation at 960 × 544. It uses your configured Wine prefix and requires a working Wine installation and local Unix sockets. Use the same Steam setup as the original installation. The script unsets TMPDIR for its own process tree to avoid a Debian Wine invalid free. This host refused the socket, so no successful Wine menu run is claimed.

## Xenolith

Choose Single Player, press X (Square) for the special plague shortcut and choose Xenolith. Continue through genes, difficulty and naming. Select a country to land the initial meteor. The game can begin with zero people infected. Open evolution with X and open Transmission and choose Lithic Seed or Organic Bridge to start growth. Evolve Gravimetric Tether on the Abilities tab to call another meteor. Select a target country and press Q or click Country actions. Alignment requires active crystal terrain or infection. Shatter requires infected people in a non-inert country.

Run `./run.sh --probe-xenolith` from a writable directory to test the menu route with SDL keyboard and mouse events. It uses a fresh save directory, checks two meteor arrivals, two purchases and save/load, and writes PPM captures. The longer campaign test is in the source archive.

## Menus in 01.12

Run `./run.sh --probe-menus` from a writable folder with Python 3 installed. Allow a few minutes. The menu-check folder contains routes.csv, event logs and 960 × 544 PPM captures. The audit checks ordered screen visits using isolated profiles. It does not compare pixels with the Windows build.

Use the arrows to highlight cards and Enter to open one. In the disease list, use Up and Down or the mouse wheel to browse. Click a row to inspect it, then Continue. Enter confirms the highlighted disease. Speed Run uses Normal. Some scenarios set a fixed plague or disable genes. To load local text scenarios, put each scenario.txt and its companion files in a separate Scenarios/<folder> under the Evolved save directory. Keep that folder in place when reloading. The built-in catalog uses the game’s scenario service. Custom PNGs and Steam Workshop subscriptions are unsupported.

Press P for Continue, Load Game, Save Game, Restart, Options, How to Play or Quit Game. Slot one keeps the existing saves. Slots two and three use save-2 and save-3. Confirm before overwriting a slot. The Disease overview opens before Transmission, Symptoms and Abilities. Use Q/E to change tabs. The World screen includes Country, Country ranking and Graphs. How to Play has nine chapters. Practice starts a guided Casual game with limited hints.

The title and Single Player use the original NGUI layouts. Other pages combine extracted graphics and text with custom layouts and controls. Desktop settings, tutorial scripting, online services and some mode-specific screens remain incomplete.

## UI changes in 01.16

The disease picker, difficulty panel and notification window load their original widget trees from `sce_sys/frontend/controllers.bin`. Keep that file alongside the assemblies from this build. The last selected difficulty is stored in `difficulty.cfg`. New profiles default to Normal. Speed Run still starts on Normal. Use the existing keyboard, gamepad or mouse controls. The difficulty choices now sit on the right, and the large Back and Continue buttons sit at the bottom corners.

The included player is experimental. The original game supplies the button logic and popup content. The background lighting pass, font rasterization, scroll clipping and input routing still use the port's renderer or runtime. The difficulty panel omits Cheats. Cure uses its own label adapter.

For a consistency and timing check, run `CC_MATRIX_TEST=1 ./run.sh --probe`. The timing printed as Matrix checks measures repeated transform reads on the current machine. Full frame time also includes scene traversal, font rendering, graphics submission, audio and game logic.

## Disease selection in 01.15

The right-hand list centers the selected disease. Click the arrows, scrollbar or visible rows to change selection. Back and Continue sit in the bottom corners. Cross or Enter continues, Circle or Escape returns. The list preserves your choice when returning from genetic setup. Main Game uses the original ActiveDiseases order. A win at Normal difficulty or higher unlocks the next entry in DiseaseUnlockOrder. Xenolith is available directly. The separate Special Plagues shortcut retains direct access. Cure and Speed Run keep independent lists. New victories record the highest completed difficulty locally. These records do not import desktop progression.

The 13 rotating previews use the original front meshes and surface maps. The camera, colors, deformations, scroll timing and spacing approximate the Unity version. Original bone animations are missing. Progression uses local completion files. The all-classic and picker-Plague traces seed wins in isolated profiles. To dismiss a campaign popup press Enter, Escape, Cross, Circle or tap OK. Tap the vertical map slider or use the mouse wheel to zoom.

## Rendering and audio in 01.15

In 01.21 the external Linux player and Vita share the rotating mesh renderer. It samples the supplied normal maps when a specimen loads and uses vertex lighting during animation. Some highlights differ from Unity.

Run `./run.sh --probe-music` with Python 3 to check the selected tracks across seven campaigns, saving and reloading each. The new stereo PCM tracks are offline mixes of the original fader settings. To lower overall volume, choose Options → Audio → Master. Music and effects also have independent sliders. Use Up and Down to select a slider, then Left or Right to adjust it.

During disease selection tap a row, then Continue. Speed Run has its own personal record list. On the genetic screen tap a category, choose a gene and press the insert or remove button. Tap a difficulty and then Continue. The original unlock progression, full tutorial and some mode-specific screens remain incomplete.

## Comparing 01.25 menu drawing

The picker, setup and map can retain a transparent panel layer. On Linux, run with `CC_DIRECT_UI=1 ./run.sh` to disable reuse for a comparison. The source includes `tests/hud_layers.py` for a scripted comparison. The desktop player uses the same translated simulation code and staged managed game as the Vita release. Its graphics driver and timing differ from the hardware.
