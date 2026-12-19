# ChocolateCake 0.1 RC1

**Campaign blocked.** Menu Hotspots is the pinned **0.1 RC1 test
baseline**, not the play-ready candidate. The same managed ARM code
in a private Vita3K input fixture reached Classic's start, then failed
to load event XML because the string overload of
`XmlArrayAttribute` was missing from an older AOT preservation list.
A title boot does not detect this. The combined fix must pass a new
campaign/save/reload gate before it replaces this baseline.

RC1 uses the existing **Menu Hotspots** AOT binary, not a new binary or
a stable public release. The 01.25 application metadata and data format do
not change during this RC. The source pin is
[`1bf86e5`](https://github.com/OtterGamingGH/ChocolateCake/commit/1bf86e5cbe8f7078efa0f9143b1a217a3a03429d).
Keep this baseline immutable so later candidates can be compared on the
same device and save. Use the user's privately supplied VPK/data or
build and patch against a matching local game installation. No
proprietary game payloads or compiler modules are published here.

| Input | Exact identity |
| --- | --- |
| Menu Hotspots VPK | SHA-256 `fe4fb6d022b62ca7aea25c56095105064ce3b7c7ab3d3f4d2845792ae38ddbdd` |
| Matching CakePatch data ZIP | SHA-256 `94cf9f3742e93ec11f518fb839420189f6a350d0ec05562cc032d4faed629189` |
| Installed data pack | `01.25 9377249906b41c065e24933f33cba36816c9c37f1f45701151bf807709a405b5` |

### Verified on the pinned candidate

- All 127 paired payload hashes and the VPK/archive identity checks pass.
  The package has normal controls with no replay, profiler, or bundled
  shader module. The usual separately installed shader prerequisite is
  unchanged.
- Stock Vita3K normal launch reached the original title. Separate replay
  fixtures with the same rendering code matched full Title, Single
  Player, Classic and Cure picker captures against their controls.
  Classic and Cure picker loads went from 13 to 2 on the alternating
  routes. Cure had the same recoverable emulator notices before and
  after. These are not physical-device results.
- Linux AOT matched 190 + 168 visible menu captures across the two
  changes. An unavailable original background still used the correct
  fallback. After warming two picker assets in the same process, the
  Classic route saved and reopened day 4; the checked Save-pane pixels
  matched the background-only control.

### Gates before calling it stable

1. **Physical Vita single-player progression.** Cold boot, watch the
   intro and listen to game/music audio, start Classic, collect the first
   infection bubble, evolve a symptom, save/quit and reload the same
   day. Repeat the save check after cycling picker choices, then check
   the saved game after a fresh game launch. Verify both Save panes, no
   input lockup, audio crackling, or failed progression. Follow with
   Cure and representative official/special scenarios once Classic clears.
2. **Physical Vita active-menu performance.** On the same device, pack,
   clock settings and starting state, compare warmed Graphics → Clouds,
   actual Classic picker focus changes, and Guide or Official Scenarios.
   Record cold entry separately and compare real UI changes, not idle
   or clamped input. Aim for 30 app presents/s and p95 inter-present
   time at or below 33.3 ms on continuously changing routes. Do not
   derive an FPS claim from upload totals, an input-poll counter, or
   Vita3K. When the game intentionally does not redraw, low present
   counts are expected.
3. **Repeat fidelity and compatibility.** Compare against original PC
   screens where available; port-to-port pixel matches only establish
   that the optimization did not introduce a change. Verify normal
   controller and touch paths, Save/Load, asset budget and audio across
   long sessions. Keep rollback files and existing saves intact.

Outbreak and playable custom scenarios/downloads are separate
single-player feasibility items. Scenario Creator, co-op and multiplayer
are out. The [v2 matrix](V2-GUIDE-STATUS.md) remains the engineering
ledger rather than a blanket RC completion claim.

### First RC tooling improvement

Profiling builds now count completed application swap calls separately
from input polls. `window_us`, `present_count`, `present_samples`,
`present_dropped` and `present_p95_us` are written beside the existing
60-poll stats. This is application cadence, not display scanout or a
count of unique pixel states. If present interval samples overflow the
bounded window, the report omits that window's present p95. Exclude
mixed scenes and windows crossing a loading/idle transition from active
menu comparisons. Boot timing still uses the title-ready marker.

Build diagnostics as described in [AOT-LAUNCHER.md](AOT-LAUNCHER.md).
Profiling is not enabled in the pinned RC1 VPK. Compare logs with
`tools/cakeprof.py`; older logs are accepted but have no swap cadence
metrics. Advance the next candidate only after measuring the same route
and keeping the corresponding checked pixels and saves consistent.

The instrumented Linux AOT check separated idle Settings (0 swaps in
each complete 60-poll window) from real volume changes (30 swaps in
each complete 60-poll window in the alternating input replay). Both
native Vita profiler/graphics objects cross-compiled. This verifies
counter semantics and target compilation, not a physical performance
measurement or a replacement for the pinned RC1 executable.

## RC2 campaign repair

RC2 replaced the blocked Menu Hotspots tester. Its normal VPK SHA-256
is `17af0da06b6ad32963b9f8111e39c8a091597205843fea4e316ab4a709a5f40d`.
The matching 937 data ZIP above is unchanged. The full XML/save
preservation stage was regenerated; the RC2 VPK booted normally in
Vita3K. A separate input fixture with the same managed and native
game code warmed the picker, launched Classic, infected Algeria,
saved on day 9, quit, and restored day 9. This does not close
physical-device, audio, or other reported HUD and progression issues.

## RC3 HUD and animation repair

The normal RC3 VPK SHA-256 is
`a88adfdd911506fcbbc7489036e02a493fcde154bb9896ada8b33ed153b5a364`.
Use the same 937 data as RC2; this candidate changes the executable
only. Source for this binary is pinned at
[`656f9ac`](https://github.com/OtterGamingGH/ChocolateCake/commit/656f9ac115eaafb90d2af8b29c168eed81a1b67e).

- The normal RC3 VPK booted to the original title in stock Vita3K.
  A separate input-only replay using the same game code browsed the
  warmed Classic picker, infected Algeria, saved, quit, and restored
  day 9. Touching each original speed collider selected its matching
  indicator: Play, Fast, Faster, and Pause.
- The Linux tests exercised moving and queued News, the speed indicators,
  and mode preview animations. Stationary Settings still skipped
  unnecessary swaps. Two simultaneous bursts draw at their own
  positions, and legacy local awards can be imported without replacing
  saves. This is not a physical trophy unlock test.
- The startup image black interval remains open. The movie reaches the
  desktop decoder; a clean Vita3K configuration could not start AVPlayer.
  A real Vita report separately reached movie open but timed out with
  zero decoded video frames. Do not equate the two failures, or report
  the intro as fixed. Full-screen red on bubble pop and infection/DNA
  parity on the reported physical route also remain open.

## RC4 campaign gameplay

The normal RC4 VPK SHA-256 is
`11adeba3f7d59df46e9737af210399b09d67c3eee99be5b9282efd800a7d17b1`.
The matching 937 data is unchanged. The binary source pin is
[`a98f771`](https://github.com/OtterGamingGH/ChocolateCake/commit/a98f7710b07575845006fadac25d8da6e701c0c1).
[Campaign tests](tests/CAMPAIGN-PLAYTEST.md) cover the Shadow Plague
and Necroa fixes, plus the separate Linux playthrough outcomes.

The standard RC4 binary booted to the title in stock Vita3K. An
input-only replay of the same game code started two fresh Normal
Bacteria campaigns, clicked the first infection bubble, and saved and
restored day 11 in Algeria and day 10 in Saudi Arabia. Later map
captures show 166 and 19 infected respectively; the earlier saves
contain 1 and 2. These checks do not claim physical-Vita parity or
changes to the original simulation rules.

The Saudi Arabia replay showed terrain turning red even before the
infection bubble was clicked, while the actual infection count remained
low. Land rendering recovered later in that replay. The visual bug,
startup flicker, and the physical intro remain open.

### 0.1 RC6: opening movie and original spread visuals

The checked normal RC6 package is `ChocolateCake-v0.1-RC6-Presentation.vpk`,
SHA-256 `fc0eff532edfabfab073ea8c3a28f7deaa3c56be8154d87b679bbb0f1eaa5e2f`.
It installs over RC5 with the same 937 data and existing saves. The
decoder is a separate app-local component; the user's game and firmware
files are not included. See [Opening movie on Vita](OPEN-INTRO.md) for
source and rebuild instructions.

In stock Vita3K the exact VPK completed the original movie, decoded all
2,309 frames (2,144 presented), submitted 4,493 stereo PCM blocks, unloaded
the decoder and reached the original title. The presented title matched
the control pixel for pixel. With only the open decoder removed, the same
launcher retained pic0 through warmup with no black frames before the
title. These results do not establish physical-device playback or audio
quality.

[Map spread](tests/MAP-SPREAD.md) restores the original germ stamps and
infected transport trails without changing simulation. It keeps RC5's
separate country color and terrain flash fixes. The Vita draw budget keeps
this a sampled version of the original effect, not full Unity parity.
