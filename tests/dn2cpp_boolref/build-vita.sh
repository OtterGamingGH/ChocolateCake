#!/usr/bin/env bash
# Compile the generated test body and original C fixture with VitaSDK.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
here=$(cd "$(dirname "$0")" && pwd)
out=$(realpath -m "${1:?fresh fixture output directory}")
cli=$(realpath "${RADICAL_DN2CPP:?set path to patched dn2cpp.dll}")
: "${VITASDK:?Set VITASDK}"
export PATH="$VITASDK/bin:$PATH"
mkdir "$out"
cd "$out"
bash "$here/../../tools/dn2cpp-host-csc.sh" Fixture.dll "$here/Fixture.cs"
dotnet "$cli" Fixture.dll --no-ildiet --no-root-all --direct-pinvoke '*' -o generated
python3 "$here/extract.py" generated native.cpp
arm-vita-eabi-gcc -O2 -Wall -Wextra -Werror -c "$here/sample.c" -o sample.o
arm-vita-eabi-g++ -O2 -Wall -Wextra -Werror -Wl,-q,-z,nocopyreloc \
    "$here/vita.cpp" native.cpp sample.o -lSceLibKernel_stub -lSceIofilemgr_stub -lSceProcessmgr_stub -o runner.elf
vita-elf-create runner.elf runner.velf
vita-make-fself -s runner.velf eboot.bin
vita-mksfoex -s TITLE_ID=CCAO00002 -s APP_VER=01.00 'ChocolateCake Boolref Fixture' param.sfo
vita-pack-vpk -s param.sfo -b eboot.bin runner.vpk
