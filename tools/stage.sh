#!/usr/bin/env bash
# Supply a fresh output directory. Keep originals in the PC installation untouched.
set -euo pipefail
data=$(realpath "${1:?Pass PlagueIncEvolved_Data and a new staging directory}")
stage=$(realpath -m "${2:?Pass a new staging directory}")
if [[ -e "$stage" ]]; then echo "Choose a new staging directory" >&2; exit 1; fi
: "${CECIL:?Set CECIL to Mono.Cecil 0.11.x DLL}"
here=$(cd "$(dirname "$0")/.." && pwd)
(cd "$data" && sha256sum --quiet -c "$here/evidence/input-sha256.txt")
game="$data/Managed"
mkdir -p "$stage/Managed" "$stage/sce_sys/frontend" "$stage/sce_sys/media"
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
profile_flags=()
if [[ ${CC_PROFILE:-0} == 1 ]]; then profile_flags+=(-define:CC_PROFILE); fi
refs=()
for name in UnityEngine.CoreModule ICSharpCode.SharpZipLib UnityEngine netstandard Assembly-CSharp Assembly-CSharp-firstpass Flow com.rlabrecque.steamworks.net; do
    refs+=("-r:$game/$name.dll")
done
for name in Assembly-CSharp Flow ICSharpCode.SharpZipLib netstandard UnityEngine.InputLegacyModule UnityEngine.SharedInternalsModule UnityEngine.AnimationModule UnityEngine.AudioModule UnityEngine.TextRenderingModule UnityEngine.PhysicsModule UnityEngine.Physics2DModule UnityEngine.ParticleSystemModule SuperSplines UnityEngine Assembly-CSharp-firstpass; do
    cp "$game/$name.dll" "$stage/Managed/"
done
mcs "${profile_flags[@]}" -target:library "${refs[@]}" -out:"$stage/Managed/ChocolateCake.dll" "$here"/runtime/*.cs
mcs -r:"$CECIL" -out:"$build/Bind.exe" "$here/tools/Bind.cs"
MONO_PATH="$(dirname "$CECIL"):${MONO_PATH:-}" mono "$build/Bind.exe" "$stage/Managed/ChocolateCake.dll" "$game" "$stage/Managed"
mcs "${profile_flags[@]}" "${refs[@]}" -r:"$game/UnityEngine.InputLegacyModule.dll" -r:"$stage/Managed/ChocolateCake.dll" \
    -out:"$stage/Managed/Player.exe" "$here"/player/*.cs
python3 "$here/tools/scene.py" "$data" "$stage/level0.bin"
python3 "$here/tools/resources.py" "$data" "$stage"
python3 "$here/tools/world.py" "$data" "$stage"
python3 "$here/tools/hud_art.py" "$data" "$stage/sce_sys/frontend/hud.rgba"
python3 "$here/tools/scene_media.py" "$data" "$stage"
python3 "$here/tools/prepare.py" "$data" "$build/glyphs"
cp "$build/glyphs/"{bindings.tsv,rear.rgba} "$stage/"
python3 "$here/tools/routes.py" "$data" "$stage"
python3 "$here/tools/vehicle_meshes.py" "$data" "$stage/sce_sys/media/vehicles.gz"
python3 "$here/tools/marks.py" "$data" "$stage/sce_sys/media/marks.rgba"
python3 "$here/tools/parity_art.py" "$data" "$stage"
python3 "$here/tools/menu_skin.py" "$data" "$stage/sce_sys/frontend"
python3 "$here/tools/ui_archive.py" "$data" "$stage/sce_sys/frontend/controllers.bin"
python3 "$here/tools/disease_models.py" "$data" "$stage/sce_sys/frontend"
python3 "$here/tools/menu_content.py" "$data" "$stage"
python3 "$here/tools/livearea.py" "$stage" "$data"

# Regenerate the ABI table from the pinned local game, not a private audit log.
mcs -r:"$CECIL" -main:NativeAudit -out:"$build/NativeAudit.exe" "$here/tools/NativeAudit.cs" "$here/tools/Audit.cs"
MONO_PATH="$(dirname "$CECIL"):${MONO_PATH:-}" mono "$build/NativeAudit.exe" "$game/Assembly-CSharp.dll" "$build/native-imports.tsv" "$build/native-references.tsv"
python3 "$here/plugin/lift.py" "$data/Plugins/x86_64/PlagueExternal.dll" "$stage/plugin" --imports "$build/native-imports.tsv"
python3 "$here/plugin/wrappers.py" "$data/Plugins/x86_64/PlagueExternal.dll" "$stage/plugin" --imports "$build/native-imports.tsv"
cp "$build/native-imports.tsv" "$stage/plugin/native-imports.tsv"
python3 "$here/tools/menu_art.py" "$stage/sce_sys/frontend"
python3 "$here/tools/menu_index.py" "$data" "$stage/menu_index.h"

python3 "$here/tools/prefabs.py" "$data" "$stage/sce_sys/frontend/prefabs.bin"

# Keep the raw index available for desktop packaging. The Vita compiler and
# the external data pack must use the same compact index and texture offsets.
mkdir -p "$stage/vita-compact/sce_sys/frontend"
python3 "$here/linux/compact.py" "$stage" "$data" "$stage/vita-compact"
