#!/usr/bin/env bash
set -euo pipefail

DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
URL="http://127.0.0.1:8765"

if lsof -i :8765 -sTCP:LISTEN >/dev/null 2>&1; then
    open "$URL"
    exit 0
fi

(sleep 0.6 && open "$URL") &
python3 "$DIR/server.py"
