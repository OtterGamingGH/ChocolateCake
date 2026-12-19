# Plague Inc : Evolved 01.23

The Vita title and short title are both Plague Inc : Evolved. The title ID remains CHOC00001. Use the [shared build guide](AGENTS.md) for staging, testing, backups and the isolated SDL device monitor.

The exporter imports eight additional widget trees, including Classic and Cure pause windows, confirmation dialogs, option tabs and audio panels. The game selects the warning for the current save history. Original handlers supply the audio percentages and slider positions. The Vita session handles the final save, restart and exit operations. Other settings, campaign screens, offline functions and some menu transitions still use port-specific presentation.

The selector clips axis-aligned geometry at the soft edge boundaries. Rotated geometry retains vertex fades. The original Flow.dll supplies water phases and Evolved controls the speed. The fixed-function renderer approximates per-pixel flow and specular lighting. Four cloud tiles share a draw call. Full shader and menu parity remains unverified.

[Linux results](evidence/01.23/f-probe-menus.txt) cover 33 routes including 36 official scenario setup paths. The original Fake News scenario reported a Portuguese string issue during the English test. The complete intro and skip probes passed on Linux. The [Vita3K smoke test](evidence/01.23/vita3k.txt) reached managed startup with dummy sound. AVPlayer was unavailable in the headless profile. No physical Vita test was performed.
