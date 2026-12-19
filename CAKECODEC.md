# Off-device texture and audio candidate check

With a **local** ChocolateCake stage already generated:

```sh
python3 tools/cakecodec.py /path/to/stage > codec-quality-local.json
python3 tools/cakecodec.py /path/to/stage --all-audio > codec-quality-all-local.json
python3 tests/test_cakecodec.py
```

The report only describes local assets. Candidate media is temporary and
must not be distributed. None of these candidates are enabled in the port.

- Textures: screen the original ocean, sky and cloud base levels against
  RGBA4444/BC3 using linear-light composites over black and white, at native
  and half size. For repeating textures, measure changes in the signed color
  step across opposite edges. This is a conservative proxy, not captured
  in-game/GPU sampling. The logo and country lookup bytes stay exact. Each
  asset also has a bounded, byte-exact gzip storage candidate. That saves
  extracted bytes only if runtime loading is validated; it does not lower
  GPU residency, and may not save space over the existing data ZIP.
- Audio: use installed FFmpeg to compare FLAC and Vorbis q6, plus q10 on
  music. Decode into a bounded temporary file and reject any frame-count
  mismatch. Score each channel on RMS/SNR, peak error, block transient
  peak change, newly full-scale samples, and the change to the signed
  whole-file boundary step. Effects require an exact PCM decode. A
  null SNR means zero measured error. These are engineering gates,
  not a substitute for listening or profiling the real mixer.
- Size: distinguish extracted size, codec payload and the current data ZIP's
  estimated raw deflate payload (level 4, excludes container overhead).
  Unmodified RGBA and PCM are still the runtime format. Before shipping a
  compression choice, verify matching packaged versions, cue and loop
  behavior, decode time/memory on Vita, and appearance in-game.
