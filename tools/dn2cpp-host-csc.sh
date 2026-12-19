#!/usr/bin/env bash
# Compile a small local diagnostic against the installed .NET SDK, without
# MSBuild, NuGet restore, or other service dependencies.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
out=$(realpath -m "${1:?output DLL}")
shift
version=$(dotnet --version)
listing=$(dotnet --list-sdks)
sdk=$(sed -n "s|^${version//./\\.} \\[\(.*\)\\]$|\1|p" <<< "$listing" | head -n1)
if [[ -z "$sdk" || ! -f "$sdk/$version/Roslyn/bincore/csc.dll" ]]; then
    echo "Current .NET SDK does not expose a local Roslyn compiler" >&2
    exit 1
fi
tfm="net${version%%.*}.0"
runtime=${version%%.*}.0.0
shopt -s nullglob
refs=("$sdk"/../packs/Microsoft.NETCore.App.Ref/*/ref/"$tfm"/System.Runtime.dll)
if ((${#refs[@]}==0)); then
    echo "No local $tfm .NET reference pack found" >&2
    exit 1
fi
refdir=$(dirname "${refs[${#refs[@]}-1]}")
args=()
for f in "$refdir"/*.dll; do args+=("-r:$f"); done
dotnet "$sdk/$version/Roslyn/bincore/csc.dll" -nologo -nostdlib "${args[@]}" -out:"$out" "$@"
printf '{"runtimeOptions":{"tfm":"%s","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}\n' \
    "$tfm" "$runtime" > "${out%.dll}.runtimeconfig.json"
