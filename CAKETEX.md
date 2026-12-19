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

## Original-source inventory

```sh
python3 tools/caketex_sources.py /path/to/PlagueIncEvolved_Data > original-textures-local.json
python3 tests/test_caketex_sources.py
```

This optional read-only UnityPy audit records serialized sizes, color-space
and alpha-optional flags, mip counts, filtering/wrap settings, streamed
sizes, and observed Sprite/Material links. It doesn't decode or export
pixels: an alpha-optional flag isn't an opacity result, and a material
reference isn't a proof of runtime usage. Unknown semantic roles always
keep the source. It scans the top-level Unity asset serializations and
`level0`; custom NGUI atlases still need dedicated linkage.

The matching local install returned 697 Texture2D records, 343 mipmapped.
All 103 Sprite texture links resolved within the scan; 369 of 413 material
texture links resolved. The 44 other links remain explicit, not guessed
or marked safe for compression. No SpriteAtlas objects were serialized
in this scan. This doesn't rule out custom atlas packing.
