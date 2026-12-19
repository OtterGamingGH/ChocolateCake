#!/usr/bin/env bash
# Use Radical's patched dn2cpp backend. Keep the output separate from a release
# until the generated objects have a non-Mono implementation of the host calls.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
here=$(cd "$(dirname "$0")" && pwd)
stage=$(realpath "${1:?stage with Managed/Player.exe}")
dest=$(realpath -m "${2:?fresh output directory}")
cli=$(realpath "${RADICAL_DN2CPP:?set RADICAL_DN2CPP to Radical dn2cpp.dll}")
test -f "$stage/Managed/Player.exe"
if [[ -e "$dest" ]];then echo "Choose a fresh output directory" >&2;exit 1;fi
mkdir -p "$dest"
args=("$stage/Managed/Player.exe" -o "$dest" --auto-ref --no-ildiet --no-root-all --float-semantics mono)
if [[ -f "$stage/aot-preserve.txt" ]]; then
    args+=(--preserve-list "$stage/aot-preserve.txt")
fi
for asm in "$stage"/Managed/*.dll;do
    [[ -f $asm ]] || continue
    case "$(basename "$asm")" in netstandard.dll|mscorlib.dll|System*.dll) continue;; esac
    args+=(-r "$asm")
done
# Bring in the remaining Unity modules as references only. The staged game
# and all bound assemblies take precedence over their original copies.
if [[ -n ${PC_DATA:-} ]];then
    for asm in "$PC_DATA"/Managed/{UnityEngine.*Module,UnityEngine.UI,Unity.Postprocessing.Runtime,ProMouseDll,Vectrosity}.dll;do
        [[ -f $asm && ! -f $stage/Managed/${asm##*/} ]] || continue
        args+=(-r "$asm")
    done
fi
mode=${3:-measure}
case "$mode" in
  measure) args+=(--measure);;
  emit) ;;
  *) exit 2;;
esac
dotnet "$cli" "${args[@]}"
if [[ $mode == measure ]]; then exec python3 "$here/dn2cpp_status.py" "$dest"; fi
if test -s "$dest/s0-gaps.tsv";then echo "Unresolved dn2cpp methods, see $dest/s0-gaps.tsv" >&2;exit 3;fi
python3 "$here/dn2cpp_plague_abi.py" "$dest"
