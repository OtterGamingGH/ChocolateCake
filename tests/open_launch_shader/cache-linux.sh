#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
input=$(realpath "${1:?prepared open shader input directory}")
out=$(realpath -m "${2:?fresh output directory}")
mkdir "$out"
"${CXX:-c++}" -std=c++17 -Wall -Wextra -Werror -I"$repo/vita" -I"$input" \
    "$repo/vita/open_launch_cache.cpp" "$here/cache_host.cpp" "$input/host/libopenshacccg_core.a" -lcrypto -o "$out/cache-host"
"$out/cache-host" "$out/cache" | tee "$out/cold.log"
[[ $(grep -c 'compiled and cached' "$out/cold.log") == 2 ]]
"$out/cache-host" "$out/cache" | tee "$out/warm.log"
[[ $(grep -c 'cache hit' "$out/warm.log") == 2 ]]
files=("$out/cache"/*.gxp)
[[ ${#files[@]} == 2 ]]
printf 'deliberately truncated cache entry\n' > "${files[0]}"
printf 'trailing data' >> "${files[1]}"
"$out/cache-host" "$out/cache" | tee "$out/repair.log"
[[ $(grep -c 'invalid cache ignored' "$out/repair.log") == 2 ]]
[[ $(grep -c 'compiled and cached' "$out/repair.log") == 2 ]]
# A non-directory cannot host cache files; compilation still succeeds.
: > "$out/readonly"
"$out/cache-host" "$out/readonly" | tee "$out/unwritable.log"
[[ $(grep -c 'compiled; cache not writable' "$out/unwritable.log") == 2 ]]
