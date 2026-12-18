#!/usr/bin/env sh
# Creates the portable Linux/macOS archive: launcher + assembly + docs.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
VERSION=${1:-}

if [ -z "$VERSION" ] && [ -f "$ROOT/dist/xagent.exe" ] && command -v mono >/dev/null 2>&1; then
    VERSION=$(mono "$ROOT/dist/xagent.exe" --version 2>/dev/null | sed -n 's/.* \([0-9][0-9.]*\)$/\1/p')
fi
[ -n "$VERSION" ] || VERSION=3.0.0

if [ ! -f "$ROOT/dist/xagent.exe" ] || [ ! -f "$ROOT/dist/xagent" ]; then
    echo "Build first: sh build/build.sh" >&2
    exit 1
fi

STAGE="$ROOT/dist/linux/xagent-$VERSION-linux"
rm -rf "$STAGE"
mkdir -p "$STAGE"
cp "$ROOT/dist/xagent" "$ROOT/dist/xagent.exe" "$ROOT/README.md" "$ROOT/LICENSE" "$STAGE/"
chmod +x "$STAGE/xagent"

TARBALL="$ROOT/dist/linux/xagent-$VERSION-linux.tar.gz"
rm -f "$TARBALL"
tar -C "$ROOT/dist/linux" -czf "$TARBALL" "xagent-$VERSION-linux"

echo "Wrote $TARBALL"
