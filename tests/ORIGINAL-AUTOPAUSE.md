# Original Auto Pause Game option

The General tab now uses the original Classic and Cure **Auto pause game**
selectors. The build cooks the two bounded hierarchies and one missing
Cure arrow region into app-local `frontend/auto-pause.bin` (COP1).
The existing controllers archive and external pack ID are unchanged.
The original `OptionsSelector` sets and moves the localized Off/On fields.
The local Vita settings adapter keeps using `auto-pause.cfg` and the
existing campaign auto-pause behavior.

Desktop-only Settings (including resolution, window mode, input remap,
and reset progression) are not activated. Clouds, cursor speed, and large
descriptions keep their existing controls and preferences, now labeled
**Vita port options** so they are not described as original PC widgets.
Without the app-local companion, the older port's Auto-pause news row,
input behavior and settings file still work, under the same port label.

For Linux verification, build the matching Mono development package with
profiling, then install the app-local companion next to the executable:

```sh
python3 tests/original_autopause.py /path/to/linux-package
```

This checks rendered Off/On changes, touch and controller input, Back,
persistence across a Classic → Cure → Classic sequence, and the fallback.
The idle trace checks three whole 60-poll windows without reflow or
swaps on the host. This is not a Vita performance measurement.
