#!/bin/bash
# Push the upload build (Tools/build-upload.sh -> Builds/WebGL-upload) to itch.io with butler.
#
#   Tools/upload-itch.sh <user>/<game>          # or set ITCH_TARGET=<user>/<game>
#   Tools/upload-itch.sh <user>/<game> --dry-run
#
# Channel "html5"; --userversion is the commit the build came from. butler only sends what changed since the last push.
# The first push needs one manual step on the game's itch.io edit page: tick "This file will be played in the browser"
# for the html5 file (embed 1280x800). Uses the butler the itch app installed (or BUTLER=/path/to/butler); log in once
# with `butler login`.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TARGET="${1:-${ITCH_TARGET:-}}"
DRY="${2:-}"
BUILD="$ROOT/Builds/WebGL-upload"
CHANNEL="html5"

[ -n "$TARGET" ] || { echo "usage: Tools/upload-itch.sh <user>/<game> [--dry-run]   (or set ITCH_TARGET)"; exit 1; }
case "$TARGET" in */*) ;; *) echo "target must be <user>/<game> (the itch.io page is https://<user>.itch.io/<game>)"; exit 1;; esac

BUTLER="${BUTLER:-$(command -v butler || true)}"
if [ -z "$BUTLER" ]; then
    BUTLER="$(ls -d "$HOME/Library/Application Support/itch/broth/butler/versions/"*/butler 2>/dev/null | sort -V | tail -1 || true)"
fi
[ -x "$BUTLER" ] || { echo "butler not found (install the itch app or set BUTLER=/path/to/butler)"; exit 1; }

[ -f "$BUILD/index.html" ] || { echo "no build at $BUILD: run Tools/build-upload.sh first"; exit 1; }

# The upload build records the commit it was made from in the worktree copy; fall back to HEAD.
COPY="${GLYPHWAR_UPLOAD_COPY:-$ROOT/Builds/upload-project}"
SHA="$(git -C "$COPY" rev-parse --short HEAD 2>/dev/null || git -C "$ROOT" rev-parse --short HEAD)"
HEAD_SHA="$(git -C "$ROOT" rev-parse --short HEAD)"
if [ "$SHA" != "$HEAD_SHA" ] && ! git -C "$ROOT" diff --quiet "$SHA" HEAD -- Assets ProjectSettings Packages; then
    echo "note: the build is from $SHA, but the game changed since (HEAD $HEAD_SHA): run Tools/build-upload.sh to rebuild"
fi

echo "== $BUILD -> $TARGET:$CHANNEL (version $SHA)"
if [ "$DRY" = "--dry-run" ]; then
    "$BUTLER" validate "$BUILD" 2>&1 | tail -5 || true
    echo "dry run: nothing pushed"
    exit 0
fi
"$BUTLER" push "$BUILD" "$TARGET:$CHANNEL" --userversion "$SHA"
"$BUTLER" status "$TARGET:$CHANNEL"
