#!/usr/bin/env bash
# Supply a fresh output directory. Keep originals in the PC installation untouched.
set -euo pipefail
data=$(realpath "${1:?Pass PlagueIncEvolved_Data and a new staging directory}")
stage=$(realpath -m "${2:?Pass a new staging directory}")
if [[ -e "$stage" ]]; then echo "Choose a new staging directory" >&2; exit 1; fi
: "${CECIL:?Set CECIL to Mono.Cecil 0.11.x DLL}"
here=$(cd "$(dirname "$0")/.." && pwd)
bash "$here/tools/stage-managed.sh" "$data" "$stage/Managed"
game="$data/Managed"
mkdir -p "$stage/sce_sys/frontend" "$stage/sce_sys/media"
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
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
python3 "$here/tools/spread_dots.py" "$data" "$stage"
python3 "$here/tools/parity_art.py" "$data" "$stage"
python3 "$here/tools/menu_skin.py" "$data" "$stage/sce_sys/frontend"
python3 "$here/tools/ui_archive.py" "$data" "$stage/sce_sys/frontend/controllers.bin"
python3 "$here/tools/file_rows.py" "$data" "$stage/sce_sys/frontend/file-rows.bin"
python3 "$here/tools/official_scenarios.py" "$data" "$stage" "$stage/sce_sys/frontend/official-scenarios.bin"
python3 "$here/tools/achievement_rows.py" "$data" "$stage/sce_sys/frontend/achievements.bin"
python3 "$here/tools/option_autopause.py" "$data" "$stage/sce_sys/frontend/auto-pause.bin"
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
python3 "$here/tools/prefabs.py" "$data" "$stage/sce_sys/frontend/title-sidebar.bin" --sidebar

# Keep the raw index available for desktop packaging. The Vita compiler and
# the external data pack must use the same compact index and texture offsets.
mkdir -p "$stage/vita-compact/sce_sys/frontend"
python3 "$here/linux/compact.py" "$stage" "$data" "$stage/vita-compact"
