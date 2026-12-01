#!/usr/bin/env bash
# Balance soaks off the open Editor (milestone 16): the bot personas play whole runs in a headless batch-mode Unity on a
# copy of the project (never this one: the same project can't be open twice), fast and at a fixed 60 fps game step.
#
#   Tools/soak.sh personas                  # 4 personas x A/O x 4 seeds, the regular mode's story (3 jobs in parallel)
#   Tools/soak.sh difficulty --seeds 6      # ... x regular / hard (milestone 24: one regular mode, HARD an unlock)
#   Tools/soak.sh balance --seeds 12        # many runs for docs/BALANCE_REPORT.md (Tools/balance_report.py)
#   Tools/soak.sh corners                   # corner time and stalls, every persona
#   Tools/soak.sh smoke | parity | endless | bench
#   Tools/soak.sh personas --personas expert --letters O --difficulties hard --seeds 10 --jobs 4
#   Tools/soak.sh editor parity             # the same runs at 1x in the open Editor (the reference)
#   Tools/soak.sh summary Soaks/<folder>    # the table again
#
# Results: Soaks/<time>-<set>/runs.jsonl (one JSON object per run; Soaks/ is gitignored), the specs and the Unity logs.
# Copies: $GLYPH_SOAK_HOME (default $TMPDIR/glyph-war-soak)/soak-project[-k]; Library is cloned once (APFS clone), the
# sources are rsynced from this working tree on every run. UNITY_EDITOR overrides the Editor binary.
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-}" in
  ""|-h|--help) exec python3 Tools/soak.py --help ;;
  editor|summary|sync) exec python3 Tools/soak.py "$@" ;;
  *) exec python3 Tools/soak.py run "$@" ;;
esac
