# CakeTex: offline texture triage

The CakeTex v2 guide calls for per-texture format selection instead of global
recompression. This stage scores a single decoded base-level image. It leaves
the source file untouched and does not change the renderer or the data pack.

```sh
python3 tools/caketex.py /path/to/texture.png --usage map-art --color-space srgb \
  --atlas world --filter linear --wrap clamp --render-size 480x272 > quality.json
python3 tests/test_caketex.py
```

The report records the source fingerprint, dimensions, declared usage and
sampling metadata, encoder versions, logical payload sizes, and the decision.
The pilot round-trips RGBA4444 and Pillow's DXT5 (BC3) encoder when available.
BC3 requires complete 4×4 blocks in this implementation. RGBA8888 is the exact
decoded baseline. PVRTC is explicitly unavailable rather than estimated.

Scoring compares source and candidate over black and white in linear light
at native dimensions and, optionally, at the requested display size. It checks
global error, worst pixel error, contour error, alpha error, and the worst
per-channel 8×8 tile SSIM. Resampling for the display-size check is a software
approximation, not a match for the Vita GPU. Declare the input's color space;
the tool does not apply embedded color profiles.

Country-ID textures, data masks, font atlases, unclassified images, and
mipmapped textures keep their original bytes. This includes palette indices
that cannot be reconstructed from colors alone. Use `--override keep_source`
to protect another image. Any suggested format is an offline recommendation:
Vita layout, alignment, mips, sampling, upload, memory usage and rendered
parity still need target checks before a format can be enabled in-game.

## Original and cooked inventories

```sh
python3 tools/caketex_sources.py /path/to/PlagueIncEvolved_Data \
  --stage /path/to/BuildStage > texture-audit-local.json
python3 tools/caketex_stage.py /path/to/BuildStage > cooked-textures-local.json
python3 -m unittest discover -s tests -p 'test_caketex*.py'
```

The optional UnityPy audit reads top-level serialized textures (including cube,
array and render-target types), size, raw color-space and alpha flags, mips,
sampler/wrap fields, streamed bytes, and observed Sprite/Material/Font links.
For the pinned source only, it also resolves the seven NGUI UIArchive atlases
with their original region counts. It does not decode original pixels, infer
runtime opacity, or make unresolved materials, masks, fonts or IDs eligible for
lossy conversion. Unknown roles keep the source. It doesn't inspect external
mods or runtime-created textures.

The matching local install returned 711 records: 697 Texture2D (343 with more
than one mip), 3 cubemaps and 11 render targets; no arrays in this revision.
All 103 Sprite references and 369 of 413 observed Material texture references
resolved. The seven checked NGUI atlases contained 3,388 original regions.

The stage-only verifier has no UnityPy dependency. It checks lengths, dimensions,
pixel byte hashes, atlas rectangle bounds, and lossless policy of 30 known
standalone and embedded image layouts (62,169,016 pixel bytes in the matching
local build). Reconciliation distinguishes observed source IDs from repacked
atlas groups; it does not assert pixel identity for transformed art. Unparsed
containers and non-pixel trailers remain explicit limits. Neither command
changes staged files, enables a new encoding, or tests native GPU sampling.
