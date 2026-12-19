# Off-device texture and audio candidate check

With a **local** ChocolateCake stage already generated:

```sh
python3 tools/cakecodec.py /path/to/stage > codec-quality-local.json
python3 tools/cakecodec.py /path/to/stage --audio-only --all-audio --require-complete-audio > codec-quality-all-local.json
python3 tools/cakeaudio_sources.py /path/to/PlagueIncEvolved_Data > audio-sources-local.json
python3 tests/test_cakeaudio_sources.py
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
- Audio: use installed FFmpeg to compare FLAC, IMA ADPCM WAV, and Vorbis
  q6 (also q10 for music). The report records encoder capabilities, but
  ATRAC9 remains untested without a validated local encoder recipe.
  A bounded temporary decode must match the source frame count. ADPCM
  tail-trim diagnostics do not remove that gate. Score per-channel
  RMS/SNR, peak error, transient peak change, new clipping, and the
  signed loop-boundary step. Report clip RMS level, Hann-windowed energy
  across frequency bands, L/R balance and stereo side-to-mid energy as
  diagnostics, not loudness certification or listening tests. A null
  SNR means zero measured error; a null dB delta means an energy term
  was zero. Short effects require exact PCM.
- Inventory separates the original serialized Unity clips, loop flags
  and mixer pointers from the actually staged stereo PCM. Runtime-created
  bindings and original numeric loop points are not inferred. The strict
  stage check expects eight background scores and ten effect cues.
- Size: distinguish extracted size, codec payload and the current data ZIP's
  estimated raw deflate payload (level 4, excludes container overhead).
  Unmodified RGBA and PCM are still the runtime format. Before shipping a
  compression choice, verify matching packaged versions, cue and loop
  behavior, decode time/memory on Vita, and appearance in-game.

## Full local audio comparison

The matching cold-cooked stage contained all 18 expected runtime clips. The
read-only Unity inventory saw 163 AudioClip records in the four scanned
serializations, one serialized AudioSource without a clip/mixer assignment,
and no serialized mixer groups. It did not infer the original dynamic
routes. On FFmpeg 7.1.6, the 18 staged clips contained 277,828,460 bytes of raw
PCM (226,080,589 bytes of estimated level-4 ZIP payload). FLAC produced
83,958,177 bytes and decoded every clip sample-exactly, about 63% smaller
than the audio ZIP payload before container overhead. Untrimmed IMA ADPCM
WAV produced 69,944,988 bytes but every clip grew by 33–903 frames at its
end. After diagnostic trimming, 12/18 still failed signal quality gates,
even without the strict effect-identity rule. Neither Vorbis recipe passed.
No encoder was shown for ATRAC9.

FLAC is therefore the proven **lossless storage** candidate, as used in
the [off-device wrapper](CAKEARCHIVE.md). None of these results qualify a
runtime codec switch; that still needs a decoder, RAM/timing, loop/cue
and listening tests on Vita.

## Gameplay music regression

The packaged Linux AOT player also passed the seven gameplay routes under
`run.sh --probe-music`: standard, Neurax, Necroa, Simian, Vampire, Xenolith,
and Cure. Each route opened its own score, saved, and returned to the
campaign after loading. The player's data check and streaming reader ran;
this is not a measurement of output quality or underruns on Vita hardware.
