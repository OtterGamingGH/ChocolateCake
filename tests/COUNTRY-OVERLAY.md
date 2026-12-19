# Country infection color

The original `CountryView.Initialise` starts with a clear
`_InfectColor`. In `UpdateSpreadWaves`, the single-player
whole-country overlay stays off through 20% local infected, zombie,
and dead share. Above that threshold, opacity ramps toward 0.25,
with values at or below 0.01 suppressed. The original effect
interpolates the disease palette toward its dead color using the
local zombie and dead fractions.

The original `Custom/Country Borders` material applies that color
in a separate alpha-blended pass. The port now carries optional
straight-alpha RGBA per country and composites it over the original
terrain mesh instead of using an immediate multiplicative land
tint for a lone infection. Because the port's existing terrain
export does not retain the Unity border mask pass, the original
border shader and localized infection particle system are not
claimed to be pixel-identical. Bubble meshes and effects are
untouched. Cure and Xenolith retain their distinct display logic.

There is also a separate Vita-specific issue where the cached land
target retains a bad color frame even if only one country has any
infection data. That failure occurs before the bubble is popped
and is not explained by this overlay behavior.

## Checks

- Compile `tests/map_infection_overlay.cs` with
  `player/MapInfectionOverlay.cs` to check the original visibility,
  opacity, and palette inputs.
- Run `python3 tests/country_overlay_draw.py` with SDL2 and OpenGL
  development libraries and Mesa software GL. It exercises the
  actual native draw: healthy land is untouched, the affected
  triangle blends at the original 25% cap, and framebuffer alpha
  and depth writes are preserved.
- A clean Linux Mono gameplay replay with the same managed and native
  rendering changes started Classic Normal in Saudi Arabia, collected
  the first red bubble, and saved/restored day 3. The captured
  low-prevalence map retained its terrain colors. This is separate
  from validation on Vita.

## Vita terrain flash

The short Saudi Arabia recording from the same game code captured a
red terrain frame even in direct mode and with explicit fixed-function
material colors. A cached red frame could persist. The Vita release
path computes the land vertex light from the existing geometry normals
and light constants before submitting the original textures. It keeps
the terrain cache and leaves the sea, menu renderers, and outbreak
effects on their previous paths.

In the matched continuous Vita3K probe, the CPU-lit variant did not
show the reproducible red terrain frame before the first bubble.
The same route still collected the real bubble and saved and restored
day 10. Normal terrain through the new path is somewhat brighter in
the checked crops, so this is not a claim of exact lighting parity,
console FPS, or physical Vita validation.
