#!/usr/bin/env bash
# Tests inspect-issue.sh with a fake gh (no network). Run by hand.
set -euo pipefail

scripts="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

cat > "$work/gh" <<'FAKE'
#!/usr/bin/env bash
echo "$1 $2 ${*:3}" >> "$CALLS"
if [[ "$1 $2" == "issue list" ]]; then echo "$OPEN_ISSUE"; fi
while [[ $# -gt 0 ]]; do
    if [[ "$1" == "--body-file" ]]; then cp "$2" "$BODY"; fi
    shift
done
FAKE
chmod +x "$work/gh"

export PATH="$work:$PATH" CALLS="$work/calls" BODY="$work/body" OPEN_ISSUE=""
export GITHUB_SHA=0123456789abcdef GITHUB_SERVER_URL=https://example.invalid GITHUB_REPOSITORY=o/r GITHUB_RUN_ID=1
failures=0

check() {
    if ! eval "$2"; then
        echo "FAIL: $1"
        failures=$((failures + 1))
    fi
}

run() {
    : > "$CALLS"
    : > "$BODY"
    printf '%s\n' "$@" > "$work/report"
    status=0
    "$scripts/inspect-issue.sh" "$work/report" >/dev/null 2>&1 || status=$?
}

run "0 issue(s)"
check "no findings: no gh call" '[[ $status == 0 && ! -s $CALLS ]]'

run "src/A.cs:1: X: message" "1 issue(s)"
check "findings, no open issue: creates one in M11" 'grep -q "^issue create .*M11 - Ongoing improvements" "$CALLS"'
check "the body lists the finding" 'grep -q "src/A.cs:1: X: message" "$BODY"'

OPEN_ISSUE=42
run "src/A.cs:1: X: message" "1 issue(s)"
check "findings, open issue: edits it" 'grep -q "^issue edit 42 " "$CALLS"'
check "findings, open issue: creates nothing" '! grep -q "^issue create" "$CALLS"'

long=()
for i in $(seq 1 2000); do long+=("src/A.cs:$i: X: a message long enough to overflow the body limit of an issue"); done
run "${long[@]}" "2000 issue(s)"
check "a long report is cut below the body limit" '[[ $(wc -c < "$BODY") -lt 65536 ]] && grep -q "more in the run log" "$BODY"'

run "error: build failed"
check "an unfinished report fails and touches nothing" '[[ $status != 0 && ! -s $CALLS ]]'

echo "$failures failure(s)"
[[ $failures == 0 ]]
