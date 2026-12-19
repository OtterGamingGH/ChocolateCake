# ARM single-player simulation payload

The original single-player plugin expects fixed x64 payload offsets.
ChocolateCake uses those offsets in its native ARM translation. On the
unfixed Vita AOT build, the emitted object's 32-bit type pointer plus the
compiler's 64-bit member alignment moved padding into the payload.
Pinning at the end of the four-byte header worked for the initial DNA
and turn smoke checks, but did not check population/influence fields.

| Field | x64 native payload | Unfixed ARM pin |
| --- | ---: | ---: |
| `SPDiseaseData.totalInfected` | 520 | 524 |
| `SPDiseaseData.globalBaseInfluence` | 1564 | 1568 |
| `SPLocalDiseaseData.killedPopulation` | 8 | 12 |
| `SPLocalDiseaseData.actualBaseInfluence` | 600 | 604 |
| `SPCountryData.originalPopulation` | 24 | 28 |

The AOT emitter adapter aligns the real first field of these three
records, then routes their GC pins to that field. Containing objects
retain natural C++ alignment. Other pins (including strings and arrays)
are delegated to the existing runtime helper, and x64 keeps its
original layout. No infection, bonus, difficulty, or score rules were
changed. The Vita build refuses stale generated input without the
adapter; regenerate through `tools/dn2cpp.sh`.

Run the source-only compiler regression with:
```sh
python3 tests/dn2cpp_plague_abi.py g++ "$VITASDK/bin/arm-vita-eabi-g++"
```
The negative case fails ARM compile-time layout checks without the
alignment. The adapter was also cross-checked against all 790 actual
fields in the supported generated declarations, excluding unrelated
structures. These are compiler checks, not a physical Vita playtest.
