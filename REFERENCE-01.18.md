# ChocolateCake 01.18 · External data

## Vita installation

1. Back up your existing saves. Keep your current `ux0:data/Evolved` folder. This is the same CHOC00001 app as before.
2. Extract **ChocolateCake-01.18-data.zip** to `ux0:data/` and merge the top-level Evolved directory. Check for `ux0:data/Evolved/Content/pack.id` and `ux0:data/Evolved/Runtime/Managed/Player.exe`. Do not create a second Evolved folder inside the first one.
3. Install **ChocolateCake-01.18.vpk** in VitaShell and start ChocolateCake. The existing kuBridge and libshacccg.suprx requirements still apply. The distributed binary uses CC_REQUIRE_CAPUNLOCKER=0.

The 01.18 data ZIP is complete for this build. You can install on a clean device without the 01.01 data or textures. Existing copies of those files can stay in place for rollback. The upgrade never deletes anything automatically. Older VPKs may still need the old files. Keep user saves, custom scenarios, unlocks and settings in their original locations.

The ZIP includes executable managed assemblies. Use the matching pack from the same build. The launcher checks its identifier and file sizes before starting the game. If it reports a missing or mismatched file, extract the matching pack again and verify the folder structure. In the extracted Evolved directory you can run `sha256sum -c files.sha256` on Linux to detect corruption of individual files. That full scan runs during packaging. The launcher avoids hashing hundreds of megabytes on every boot.

## File layout

| Location | Contents |
| --- | --- |
| VPK | eboot.bin, param.sfo, icon0.png, pic0.png, two LiveArea images and template.xml |
| Evolved/Content | Maps, original music and effects, videos, front-end graphics, game tables and compact menu streams |
| Evolved/Runtime | Managed game code, Mono assemblies and configuration |
| Evolved/licenses | License files and bundled vitaGL source |
| Evolved/ | Existing player saves, options and custom scenarios. The archive adds a checksum manifest. |

The old VPK was 293,278,231 bytes. The new VPK is 2,557,918 bytes, a 99.13% reduction. The game data is 299,432,603 bytes compressed and about 407 MiB unpacked. The small install package still needs that separate data download. A complete new install uses about 410 MiB before filesystem overhead and saves. Earlier builds placed a large copy of the PC installation in the external folder. The compact extractor keeps only the two shared asset ranges actually read by the prefab and title loaders. It repacks those streams to 259,747 and 2,077,388 bytes and regenerates the index and cover offsets as a pair.

## Linux

Extract ChocolateCake-01.18-Linux-x86_64.tar.gz. Extract the same 01.18 data ZIP **inside the extracted Linux launcher directory**. The resulting Evolved directory should sit next to run.sh. Run `./run.sh` to play. Linux uses its desktop Mono native libraries and the shared external class library. It retains the desktop profile location. See linux/README.md for controls. Each probe uses its own profile.

## Building the pair

Use the original Windows game installation and the toolchain described in the earlier notes. This build used Python 3.11 or later, the 20261124.972.1 hard-float SDK, the Stardew Vita v1.01 toolchain and a vitaShaRK build with shark_set_shader_association_path. From the source directory with VITASDK, CECIL and the native dependencies configured, use a fresh stage and fresh output names.

```bash
export CC_REQUIRE_CAPUNLOCKER=0
bash tools/stage.sh "$GAME_DATA" ./stage
bash vita/build.sh "$TOOLCHAIN" /usr/include/mono-2.0 ./stage ./ChocolateCake-01.18.vpk
bash linux/pack_external.sh ./stage /usr ./ChocolateCake-01.18-Linux-x86_64
```

The Vita builder writes the VPK and matching -data.zip side by side. The optional fifth argument changes the data output name. Stage generation keeps the unmodified PC widget index for the old standalone desktop builder and generates a second, compact index for this packaging scheme. The Vita compiler includes the compact header first. The external builder hashes the staged data before and after compilation, checks the pairing and verifies the completed archive. Regenerate the pair when any shipped file changes. The source archive excludes the PC installation and SDK.

## Checks

After unpacking the Linux launcher and matching pack, run the following from the source directory. Use absolute archive and launcher paths.

```bash
python3 tests/external_data.py "$VPK" "$DATA_ZIP" --probe "$LINUX_LAUNCHER_DIR"
for mode in probe probe-xenolith probe-music probe-menus probe-setup; do
    "$LINUX_LAUNCHER_DIR/run.sh" --"$mode"
done
```

The checks read the launcher's compressed SELF segments, compare the embedded pack identifier, verify all 117 payload hashes and test the preflight error paths using disposable directories. Linux exercised the external file layout with no app0 resources. An 01.17 save loaded on day 9 and its bytes stayed unchanged. All 15 frames of the setup-to-evolution comparison matched the previous Linux build. The old Xenolith probe sometimes stopped while the second meteor was still in flight. Its revised Linux-only test allows up to 120 additional frames for that impact after restoring the save. It keeps both impact and purchase assertions. All six follow-up runs passed. The music test now saves Xenolith before the crater notification can intercept Pause. Two seven-score checks passed, along with 11 setup cases and all 29 menu routes. These routes check setup and return paths for 36 official scenarios, without playing each campaign to completion.

Two brief Vita3K attempts indexed CHOC00001 version 1.18. The emulator logged a socket permission error and timed out before confirming guest execution. Physical Vita boot, external Mono resolution on the console and hardware performance remain unverified. These checks cover packaging and Linux regressions. They do not establish full Unity parity.
