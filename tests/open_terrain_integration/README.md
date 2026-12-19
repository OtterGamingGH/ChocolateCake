# Optional open terrain shader integration

The port can optionally submit the opaque-material land vertices through the
same verified open texture×vertex-tint pair as NGUI, using a distinct program
and VAOs. This does **not** make the game independent of the runtime shader
compiler. It does not affect the launch gate or use the incorrect stock lit
GXP emitted by the open compiler. Ocean, flow, clouds, and unrelated draws
remain on their existing paths.

Build the Vita Mono target with `CC_OPEN_TERRAIN=1` and
`CC_OPEN_NGUI_INPUTS=/path/to/verified/gxp-pair`; for Vita AOT, set
`-DCC_OPEN_TERRAIN=ON -DCC_OPEN_NGUI_INPUTS=/path/to/verified/gxp-pair`.
Both are off by default. The paired GXP is the exact previously validated
single-texture/color-array pair; the existing build validates its pin.

Land retains the original float normals and computes only the directional
Lambert scalar at mesh loading. It supplies full float4 position/UV streams
and uploads separate material colors only for changed per-batch tints.
Classic, selected, and Xenolith tint formulas are shared with the stock draw.
The stock opaque material has zero specular/emission RGB, one directional
light, identity modelview/texture matrices, and no normal normalization.
The custom draw gets the exact original camera projection (no GL matrix
readback), transposed at upload for the confirmed row-vector GXP layout.
Neither draw helper changes the callers' depth, blend, or scissor settings,
and it restores program 0, VAO 0 and unbound array buffers. It only uses the
world path's known default VAO, texture unit 0 and identity texture state.

The stock buffers remain available for fallback. The experimental copy has
a 100,000-vertex budget: up to about 5.2 MB for the extra static geometry,
colors, and Lambert data, not counting the bounded temporary upload workspace
or allocation overhead. An oversized or failed open mesh load frees the
experimental copy and uses stock. An optional failure before a draw uses
stock instead; a draw already attempted is never replayed over that same
blend/depth target. No GPU framebuffer reads or compiler calls are added to
the world renderer. This is not a hardware performance claim.

## Isolated fixture

Build with the pinned VitaSDK and vitaGL setup, then run in Vita3K 4696:

```sh
bash tests/open_terrain_integration/build-vita.sh /path/to/toolchain /path/to/gxp-pair /new/build
bash tests/open_terrain_integration/replay-vita3k.sh /path/to/Vita3K-AppDir /new/build/draw.vpk /new/run
```

This standalone synthetic program calls the real terrain setup, vertex
prelighting, upload cache and draw functions. It does not load the game or
a proprietary module. It checks 72 draw calls and four tint uploads across
24 repeated passes, with a single final presentation. It tests that the
program leaves blend/scissor/depth enabled as specified. An optional build
with `CC_TERRAIN_CAPTURE=1` holds the frame for a separate renderer capture;
`check_presented.py` checks the foreground blend, depth-protected region,
projection and scissor boundaries in an authentic 960×544 capture. Guest
`glReadPixels` was not reliable in this headless profile and is not used.
