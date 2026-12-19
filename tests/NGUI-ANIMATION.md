# NGUI update regression checks

The Classic and Cure speed checkmarks are imported from the original
clock HUD with alpha zero. The bridge uses immediate toggles, which
change whether the widget is enabled rather than animating its alpha.
Restore visible alpha for those checkmarks and let the existing
`CHUDScreen.SetButtonState` select exactly one; do not touch simulation
speed, infections, or DNA.

The Single Player mode preview already evaluates a glow for Classic,
Speed Run, Official and Custom (and the hidden Tutorial row). The
presentation gate only allowed Classic to animate after the first frame.
Its polling policy now matches the previews that actually draw the glow.
Outbreak and Cure previews keep their static treatment; unchanged
Settings do not gain any background redraws.

Run the real Linux launcher's input probe in three fresh directories,
keeping the same backend and game data. Use captures (no
`CC_PROFILE_NO_CAPTURES` setting).

- Speed HUD: `run.sh --mono --trace CCCXCCE......C..R.R.L.L.D.D.......B`
- Animated mode preview: `run.sh --mono --trace CDDD..............................B`
- Static control: `run.sh --mono --trace DDDCC..............................BB`

Point `python3 tests/hud_animation_check.py` at the three run directories
in that order. On Linux Mono the pre-fix speed crops had no highlighted
icon. The post-fix capture showed the appropriate normal, fast,
fastest, and pause glyph on the real campaign route. The mode preview
went from zero idle presentations to 21 distinct glow crops in the
sample interval; idle Settings still made zero presentations. No
physical Vita result or reproduction of every original tween is claimed.

## News ticker

The original ticker advances by the game delta for a single poll.
A skipped map render used to skip that delta altogether; retaining a
HUD layer also delayed reports if their headline string was identical
to the previous one. The update now advances the original NewsItemObject
on active map polls and feeds its original queue independently of
whether the background/widgets are reused. The per-component frame
guard prevents a following full UI tick from updating News twice.
Opening history still pauses simulation and uses the original feed.

In a controlled Linux Mono game-entry replay with test-only reduced
swap cadence, the old ticker stayed at x=-25 during two non-drawing
polls. The patched ticker reached x=-75 over those same polls. A
second same-headline report stayed pending on the old HUD and was
queued immediately with the fix. In both paths, the real History
screen opened, scrolled through offsets 0, 1, and 2, and returned to
the map. No production timing or render-cap setting was changed.

## Bubble bursts and intro diagnostics

Multiple simultaneous burst requests now use the positions and UVs
of their own quad. The old draw repeatedly submitted quad zero under
each later tint. `python3 tests/bubble_burst_draw.py` checks distinct
indices, positions, UVs and restored blend/color state. A Linux Mesa
test also checked the different tint at each location. An isolated
single real bubble did not reproduce a full-screen flash; that
separate physical symptom remains unverified.

The matching RC2 intro file decoded its 2,309 video frames and AAC
stream on Linux. A fresh Vita3K profile failed AVPlayer module startup
before opening the same file. The Vita launcher now reports exactly
which media/decoder stage runs or fails. Missing AVPlayer is not
silently treated as a successful movie and is not solved by this change.
