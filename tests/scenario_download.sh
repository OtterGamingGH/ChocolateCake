#!/bin/bash
# Opt-in live integration. Uses a new temporary trace profile.
set -eu
player=$(realpath "$1")
log=$(mktemp)
trap 'rm -f "$log"' EXIT
CC_TRACE_WAIT=1 "$player/run.sh" --trace 'CUCR.DC..CCXCCC...' >"$log" 2>&1 || { tail -25 "$log";exit 1; }
for marker in 'Scenario catalog Featured results=' 'Installed custom scenario ' 'scen_title:' 'IGame.StartGame() - type:Custom' 'Screen Map';do
 grep -F -m1 "$marker" "$log" || { tail -20 "$log"; exit 1; }
done
