#!/usr/bin/env bash
# Build the bound managed runtime without exporting game media or building a VPK.
set -euo pipefail
data=$(realpath "${1:?Pass PlagueIncEvolved_Data}")
managed=$(realpath -m "${2:?Pass a new Managed output directory}")
: "${CECIL:?Set CECIL to Mono.Cecil 0.11.x DLL}"
if [[ -e "$managed" ]]; then echo "Choose a new Managed directory" >&2; exit 1; fi
here=$(cd "$(dirname "$0")/.." && pwd)
(cd "$data" && sha256sum --quiet -c "$here/evidence/input-sha256.txt")
game="$data/Managed"
mkdir -p "$managed"
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
profile_flags=()
if [[ ${CC_PROFILE:-0} == 1 ]]; then profile_flags+=(-define:CC_PROFILE); fi
refs=()
for name in UnityEngine.CoreModule ICSharpCode.SharpZipLib UnityEngine netstandard Assembly-CSharp Assembly-CSharp-firstpass Flow com.rlabrecque.steamworks.net; do
    refs+=("-r:$game/$name.dll")
done
for name in Assembly-CSharp Flow ICSharpCode.SharpZipLib netstandard UnityEngine.InputLegacyModule UnityEngine.SharedInternalsModule UnityEngine.AnimationModule UnityEngine.AudioModule UnityEngine.TextRenderingModule UnityEngine.PhysicsModule UnityEngine.Physics2DModule UnityEngine.ParticleSystemModule SuperSplines UnityEngine Assembly-CSharp-firstpass; do
    cp "$game/$name.dll" "$managed/"
done
mcs -deterministic "${profile_flags[@]}" -target:library "${refs[@]}" -out:"$managed/ChocolateCake.dll" "$here"/runtime/*.cs
mcs -r:"$CECIL" -out:"$build/Bind.exe" "$here/tools/Bind.cs"
MONO_PATH="$(dirname "$CECIL"):${MONO_PATH:-}" mono "$build/Bind.exe" "$managed/ChocolateCake.dll" "$game" "$managed"
mcs -deterministic "${profile_flags[@]}" "${refs[@]}" -r:"$game/UnityEngine.InputLegacyModule.dll" -r:"$managed/ChocolateCake.dll" \
    -out:"$managed/Player.exe" "$here"/player/*.cs
