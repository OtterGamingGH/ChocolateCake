# ChocolateCake 01.08 for PS Vita

Install the VPK over ChocolateCake 01.07 with VitaShell and keep the existing data under `ux0:data/Evolved`. The system requirements from 01.07 still apply.

Single Player now opens Cure Mode, Official Scenarios, Speed Run and Special Plagues. The release includes eight Cure outbreaks and 36 other official scenario definitions. Special Plagues includes Neurax Worm, Necroa Virus, Simian Flu and Shadow Plague. The title menu hides Multiplayer and Stats and Leaderboards.

Move the right stick vertically, pinch, or use the map's plus and minus controls to zoom. The camera draws perspective terrain with a moving ocean and clouds. Square opens the evolution grid. In Cure Mode, select a headquarters, fund initiatives and open the field actions with L.

Trophies opens the in-game achievement catalog. Supported unlocks persist locally. Native PlayStation trophies remain unavailable. Secondary menus use Vita layouts. The audio mixer and campaign flows were tested on a host computer. Playback and rendering on a physical Vita still need confirmation.

## Archived reference from 01.07

# Windows and Vita feature coverage

The comparison target is the supplied Unity 6000.3.21f1 Windows build. This inventory covers player-facing modes and screens visible through its menu and enumerations. A translated export alone does not establish that a mode can be played.

| Feature or screen | Status | Evidence or remaining difference |
|---|---|---|
| Title / Single Player / mode description | Original code running with Vita rendering | Host controller trace, imported widgets, localization, font rasterization and Classic glow |
| Disease selection / difficulty | Vita replacement | Seven standard types and four difficulties, menu trace |
| Gene selection / disease naming | Missing | Default name and empty gene slots |
| Starting country / main map | Original simulation with Vita rendering | Seeded host campaign and EGL capture |
| Evolution / devolution | Original logic with Vita replacement screen | Original cost, prerequisite and refund calls. Host trace buys an upgrade |
| Classic HUD / statistics | Original artwork with Vita layout code | 54 serialized sprites, country portraits, date, live infection, death, DNA and cure values. Host EGL capture. The detailed World screen retains its Vita layout |
| Bonuses / events / news | Original logic with Vita presentation | Host campaign collects bonuses. Popup choices and effects incomplete |
| Travel | Vita replacement for presentation and timing | Original vehicles, arrivals, models and texture. 69 sea lanes and 58 airport objects. Interpolation follows waypoint segments and airport endpoints. End-to-end host campaign |
| Win / loss | Original code running with Vita result screen | Seeded loss; no win fixture |
| Pause / resume / quit confirmation | Vita replacement | Controller regression |
| Classic Save / Load | Original serializer with Vita storage and menus | Front-touch test saves day 22, exits and loads that day from the title. Two checksummed generations. Non-Classic saves and Steam Cloud are unavailable |
| Options / controls / help | Vita replacement | Controls and cursor-speed test; other option categories incomplete |
| Animation / clipping | Partial original code | Classic glow. Additional tweens, soft clipping and ticker scrolling incomplete |
| Audio | Vita replacement using original recordings | Headroom, loop seam, cue retrigger and mixer disk reads tested on host. CPU3 and device sound require a Vita |
| LiveArea and opening video | Vita replacement using original media | Windows executable icon, title background, game logo, first movie frame. H.264 and AAC inspected. AVPlayer playback requires a Vita |
| Neurax / Necroa | Missing as playable modes | 01.06 simulation probes reached 300 turns. Special abilities and screens incomplete |
| Simian / Vampire / Cure | Missing | Probe stops in object creation or special event setup |
| Fake News | Original simulation running, player flow missing | Loaded the official scenario and its 127 technologies. Host simulation reached 150 turns. Manifesto creation, mode-specific HUD and player victory remain untested |
| Disease X / Frozen / Xenolith | Missing | No end-to-end playable campaign fixture |
| Tutorial / Cure Tutorial | Missing | Mode-specific guidance, scripted UI and progression incomplete |
| Speed Run / Outbreak / official and custom scenarios | Missing | Menu descriptions and original scripts available. No end-to-end fixtures |
| Leaderboards / trophies | Missing | Steam services unavailable. Identified 247 active achievement definitions and 211 matching icons. Local Vita trophy-pack integration is pending. See TROPHIES.md |
| Scenario Creator / multiplayer / co-op | Excluded by request | Outside the port scope |

Random callbacks preserve ranges and a repeatable Vita seed. Unity's random sequences differ. All 174 inspected Windows shaders target D3D11. The Vita uses original meshes, UVs and textures with fixed-function materials. Cloud animation, lighting, water, infection spread, vehicle shading, scale and animation remain approximate. The 51-function native comparison covers fixture inputs and selected branches.

The Fake News data is present under OfficialScenarios/fake_news.scenario. The original scenario loader and scenario-information importer now supply the metadata that Classic setup omitted. The original update uses generic totals/country exports and specialized update/post-update exports. See evidence/fake-news-calls.txt.
