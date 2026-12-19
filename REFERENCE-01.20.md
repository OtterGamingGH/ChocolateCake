# ChocolateCake 01.20 experimental

## Install on Vita

1. Keep the existing Evolved folder. Back up your saves before upgrading CHOC00001.
2. With complete 01.18 data, extract **ChocolateCake-01.18-to-01.20-update.zip** into `ux0:data/` and merge the Evolved folder. For a fresh install, an older data layout or damaged data, use **ChocolateCake-01.20-data.zip** instead. The full data also works over 01.18. Neither ZIP changes save files, scenarios, settings or awards.
3. Check that `ux0:data/Evolved/Content/pack.id` and `ux0:data/Evolved/Runtime/Managed/Player.exe` exist. Install **ChocolateCake-01.20.vpk** over CHOC00001 with VitaShell. The usual kuBridge and libshacccg.suprx requirements apply. CapUnlocker is optional in this build.
4. For system trophies install [NoTrpDrm](https://github.com/Rinnegatamante/NoTrpDrm) under `*main` in the active taiHEN config and reboot. Use the actual path of NoTrpDrm.suprx. You can play with local awards if NP setup fails. See [TROPHIES.md](TROPHIES.md).

Press Cross or Start to skip the startup movie. If a button was held at launch release it first. To check a device run, open `ux0:data/ChocolateCake/runtime.log` after exiting. Look for the frame count, NP Trophy setup result, and stream underrun count. An abrupt crash can prevent the final count from being recorded.

## Changes

- The supplied CHOC00001 dump and 01.18 executable identified a crash inside the Bacteria preview shader link. The Vita and external Linux paths now sample the original tangent-space normal map once when loading a specimen and use vertex lighting for the rotating mesh. Fine highlight detail can differ from Unity. See evidence/01.19/menu.txt.
- The Vita launcher calls AVPlayer before menu music opens the audio port. A dedicated thread handles the movie audio. The player drains the port before handing it to the game and logs decoder timeouts.
- The game mixer rotates three aligned output buffers, reads ahead up to 64 blocks of stereo PCM, smooths volume changes, and fades the music during stream loss and recovery. Effects can still play during a slow read. This requires testing on a physical Vita.
- The VPK contains the executable, six shell files and the native trophy archive. All game content and managed code stay under Evolved. The launcher checks the data identifier and expected sizes. To verify all hashes on Linux, run `sha256sum -c files.sha256` inside the extracted Evolved folder.

## Linux

Extract **ChocolateCake-01.20-Linux-x86_64.tar.gz** and unpack the full data ZIP inside its folder, with Evolved next to run.sh. Run `./run.sh`. With ffmpeg installed, the intro plays in the same window. Enter, Space, Escape or a click skips it. Use `./run.sh --skip-intro` for direct startup. See [linux/README.md](linux/README.md).

## Build and verification

Use the original PC files, Mono, Mono.Cecil, Python with UnityPy and Pillow, the VitaSDK 20261124.972.1 hard-float toolchain and the Stardew Vita v1.01 toolchain described in the earlier notes. Use fresh output names. Set VITASDK, CECIL, GAME_DATA and TOOLCHAIN before building.

```bash
export CC_REQUIRE_CAPUNLOCKER=0
bash tools/stage.sh "$GAME_DATA" ./stage
bash vita/build.sh "$TOOLCHAIN" /usr/include/mono-2.0 ./stage ./ChocolateCake-01.20.vpk
bash linux/pack_external.sh ./stage /usr ./ChocolateCake-01.20-Linux-x86_64
desktop="$PWD/ChocolateCake-01.20-Linux-x86_64"
unzip -q ChocolateCake-01.20-data.zip -d "$desktop"
python3 tests/external_data.py ChocolateCake-01.20.vpk ChocolateCake-01.20-data.zip --probe "$desktop"
python3 tests/trophies.py ChocolateCake-01.20.vpk stage "$desktop"
bash tests/victory_awards.sh stage "$desktop"
bash tests/audio.sh
bash tests/audio.sh stall
for mode in probe probe-intro probe-menus probe-music probe-setup probe-xenolith; do
    "$desktop/run.sh" --"$mode"
done
```

The optional tools/data_update.py takes old and new full data ZIPs and a new patch filename. It checks every merged payload hash. The build preserves the ARM ELF under stage for symbolication. The release includes compressed text symbols in evidence/01.20.

## Observed results

Linux ran all 29 menu routes with 36 official scenario setup and back paths. It passed 11 setup checks, seven music selections, standard save and reload, a Xenolith run with two impacts and two purchases, and seven simulated end-game outcomes. The movie test decoded 2,309 frames, presented 2,302 and queued 18,479,680 bytes for the dummy SDL audio device. The menu and campaign followed without a restart. The run did not measure perceived audio quality.

The Vita3K check indexed 1.20 and timed out before confirming guest execution. Physical Vita menus, the AVPlayer path, audio quality and native trophy registration need confirmation. The evidence/01.20 directory contains the test output. The checks only cover the listed paths. No full comparison with Windows was performed in this pass.
