# Paused map HUD text regression

A restored, paused Necroa campaign showed clipped labels such as `IE`,
partial dates and percentages, and missing digits in counts. Original
HUD controllers had set complete strings; the failure was at the
port's font-preparation boundary. The first map was prepared while
the HUD root was hidden, so the active-label scan skipped the pending
glyphs. A paused game did not advance to a fresh request, and the original
eager label processing could retain geometry from before glyph registration.

Queue the original HUD groups whose strings change; request glyphs and
invalidate the affected active labels after root activation, before the
renderer retains the first map layer. Other labels and per-frame layer
reuse keep their existing paths.

Paired Linux Mono launcher verification: the same paused day-337 Necroa
save displayed `ZOMBIES`, `27465553`, `4692956`, `21-11-2027`, and `20%`.
Switching from World to a country and back restored the exact World
values. Comparing the same paused frame before and after changed pixels
only in the affected label regions. Disabling native caches did not repair
the baseline, so no change to the lossless NGUI texture path was needed.
That check does not establish a pixel-perfect match to the original Unity
HUD as a whole; portrait, action overlays and feedback animation are
separate.

## World portrait

The original `CountryStateCamera.UpdateCountryState(null)` uses its
serialized default image definition. Its state-zero texture is
`CountryState_Western_1-2`, not the UK country tile. The cooker makes a
static 80×80 tile from the original local input. The build carries this
as app-local media, so the existing external data package and saves do
not change. This fixes the displayed image, not Unity's camera
animation or the full country-actions overlay.
