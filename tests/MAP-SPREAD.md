# Original campaign spread effects

The map uses the source game's live and dead germ sprites, tint weights,
collider-derived deposition density, and infected ship/plane trail tint and
spacing. The cooker extracts a small `CCD2` payload from a matching locally
owned original game. It is app-local media in a Vita VPK and optional on old
tools or data; the renderer never substitutes a fake map dot if the asset
is absent. The same 127-file external data pack remains compatible.
No extracted artwork, private inputs, save data or logs belong in Git.

The Vita implementation keeps bounded, stable points on the land mask and
a short ring of route deposits. It batches them before clouds without
creating a render texture for each country. The same input produces the
same sampled positions without consuming simulation RNG. The original
Unity implementation has longer and denser accumulated trails and separate
specialized render-texture passes. This is not pixel-exact parity. It does
not add the original Cure or Xenolith particle pipelines, change local
country tint thresholds, or change infection, travel, deaths or DNA.

## Checks

- `python3 -m unittest discover -s tests -p test_vita_spread_packaging.py`
  exercises a synthetic local sprite pack, backwards compatibility and
  malformed length, palette weights and geometry. No original data needed.
- The actual Linux launcher loaded a disposable day-337 Classic Necroa
  save. With the cooked companion installed, the real native submit path
  received 277 land stamps on the first paused map submission. The
  equivalent launcher without the companion loaded the same save without
  those stamps. The paired paused frame changed 6,248 RGB pixel positions;
  three pre-map frames were byte-identical. Both runs completed the same
  save check. A separate live replay submitted an actual ship/plane trail
  stamp after restored travel progressed.
- Read [Country infection color](COUNTRY-OVERLAY.md) for the separate
  material tint and whole-terrain flash test. A localized sprite is not
  the Vita terrain flash.
