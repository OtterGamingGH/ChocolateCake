# ChocolateCake 01.22 experimental

Follow the [installation instructions](README.md) and check the [package hashes](evidence/01.22/sha256.txt). The update was applied virtually over 01.21 and every resulting payload was verified against the full pack.

## Startup and LiveArea

The supplied five files are copied verbatim. The staging tool also caches the decoded 960 × 544 launch image in the external data. The Vita player uploads the texture before playback. A new press of a face, directional, shoulder, Select or Start button skips the movie. The game presents the launch frame before joining the decoder audio thread, then leaves it visible through trophy registration, map loading and managed startup. The first menu replaces it. This hides the transition and leaves the underlying load time intact.

[Frame checks](evidence/01.22/launch.txt) compare the actual Linux framebuffer before the movie and on an X skip after 12 frames with the exact RGB pixels of pic0. The [full movie check](evidence/01.22/intro.txt) uses FFmpeg and dummy audio. The isolated Linux run decoded 2,309 frames and showed 2,308 in 96.35 seconds. Under concurrent test load it showed 2,136. The desktop player skips late frames to maintain sync. AVPlayer behavior and timing on a Vita remain unverified.

## Menu code and presentation

The managed player loads the staged Assembly-CSharp.dll. The binding tool redirects selected Unity and platform entry points. The following checks distinguish original decisions from the remaining host presentation.

| Area | Original path used | Vita adaptation |
| --- | --- | --- |
| Title | CMainStartSubScreen delegates and CUIManager lookup | Extracted NGUI trees, offline links and focus handling |
| Single Player | CMainNewSubScreen.SetGameType writes imported labels. Forward selects Speed Run and both scenario destinations | The host defers Tutorial until confirmation. The offline Special Plagues shortcut occupies the Outbreak slot. Cure preview stays local because its desktop handler calls Steam. |
| Main disease selection | CGSDiseaseSubScreen reads the list, looks up the selected button, computes progress and checks ChooseOption. CGSDiseaseSelectButton updates the visible rows. | The host supplies completion files, the scroll window, controller focus and preview camera. |
| Setup | CGSDifficultySubScreen, original name validation and localized game data | Vita IME, desktop text entry and the existing setup sequence |
| Help and About | Original HowToPlay, Credits and Licenses callbacks | Local reader and page rendering |

Settings, pause, overlays, scenario pages and other screens still contain custom layout or routing. The renderer sets each pooled caption's pivot before assigning its final position. A test reuses one centered label as a left-aligned label and checks its first and second positions. Nine-slice corners share a scale across both axes. Unsliced icons preserve aspect and tabs retain their angled ends. Other stretch and timing issues may remain, especially on screens using custom coordinates.

[Menu navigation](evidence/01.22/probe-menus.txt) exercises 29 routes including setup and back for 36 official scenarios. [Setup checks](evidence/01.22/probe-setup.txt) exercise name input, Unicode and genes. [Original handler checks](evidence/01.22/handlers.txt) include a refused locked selection and an accepted unlocked selection. A passing route demonstrates navigation only.

## Rendering and Unity analysis

[UnityPlayer audit](tools/unity_player_audit.py) is scoped to the supplied Windows binary by SHA-256. It locates internal call addresses and follows direct jumps, including argument-clearing wrappers. Run with `--decompile --select` and a regular expression using pefile and angr. The [audited functions](evidence/01.22/native-bindings.txt) include animation evaluation, transform flags, matrix conversion, time, projection and material operations. Several native functions dispatch to other methods. Native results are partial. This build still runs a focused compatibility layer.

[Shader inventory](tools/shader_inventory.py) decompresses the serialized blocks from the game build and records [175 shader assets](evidence/01.22/shaders.csv), [357 passes](evidence/01.22/passes.csv) and [342 material entries](evidence/01.22/materials.csv). 68 shader assets have direct material references. Additional shaders can be selected dynamically. These are inspection counts. They do not measure implemented shader coverage.

- The NGUI renderer distinguishes the premultiplied and straight-alpha passes. It retains original premultiplied texels for the menu sheets and selects the corresponding blend factors. Managed materials have shared shader identity and per-instance color, float and texture state. Rendering uses explicit passes and does not execute arbitrary desktop bytecode.
- All 13 previews use their source meshes with filtered tangent samples, material rim values and specular parameters. The Xenolith DXT1 map uses red and green. DXT5nm uses alpha and green. Vita and the external Linux probe use CPU vertex lighting to avoid the previous Vita shader-link crash. Full crystal refraction, bone deformation and exact scene lighting remain incomplete.
- The [bubble exporter](tools/bubble_art.py) resolves 29 serialized template references, projects the original meshes and samples the original materials and cubemap. The game chooses the template through CInterfaceManager.GetBonusTemplate. Spawn, hover, click and expiry motion come from the streamed clip coefficients. Heads, pins and shadows are batched. The host still uses country centers, an orthographic atlas and approximate lighting. Animated particle bursts, view-dependent reflections and some special attachments are incomplete.
- The map, clouds, post-processing, clipping and infection effects still use approximations. The inventory includes passes that have no Vita implementation.

## Tests and limitations

[Campaign checks](evidence/01.22/campaign.txt) include standard and Xenolith save and reload, two meteor impacts and two Xenolith evolutions. [Music checks](evidence/01.22/probe-music.txt) cover seven selections and PCM hashes. Audio quality on hardware requires a listening test. The [trophy checks](evidence/01.22/trophies.txt) verify both descriptions, serialized images, grades, offline replay and a mock of the system trophy service. NoTrpDrm display, caching and possible shell truncation have not been verified on hardware.

The [Vita3K attempt](evidence/01.22/vita3k.txt) recognized CHOC00001 and failed during SDL UDEV initialization before game execution. No Vita boot or frame rate is claimed. [ARM symbols](evidence/01.22/arm-symbols.txt.gz) correspond to the packaged executable.

Startup and crash diagnostics include elapsed time, frame and thread, native startup checkpoints, expected and actual data sizes on failure, Mono errors, screen transitions and activations, selected models and bubble templates. Ten-second windows include frame counts, worst intervals, slow frames, memory and audio counters. Preserve the current and previous logs before starting again.

## Repeating checks on Linux

Run these commands from a writable directory containing the extracted Linux launcher and matching data. Each probe creates an isolated profile.

```bash
player=./ChocolateCake-01.22-Linux-x86_64
CC_MATRIX_TEST=1 "$player/run.sh" --probe
for mode in probe-skip probe-intro probe-xenolith probe-setup probe-menus probe-music
do
    "$player/run.sh" "--$mode" || exit 1
done
```

[External data checks](evidence/01.22/data.txt) also exercise missing and mismatched payloads. Captures from the release probe show the [title](evidence/01.22/title.png), [selector](evidence/01.22/plague.png), [options](evidence/01.22/Screen-Options.png), [map](evidence/01.22/map.png), [Xenolith preview](evidence/01.22/xenolith-genes.png) and [Xenolith map](evidence/01.22/xenolith-map.png).
