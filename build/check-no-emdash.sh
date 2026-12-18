#!/usr/bin/env sh
# Repo style rule: no em dashes in text. Use a hyphen instead.
# The UTF-8 bytes for U+2014 are matched via printf escapes so this
# script does not itself contain the character it scans for.
set -eu

for tool in dirname grep; do
    command -v "$tool" >/dev/null 2>&1 || {
        echo "Missing required tool: $tool" >&2
        exit 2
    }
done

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
EMDASH=$(printf '\342\200\224')

if grep -RInI --exclude-dir=.git --exclude-dir=dist --exclude-dir=bin --exclude-dir=obj "$EMDASH" "$ROOT"; then
    echo "Em dash found above. Replace it with a hyphen." >&2
    exit 1
fi

echo "No em dashes."
