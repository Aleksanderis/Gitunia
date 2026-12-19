#!/usr/bin/env bash
# Puts the findings of inspect.sh into one GitHub issue (#1579): updates the open one, else creates it. No findings,
# no change. Used by .github/workflows/inspect.yml; needs gh with GH_TOKEN and the GITHUB_* variables of a run.
# Usage: inspect-issue.sh <output of inspect.sh>
set -euo pipefail

report="$1"
title="Code inspection findings"
milestone="M11 - Ongoing improvements"

summary="$(tail -n 1 "$report")"
if [[ ! "$summary" =~ ^([0-9]+)\ issue\(s\)$ ]]; then
    echo "not a finished inspection report: $report" >&2
    exit 2
fi

count="${BASH_REMATCH[1]}"
if [[ "$count" == 0 ]]; then
    echo "No findings, no issue change."
    exit 0
fi

body="$(mktemp)"
{
    echo "### 🔎 Code inspection"
    echo "<!-- agent: inspection -->"
    echo
    echo "$count finding(s) on ${GITHUB_SHA:0:8} ([run]($GITHUB_SERVER_URL/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID))."
    echo
    echo 'Acceptance: the findings below are fixed (or suppressed with a reason); the next run of `inspect.yml` reports none.'
    echo
    echo '```text'
    # GitHub limits a body to 65536 characters.
    sed '$d' "$report" | LC_ALL=C awk '{ size += length($0) + 1 } size <= 60000 { print } END { if (size > 60000) print "... more in the run log" }'
    echo '```'
    echo
    echo "---"
    echo "<sub>Code inspection workflow · rewritten by every run with findings</sub>"
} > "$body"

# Filtered here: `gh issue list --author app/github-actions` finds nothing.
number="$(gh issue list --state open --limit 1000 --json number,title,author \
    --jq "map(select(.title == \"$title\" and .author.login == \"app/github-actions\")) | .[0].number // \"\"")"

if [[ -n "$number" ]]; then
    gh issue edit "$number" --body-file "$body"
else
    gh issue create --title "$title" --body-file "$body" --milestone "$milestone" --label area:infra --label agent-created
fi
