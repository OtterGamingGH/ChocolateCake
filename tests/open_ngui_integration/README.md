# Opt-in Vita NGUI integration

This uses the exact pinned vitaGL single-texture vertex-tint stages described
in [PAIR.md](../shader_portability/ngui_tint/PAIR.md), compiled with the open
compiler. Only the checksum-verified pair is embedded; no external module is
copied or loaded by this integration.

Pass `CC_OPEN_NGUI_INPUTS=/path/to/exact-pair` in the environment for
`vita/build.sh`, or `-DCC_OPEN_NGUI_INPUTS=/path/to/exact-pair` at configure time
for `vita/aot`. The pair directory contains `ngui.v.gxp` and `ngui.f.gxp`.
Leave the option unset for the unmodified stock path.

The opt-in hooks the legacy, bounded textured `cc_widgets` quad path. It
keeps the existing texture upload and straight/premultiplied blend choices,
uses the current projection, modelview and texture matrices, and retains
vitaGL's GL_QUADS triangle diagonal. The compiled GXP requires matrix rows,
so the column-major values returned by GL are uploaded with transpose.
Unsupported states or initialization failures fall back to the original
renderer; a failed submission is not replayed on top of any partial draw.

## Run the fixture

```sh
bash tests/open_ngui_integration/build-vita.sh \
  /path/to/toolchain /path/to/exact-pair /new/fixture
bash tests/open_ngui_integration/replay-vita3k.sh \
  /path/to/Vita3K-AppDir /new/fixture/draw.vpk /new/replay
python3 tests/open_ngui_integration/check_capture.py /path/to/actual-present.png
```

The VPK invokes the real `cc_widgets` implementation on two synthetic atlases
with varying per-vertex tints, four quads and both blend modes. Replay
requires a completed submission and a clean app exit. The optional pixel
check compares 16 RGB samples from an actual 960×544 hosted Vita3K
presentation against an independent CPU texture, interpolation and blending
reference. An observer can build with `CC_NGUI_FIXTURE_FRAMES=8` to make the
short-lived presentation easier to capture. The fixture screenshot is not
gameplay; it uses no game data.

The full game's startup module check stays in place. This does not cover the
intro, terrain, other shader variants, game UI parity, or physical Vita
performance. The experimental path expands quad data into bounded client
streams instead of taking the stock VBO geometry cache path; it is not
an FPS improvement claim.
