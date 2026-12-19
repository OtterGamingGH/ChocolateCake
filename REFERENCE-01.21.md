# ChocolateCake 01.21 experimental

## Installation

The [README](README.md) lists the correct package for each starting version. Merge the matching Evolved directory under ux0:data and install the VPK over CHOC00001. Use the existing kuBridge and libshacccg.suprx setup. CapUnlocker is optional in the supplied build. Native trophy support needs NoTrpDrm under `*main`. See [TROPHIES.md](TROPHIES.md) for the two new communication IDs, the 13 PC-only or excluded entries, and the difference between local and system platinum. No separate icon download is needed.

## Release verification

The [file hashes](evidence/01.21/sha256.txt) identify the exact tested packages. Both [reference trophy packs](evidence/01.21/reference.txt) were downloaded for comparison and remain separate. No previous release or profile needs to be removed.

| Area | Result |
| --- | --- |
| [Launcher and data](evidence/01.21/data.txt) | Nine VPK entries and 117 external payload files. Both updates reproduce the full release contents. The 01.20 update also passed against 01.19. |
| [Menus](evidence/01.21/probe-menus.txt) | 29 Linux routes including entry and back navigation for 36 official scenarios. These navigation tests do not establish complete visual parity. |
| [Setup](evidence/01.21/probe-setup.txt) | Input boundaries, cancel and gene insertion checks passed. Actual Vita IME interaction is unverified. |
| [Campaign](evidence/01.21/campaign.txt) | Bacteria and Xenolith save and restore passed. The Xenolith probe recorded two impacts and two evolutions. |
| [Intro](evidence/01.21/intro.txt) | The Linux offscreen player drew all 2,309 frames over 96.34 seconds, queued 18,479,680 audio bytes to the dummy device and continued into a campaign. This does not test the Vita AVPlayer path or audible quality. |
| [Music](evidence/01.21/probe-music.txt) | Seven Linux selections with distinct PCM hashes, including special plagues and Cure. |
| [Artwork](evidence/01.21/packed-art.txt) | 16 exact JPEG matches and the supplied WebP. The external bank and 235 system tiles passed pixel comparison. A clean atlas import reproduced the icon bank and both TRPs byte for byte. |
| [Local progress](evidence/01.21/victory.txt) | Temporary profile tests covered premature platinum, stale Co-Op Mode flags, the Anti-Vax scenario exclusion, Highway to Hell, both strain streaks and selected campaign wins. Outcomes were injected in these tests. |
| [Native service](evidence/01.21/trophy-service.txt) | A simulated service covered both completion orders, failed writes and verification reads, missing contexts, replay and restart. System dialogs and notifications remain unconfirmed. |
| [Vita3K](evidence/01.21/vita3k.txt) | A ten-second OpenGL run indexed version 1.21 and timed out before confirming guest startup. No retail Vita was connected. |

## Audio

The output pump runs at priority 112 with the default CPU mask. It rotates three output buffers and reads two queued 1,024-frame blocks. At 48 kHz each block lasts about 21.3 ms. The mixer uses priority 120 and the separate streaming thread reads directly from a kernel descriptor on Vita. Only prepared samples reach the output thread. A short read can be retried, a failed output port can reopen, and starvation fades down and back up. None of these measures can hide an indefinitely delayed mixer.

The [host device simulation](evidence/01.21/audio-device.txt) used staged music and a paced stand-in for the Vita audio port. It checked 82 sample-exact output blocks, a simulated 450 ms read stall, a partial read and retry, a 30 ms mixer stall, 32 overlapping cues, track changes and port recovery. Forcing a longer 110 ms mixer stall exhausted four output blocks. The reader and port errors in that report were injected. The [mixer runs](evidence/01.21/mixer.txt) observed no clipping on the test inputs. Neither run measures real Vita CPU usage or guarantees clean hardware playback.

For hardware testing, let the intro finish, then move repeatedly between the main menu, disease picker and campaign. Try a special plague with effects playing. After exiting, inspect `ux0:data/ChocolateCake/runtime.log`. Rising music_gaps indicates the stream ran dry. Rising mixer_empty means the prepared queue ran out. The late counter tracks large output intervals. Check read_errors and port_errors separately. Also verify both trophy setup results and repeat a previously successful unlock after restarting.

To repeat the principal checks from the source directory, use an extracted Linux build with the full data in place, the original compile stage and the supplied test scripts. The audio tests need a host C compiler. Trophy-specific commands appear in TROPHIES.md.

```bash
bash tests/audio.sh
bash tests/audio.sh stall
bash tests/audio_device.sh stage/sce_sys/media
player=ChocolateCake-01.21-Linux-x86_64
python3 tests/external_data.py ChocolateCake-01.21.vpk ChocolateCake-01.21-data.zip --probe "$player"
for mode in probe probe-xenolith probe-setup probe-menus probe-music probe-intro
do
    CC_MATRIX_TEST=1 "$player/run.sh" --"$mode"
done
```
