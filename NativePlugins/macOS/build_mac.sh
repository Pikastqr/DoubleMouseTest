#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT_DIR="$(cd "$SCRIPT_DIR/../.." && pwd)/Assets/Plugins/macOS"
mkdir -p "$OUT_DIR"

clang -Wall -Wextra -shared -fPIC -O2 -arch arm64 -arch x86_64 \
    -framework IOKit -framework CoreFoundation -framework CoreGraphics \
    "$SCRIPT_DIR/DoubleMouseMac.c" \
    -o "$OUT_DIR/libDoubleMouseMac.dylib"

echo "Built $OUT_DIR/libDoubleMouseMac.dylib"
