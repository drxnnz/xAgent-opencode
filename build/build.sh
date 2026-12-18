#!/usr/bin/env sh
# Builds XAgent for Linux/macOS with Mono. The same C# sources are used on
# Windows; there the console backend is native, here it is ANSI + ReadKey.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
DIST="$ROOT/dist"
OUT="$DIST/xagent.exe"

if command -v mcs >/dev/null 2>&1; then
    COMPILER=mcs
elif command -v csc >/dev/null 2>&1; then
    COMPILER=csc
else
    echo "No C# compiler found. Install Mono:" >&2
    echo "  Debian/Ubuntu  sudo apt install mono-devel" >&2
    echo "  Fedora         sudo dnf install mono-devel" >&2
    echo "  Arch           sudo pacman -S mono" >&2
    echo "  openSUSE       sudo zypper install mono-devel" >&2
    echo "  Alpine         apk add mono-devel" >&2
    echo "  macOS          brew install mono" >&2
    exit 1
fi

mkdir -p "$DIST"
rm -f "$OUT"

SOURCE_COUNT=$(find "$ROOT/src" -name '*.cs' -type f | wc -l)
if [ "$SOURCE_COUNT" -eq 0 ]; then
    echo "No C# sources found under $ROOT/src" >&2
    exit 1
fi

# -exec ... {} + keeps paths with spaces intact and fails the script on a
# compiler error (no xargs exit-code ambiguity).
find "$ROOT/src" -name '*.cs' -type f \
    -exec "$COMPILER" -target:exe -out:"$OUT" -r:System.dll -r:System.Core.dll {} +

if [ ! -f "$OUT" ]; then
    echo "Compilation did not produce $OUT" >&2
    exit 1
fi

LAUNCHER="$DIST/xagent"
cat > "$LAUNCHER" <<'LAUNCHER_EOF'
#!/usr/bin/env sh
# Resolve symlinks so /usr/bin/xagent -> /usr/lib/xagent/xagent works.
SELF=$0
while [ -h "$SELF" ]; do
    DIR=$(CDPATH= cd -P -- "$(dirname -- "$SELF")" && pwd)
    LINK=$(readlink "$SELF")
    case $LINK in
        /*) SELF=$LINK ;;
        *)  SELF=$DIR/$LINK ;;
    esac
done
DIR=$(CDPATH= cd -P -- "$(dirname -- "$SELF")" && pwd)
exec mono "$DIR/xagent.exe" "$@"
LAUNCHER_EOF
chmod +x "$LAUNCHER"

echo "Built $OUT"
echo "Launcher $LAUNCHER (requires mono-runtime)"

if command -v mono >/dev/null 2>&1; then
    mono "$OUT" --selftest
else
    echo "Mono runtime not found; skipping self-test."
fi
