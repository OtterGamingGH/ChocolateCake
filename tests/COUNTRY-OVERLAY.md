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
