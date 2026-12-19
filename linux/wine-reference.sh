#!/usr/bin/env bash
# Launch a separately installed copy. Preserve the user's Wine prefix and DLL configuration.
set -euo pipefail
exe=$(realpath "${1:?Pass the path to PlagueIncEvolved.exe}")
shift
[[ -f "$exe" ]] || { echo "Missing executable: $exe" >&2; exit 2; }
unset TMPDIR
if command -v python3 >/dev/null; then
python3 - <<'PY'
import socket,sys
try:
    with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM): pass
except OSError as e:
    sys.exit("Wine needs local Unix sockets. This host refused socket creation: "+str(e))
PY
fi
launcher=${WINELOADER:-wine}
command -v "$launcher" >/dev/null || { echo "Wine launcher unavailable: $launcher" >&2; exit 3; }
cd "$(dirname "$exe")"
exec "$launcher" "$exe" -screen-fullscreen 0 -screen-width 960 -screen-height 544 "$@"
