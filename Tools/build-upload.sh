#!/bin/bash
# The upload build for itch.io: the web build, with the real pictures and title. With GLYPHWAR_PLACEHOLDERS=1 it is the
# old placeholder build instead: the card pictures become grey placeholders
# (Tools/card_art/make_upload_placeholders.py) and the title screen's title becomes a placeholder box (UI/PlaceholderTitle,
# compiled in only by WebBuild.BuildUpload). It's made in batch mode on a throwaway copy of the project (a git worktree of the
# committed HEAD), so the open Editor, your uncommitted work and the real pictures in Assets/Art/Cards are never touched.
#
#   Tools/build-upload.sh            # -> Builds/glyph-war-web-upload.zip (index.html at the zip root; upload as HTML5)
#   Tools/build-upload.sh <commit>   # build another commit
#
# The copy lives in Builds/upload-project (gitignored, reused: the first build copies Library/ over so it doesn't
# reimport everything). Log: Builds/upload-project/Logs/upload-build.log.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
COPY="${GLYPHWAR_UPLOAD_COPY:-$ROOT/Builds/upload-project}"
REV="${1:-HEAD}"
VERSION="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}"
ZIP_NAME="glyph-war-web-upload.zip"

[ -x "$UNITY" ] || { echo "Unity $VERSION not found at $UNITY (set UNITY_EDITOR)"; exit 1; }
SHA="$(git -C "$ROOT" rev-parse --verify "$REV^{commit}")"

echo "== copy: $COPY at ${SHA:0:7}"
if [ -e "$COPY/.git" ]; then
    git -C "$COPY" checkout --quiet --detach --force "$SHA"
    git -C "$COPY" reset --quiet --hard
    git -C "$COPY" clean -fdq -e Library -e Logs -e Temp -e Builds -e UserSettings
else
    mkdir -p "$(dirname "$COPY")"
    git -C "$ROOT" worktree add --detach "$COPY" "$SHA"
fi
git -C "$COPY" lfs pull >/dev/null 2>&1 || true
if file "$COPY/Assets/Art/Cards/card_bold.png" | grep -q "ASCII text"; then
    echo "Git LFS files aren't checked out in the copy (run: git -C \"$COPY\" lfs pull)"; exit 1
fi

if [ ! -d "$COPY/Library" ]; then
    echo "== first build: copying Library/ ($(du -sh "$ROOT/Library" | cut -f1))"
    rsync -a --exclude 'Bee/' --exclude 'il2cpp_cache/' "$ROOT/Library/" "$COPY/Library/"
fi

if [ "${GLYPHWAR_PLACEHOLDERS:-0}" = "1" ]; then
    echo "== placeholder card pictures"
    python3 "$COPY/Tools/card_art/make_upload_placeholders.py" --out "$COPY/Assets/Art/Cards"
else
    echo "== real card pictures and title"
fi

echo "== building (batch mode; a few minutes)"
mkdir -p "$COPY/Logs"
LOG="$COPY/Logs/upload-build.log"
set +e
"$UNITY" -batchmode -nographics -quit -buildTarget WebGL -projectPath "$COPY" \
    -executeMethod GameOff.Game.Editor.WebBuild.BuildUploadAndExit -logFile "$LOG"
CODE=$?
set -e
grep -h "\[WebBuild\]" "$LOG" | tail -1 || true
if [ $CODE -ne 0 ] || [ ! -f "$COPY/Builds/$ZIP_NAME" ]; then
    echo "Build failed (exit $CODE). Errors:"; grep -E "error CS|Error building|BuildFailedException|Exception" "$LOG" | head -20
    exit 1
fi

mkdir -p "$ROOT/Builds"
cp "$COPY/Builds/$ZIP_NAME" "$ROOT/Builds/$ZIP_NAME"
rm -rf "$ROOT/Builds/WebGL-upload" && cp -R "$COPY/Builds/WebGL-upload" "$ROOT/Builds/WebGL-upload"
echo "== done: $ROOT/Builds/$ZIP_NAME ($(du -h "$ROOT/Builds/$ZIP_NAME" | cut -f1)), from ${SHA:0:7}"
