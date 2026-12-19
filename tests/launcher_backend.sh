#!/usr/bin/env bash
# Exercise launcher selection and profile isolation, not game runtime behavior.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
cd "$tmp"
cp "$here/linux/run.sh" .
chmod +x run.sh
mkdir -p Evolved/{Content,Runtime}
: > Evolved/Content/pack.id
: > cc_data_list.h
cat > player <<'PLAYER'
#!/usr/bin/env bash
printf '%s\n' "MONO:$PWD"
PLAYER
chmod +x player
export XDG_DATA_HOME="$tmp/profiles"
[[ $(./run.sh) == "MONO:$XDG_DATA_HOME/chocolatecake-evolved" ]]
cat > player-aot <<'PLAYER'
#!/usr/bin/env bash
printf '%s\n' "AOT:$PWD"
exit "${MOCK_AOT_EXIT:-0}"
PLAYER
chmod +x player-aot
[[ $(./run.sh) == "AOT:$XDG_DATA_HOME/chocolatecake-evolved-aot" ]]
[[ $(./run.sh --mono) == "MONO:$XDG_DATA_HOME/chocolatecake-evolved" ]]
status=0
MOCK_AOT_EXIT=23 ./run.sh > failed.txt || status=$?
[[ $status == 23 && $(cat failed.txt) == "AOT:$XDG_DATA_HOME/chocolatecake-evolved-aot" ]]
mv player-aot alternative
[[ $(CC_AOT_PLAYER="$tmp/alternative" ./run.sh --aot) == "AOT:$XDG_DATA_HOME/chocolatecake-evolved-aot" ]]
status=0
./run.sh --aot > missing.txt 2>&1 || status=$?
[[ $status == 2 ]]
grep -q 'aot launcher not installed' missing.txt
echo 'PASS: AOT preferred when installed; explicit Mono, isolated profiles, no failed-AOT fallback'
