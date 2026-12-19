# ChocolateCake 01.17

## Setup and input

On Vita, tap the editable name or press a direction on the D-pad. The game passes the previous name to the system IME. Confirm to commit the name, then use Continue, Cross or Square to start. Triangle randomizes outside the dialog. Cancel and blank input preserve the previous name. The 20-unit limit follows the game's UTF-16 field. A character using a surrogate pair occupies two units. Latin text is the best-tested display path.

The native player uses sceImeDialog and holds its buffers in native storage while the dialog is open. It presents common-dialog frames and suppresses menu input until the opening or closing input has been released. The Linux probe uses desktop SDL text input. See linux/README.md. There is no custom grid keyboard.

The port's top setup tabs, control strips, main-menu trophy shortcut, trophy overlay, extra status text and Xenolith diagnostic counters were removed. The local achievement list remains accessible through Help & Info and About. Multiplayer, online rankings and Scenario Creator remain hidden. The unused space in the original title panel is retained.

## What came from the supplied game

This pass inspected the original managed game UI with ILSpy. The earlier native UnityPlayer inspection and its limits are in REFERENCE-01.16.md.

- The UI exporter now stores 24 widget trees with 692 nodes. The two packed atlas pages have 97 and 290 regions, with 53 event tiles. The managed renderer reuses the loaded panels. Cure uses its blue setup and statistics variants.
- The gene and advisor screen calls CGSGeneSubScreen.ChooseCategory and ViewGene. GeneTypeButton.ChooseGene populates the slots. The standard progress bar uses GetProgress. Cure computes its fraction from available advisors. Local input, unlock storage and choice persistence are handled by the port.
- The name and summary layout uses the game's own panels and CGSNameSubScreen field limit. The random button uses the game name generator.
- The overview calls CDiseaseStatsSubScreen.Refresh for its statistics. It uses the 3D specimen, the game's evolution order and event dates, and leaves unused history rows blank. The chart follows the disease graph series, including Xenolith's additional series. The port limits each series to 181 samples and batches the segments together. This bounds mesh size. There was no Vita frame-rate measurement.

## Checks and limitations

Both the ARM player and Linux player were rebuilt. This VPK was built with CC_REQUIRE_CAPUNLOCKER=0. The archive checks verified the VPK's CRCs and compared 21 shared files across targets. The native executable differs from 01.16. The desktop setup probe passed again from an independently unpacked release.

The tests under evidence/01.17 cover 29 menu routes with all 36 official scenario setup and back paths, 11 setup cases, seven music selections, Classic day 9 and Xenolith day 3 save and restore, and two Xenolith impacts and purchases. The menu probe checks screen visits. It does not finish 36 scenarios. The desktop tests use offscreen graphics and a dummy sound device. Music selection checks cannot establish hardware audio quality.

Run tests/ime.sh with a host C compiler to exercise the actual Vita adapter against simulated Mono buffers and dialog calls. Test initial value ownership, concurrent opens, pending state, commit, cancellation, error paths, termination and length handling. The test does not display a Vita keyboard.

The brief Vita3K attempt indexed CHOC00001 version 1.17 and timed out after 14 seconds. The host logged a socket permission error. No guest boot or device keyboard is verified. Windows reference execution under Wine remains unverified. The comparison image shows Linux 01.16 and Linux 01.17 at 960 × 544, captured under matching input sequences. It is not a Windows reference capture.

Input routing, chart rendering, parts of the scene composition, clipping, fonts, lighting, animation and several secondary screens still use port code. Full Unity parity, feature completeness and physical Vita performance remain open.

## Reproducing the checks

Use the matching PC installation and game assemblies with tools/stage.sh to build a fresh stage. Rebuild both native players for the new internal calls. Install the matching managed assemblies and controllers.bin together. The original installation, raw decompiler output, development SDK and external Vita game data are excluded from this source snapshot.

On Linux, use ./run.sh with --probe, --probe-xenolith, --probe-setup, --probe-menus or --probe-music. The setup probe automatically removes its temporary test profiles. Other probes print a fresh evidence directory.

For subsequent major changes run `python3 tools/checkpoint.py <version>-<feature>` from the ChocolateCake source directory. Use a new label each time. The helper creates the ZIP outside the source directory without overwriting an earlier archive and reopens it to verify every byte. Preserve that file alongside the release sources.
