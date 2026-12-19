# Opening movie on Vita

The AOT launcher starts the original local movie before world and managed
loads. AVPlayer is used first when available. If it cannot start or gets
no frame, the launcher tries a replaceable app-local open video decoder.
Skipping, natural end, or a later stall after the first native frame
does not restart the film. Hold Cross or Start to skip after the launch
button has been released.

The open component reads only the existing local `Content/media/intro.mp4`
and returns decoded frames and stereo PCM through a small callback
interface. It is loaded for the intro and unloaded before normal play.
If the module path is absent, the game still goes to its normal title.
Nothing here adds or replaces a system module. Keep game data and
Vita shader prerequisites separate.

## Build the app-local component

Use the matching VitaSDK. For the verified build, the FFmpeg source
revision is `bfc1195a2bc9b3d88cd4d1fddfb23193a6ef08ee` (n7.1.6).
The corresponding source archive includes the exact sources, applied
changes, module adapter, versioned callback headers and build recipe.
Use an unpacked corresponding source tree or an exact FFmpeg checkout.
The build script verifies/applies the small source patch and enables
only local MOV/MP4, software H.264/AAC and PCM conversion.

```sh
export VITASDK=/path/to/vitasdk
bash tools/open-intro/build.sh /path/to/ffmpeg /path/to/new-decoder-build
```

For a local VPK build, put the produced `open_intro_codec.suprx` at
`modules/open_intro_codec.suprx` under the stage, and include the exact
FFmpeg `COPYING.LGPLv2.1` as `LICENSE-FFmpeg-LGPL-2.1.txt` plus
`tools/open-intro/NOTICE-FFmpeg.txt` as `NOTICE-FFmpeg.txt` in the
stage root. Provide the corresponding source archive alongside any
distributed module. No dependency or movie is downloaded by the game.

## Verification

- Verify startup with and without the app-local component. The
  `tests/startup_span.py` no-video test excludes real movie playback
  so the original opening fade is not mistaken for a startup flicker.
- With the component, check first frame, completed frame and PCM counts,
  module unload, and arrival at the normal title. Separately check skip.
- An emulator's frame count and audio buffer submits are not physical
  Vita performance or listening checks.
