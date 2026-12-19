# CakeArchive: smaller off-device transfers

CakeArchive wraps an existing ChocolateCake data ZIP for transfer or backup on
Linux. Unpacking restores the original ZIP **byte for byte**, not a new ZIP
containing similar files. The restored ZIP is what you extract/install. Do not
copy a `.cakearc` to the Vita; there is no Vita decoder or runtime format change.

Requires Python 3.9+ with zlib and LZMA and FFmpeg with FLAC support. Work with
local ZIPs made from data you may use, and keep the original until the restored
copy has been verified. This is not a substitute for checking an official ZIP
digest from a trusted source.

```sh
python3 tools/cakearchive.py pack my-data.zip my-data.cakearc
python3 tools/cakearchive.py unpack my-data.cakearc restored-data.zip
cmp my-data.zip restored-data.zip
unzip -t restored-data.zip
python3 -m unittest discover -s tests -p test_cakearchive.py -v
```

All files that are not safely and profitably transformable are copied verbatim,
including ZIP headers, member order, metadata/comment and unrelated files. The
selected stereo 48 kHz PCM payloads are stored as FLAC; selected textures and
country IDs are stored as byte-exact XZ. The encoder checks each decoded asset
byte for byte, and only replaces entries whose original raw deflate payload
it can reproduce exactly using the project ZIP recipe (level 4). Different
recipes in the input stay untouched. Each replaced entry must pay for its
record overhead, and the archive must be smaller overall.

The decoder reconstructs and checks each replaced raw ZIP payload and validates
the whole output size and SHA-256. Use the same Linux Python/zlib build that
created the transfer archive if your zlib output differs; the tool rejects a
mismatch rather than silently rebuilding a different ZIP. Limit: 2 GiB ZIP,
64 MiB per transformed asset. The decoder takes one explicit output path,
never extracts ZIP entries, and does not replace existing output files. The
destination directory must support hard links and have space for the restored
ZIP, as well as temporary working space for a single encoded/decoded asset.
