#!/usr/bin/env bash
# Full generated Linux runtime test. Uses synthetic native functions only.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
dir=$(cd "$(dirname "$0")" && pwd)
root=$(realpath "${DN2CPP_SOURCE:?set dn2cpp source tree for native runtime}")
cli=$(realpath "${RADICAL_DN2CPP:?set path to patched compiler DLL}")
dotnet_root=$(dirname "$(realpath "$(command -v dotnet)")")
sdk=$(dotnet --version)
runtime=$(dotnet --list-runtimes | awk '$1=="Microsoft.NETCore.App" && $2 ~ /^11[.]/ {print $2}' | tail -1)
test -n "$runtime"
refs=()
for f in "$dotnet_root/packs/Microsoft.NETCore.App.Ref/$runtime/ref/net11.0/"*.dll; do refs+=("-reference:$f"); done
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
cd "$build"
mkdir -p compiler
cp "$(dirname "$cli")"/{Dn2Cpp.Transpiler.dll,Dn2Cpp.Runtime.dll} compiler/
roslyn="$dotnet_root/sdk/$sdk/Roslyn/bincore/csc.dll"
dotnet "$roslyn" -nologo "${refs[@]}" -out:Fixture.dll "$dir/Fixture.cs"
dotnet "$roslyn" -nologo "${refs[@]}" -out:compiler/dn2cpp.dll \
    -reference:compiler/Dn2Cpp.Transpiler.dll -reference:compiler/Dn2Cpp.Runtime.dll "$dir/Driver.cs"
printf '{"runtimeOptions":{"tfm":"net11.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}\n' "$runtime" > Fixture.runtimeconfig.json
cp Fixture.runtimeconfig.json compiler/dn2cpp.runtimeconfig.json
cc -fPIC -shared "$dir/sample.c" -o libsafeprobe.so
export LD_LIBRARY_PATH="$PWD${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
dotnet Fixture.dll
dotnet compiler/dn2cpp.dll "$build/Fixture.dll" "$build/generated"
cm="${CMAKE:-cmake}"
"$cm" -S "$root/runtime" -B native -DDN2CPP_APP_DIR="$build/generated" \
    -DDN2CPP_USE_CURL=OFF -DDN2CPP_USE_HIGHWAY=OFF -DDN2CPP_USE_ZLIB=OFF \
    -DDN2CPP_USE_BROTLI=OFF -DDN2CPP_USE_ZSTD=OFF -DDN2CPP_PCH=OFF
"$cm" --build native "-j${JOBS:-4}"
./native/app
echo 'SafeHandle native lease, duplicate acquisition, failure cleanup and last error passed.'
