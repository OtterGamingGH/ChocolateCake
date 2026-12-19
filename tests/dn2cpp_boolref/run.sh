#!/usr/bin/env bash
# Runs a real native ABI fixture on .NET and then on the emitted C++ entry.
# RADICAL_DN2CPP must be built with the matching boolref compiler patch.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
dir=$(cd "$(dirname "$0")" && pwd)
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
cli=$(realpath "${RADICAL_DN2CPP:?set path to patched dn2cpp.dll}")
dotnet_root=$(dirname "$(realpath "$(command -v dotnet)")")
sdk=$(dotnet --version)
runtime=$(dotnet --list-runtimes | awk '$1=="Microsoft.NETCore.App" && $2 ~ /^11[.]/ {print $2}' | tail -1)
test -n "$runtime"
refs=()
for f in "$dotnet_root/packs/Microsoft.NETCore.App.Ref/$runtime/ref/net11.0/"*.dll; do refs+=("-reference:$f"); done
cd "$build"
dotnet "$dotnet_root/sdk/$sdk/Roslyn/bincore/csc.dll" -nologo "${refs[@]}" -out:Fixture.dll "$dir/Fixture.cs"
printf '{"runtimeOptions":{"tfm":"net11.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}\n' "$runtime" > Fixture.runtimeconfig.json
cc -fPIC -shared "$dir/sample.c" -o libboolsample.so
LD_LIBRARY_PATH="$PWD${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" dotnet Fixture.dll
dotnet "$cli" Fixture.dll --no-ildiet --no-root-all --direct-pinvoke '*' -o generated
python3 "$dir/extract.py" generated generated-native-fixture.cpp
printf '%s\n' 'int cc_fixture_entry(); int main(){return cc_fixture_entry();}' > host.cpp
cc -std=c99 -O2 -Wall -Wextra -Werror -c "$dir/sample.c" -o sample.o
c++ -std=c++17 -O2 -Wall -Wextra -Werror -fsanitize=undefined generated-native-fixture.cpp host.cpp sample.o -o fixture-native
./fixture-native
echo 'BOOL32 output, U1 ref copy in/out, and I1 out native calls passed.'
