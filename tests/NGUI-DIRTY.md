# Dirty-only front-end Settings experiment

Normal builds enable this for front-end Settings. Set
`CC_NGUI_DIRTY_ONLY=0` for the diagnostic baseline. It skips presentation
when a slider is already at its limit, a tap leaves both the selected row
and value unchanged, or navigation wraps to the same row. Volume callbacks
and preference writes stay unchanged to isolate rendering work. Real
changes still present the screen. In-game Pause and genuinely animated
screens are not part of this experiment.

## Reproduce

Build the patched Linux AOT player with profiling enabled and use the same
verified data pack in both cases. Run the same package with the switch
disabled and enabled through the comparator:

```sh
python3 tests/ngui_dirty_compare.py /path/to/profiled-package \
  /path/to/profiled-package /path/to/new-results --toggle --repeat 5
```

The cache stays at 13 MiB and the same lookup policy, data, input and
software renderer are used. Captures check the pixels visible at each
input tick, carrying the last visible frame forward across a skipped
swap. The timed trials alternate the two policies and do not capture
screenshots. Whole-route time includes startup and unrelated processing.
Use the complete middle 60-poll windows to look at steady Settings draws
separately. These are Linux results, not Vita frame-rate measurements.

## Linux AOT results

With the same native binary and asset data, all 175 checked visible
input ticks matched byte for byte. Additional short touchscreen and
one-row probes also matched all 27 checked ticks. Those probes confirmed
that moving focus to a different slider and changing a real value still
drew, while repeating the same tap or wrapping to the same row did not.

| Input during Settings | Steady draw calls per 60 polls, off → on | Whole-route median elapsed time, off → on |
| --- | ---: | ---: |
| Idle | 0 → 0 | 0.67 → 1.10 s |
| Repeated input at maximum volume | 180 → 0 | 0.97 → 0.72 s |
| Repeated navigation in a one-row tab | 165 → 0 | 1.59 → 0.72 s |
| Alternating real volume changes | 180 → 180 | 1.07 → 0.92 s |

Elapsed medians came from five alternating warmed pairs. Even the idle
and true-change controls varied in elapsed time, so don't extrapolate these
wall times to a general game speedup. The middle-window draw counts
were unchanged across repetitions. In the full one-row run, the optional
path made 71 instead of 503 texture uploads, with unchanged cached-payload
peak. A real Vita benchmark is still needed before drawing any hardware
performance conclusion.

A second five-pair run also recorded process CPU time (user plus system
time from the launcher and its children). The max-volume route went from
1.26 to 0.72 CPU seconds, and the one-row route from 1.99 to 0.69 CPU
seconds. Those are workload-specific measurements. The experiment retains
the existing renderer behavior for idle menus and animated gameplay.

## Combined with lossless texture pages

With both changes together, all 175 visible ticks still matched the
off/off control on Linux AOT. The three key steady checks were
180 → 0 draws for repeated clamped volume input, 165 → 0 for one-row
navigation, and 180 → 180 when the volume really changed. The idle
control remained at zero. This confirms the combination; the run
was concurrent with a cross-build and is not a timing benchmark.
