#!/usr/bin/env bash
# Compile the exact previously constructed .cg files through upstream's full CLI.
set -euo pipefail
if (($# != 3)); then echo "usage: $0 OPENSHACCCG_CLI EXACT_CG_DIRECTORY NEW_OUTPUT" >&2; exit 2; fi
cli=$(realpath "$1")
input=$(realpath "$2")
mkdir "$3"
out=$(realpath "$3")
for cg in "$input"/*.cg; do
  name=$(basename "$cg" .cg)
  case "$name" in *_v|ffp_v_*|ffp_ext_v_*) stage=vertex ;; *) stage=fragment ;; esac
  if "$cli" --stage "$stage" "$cg" "$out/$name.gxp" >"$out/$name.log" 2>&1; then
    printf '%s\t%s\tPASS\t%s\n' "$name" "$stage" "$(wc -c <"$out/$name.gxp")"
  else
    printf '%s\t%s\tFAIL\t%s\n' "$name" "$stage" "$(head -1 "$out/$name.log")"
  fi
done | tee "$out/summary.tsv"
