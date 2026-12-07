#!/usr/bin/env bash
# Builds the "harbor" showcase behind the landing page feature screenshots (#1517): five throwaway repositories and a session
# with all five as tabs, under a directory you give. Never touches a real repository.
#
#   scripts/showcase-repos.sh <dir>
#
# <dir> must not exist yet (or be empty). It gets:
#   harbor/            a Go job-queue service: four authors, a dated history with merged and open branches (chore/, feature/,
#                      fix/, hotfix/, refactor/, release/), tags v1.0.0, v1.0.1 and v1.1.0-rc1, an origin it is one commit ahead
#                      of, a stash, and a reflog with checkouts, merges and a reset
#   harbor-priority/, harbor-release-1.1/, harbor-store-timeout/   linked worktrees of harbor
#   origin.git/        harbor's remote (bare)
#   lumen-ui/, tidepool/, nightjar-cli/, quill-docs/                small repositories for the other tabs
#   session.json       the five tabs, harbor first: copy it to $XDG_STATE_HOME/gitunia/session.json, or pass it to
#                      scripts/screenshot.sh as GITUNIA_SCREENSHOT_SESSION
#
# Landing page shot (the feature shots are 150x46; see docs/testing.md, "Landing page screenshots"):
#   scripts/showcase-repos.sh /tmp/showcase
#   GITUNIA_SCREENSHOT_SESSION=/tmp/showcase/session.json scripts/screenshot.sh render --binary <gitunia> \
#     --repo /tmp/showcase/harbor --size 150x46 --scenarios showcase-diff --out <dir>
#
# Deterministic: fixed dates and identities, git's global and system config ignored. Needs git and perl (bash, Linux or macOS).
set -euo pipefail

[ $# -eq 1 ] || { echo "usage: scripts/showcase-repos.sh <dir>" >&2; exit 2; }
for tool in git perl; do command -v "$tool" >/dev/null 2>&1 || { echo "missing tool '$tool'" >&2; exit 3; }; done
mkdir -p "$1"
# The physical path: git reports repositories by it (macOS /tmp is a symlink), and the session must match what git says.
root="$(cd "$1" && pwd -P)"
[ -z "$(ls -A "$root")" ] || { echo "$root is not empty" >&2; exit 2; }
case "$root" in *'"'* | *'\'*) echo "the path must not contain a double quote or a backslash (it goes into session.json)" >&2; exit 2 ;; esac

# An inherited GIT_DIR (a hook, an alias) would send every command below into another repository.
unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_OBJECT_DIRECTORY GIT_COMMON_DIR
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_CONFIG_NOSYSTEM=1 TZ=UTC
export GIT_COMMITTER_NAME GIT_COMMITTER_EMAIL GIT_AUTHOR_NAME GIT_AUTHOR_EMAIL GIT_AUTHOR_DATE GIT_COMMITTER_DATE

repo=""
g() { git -C "$repo" -c init.defaultBranch=main -c commit.gpgsign=false -c tag.gpgsign=false -c core.autocrlf=false "$@"; }

as() { # as <who> <date>: sets the identity and the clock for the next git commands
  case "$1" in
    mira) GIT_AUTHOR_NAME="Mira Okafor" GIT_AUTHOR_EMAIL=mira@harbor.example ;;
    tomas) GIT_AUTHOR_NAME="Tomas Ruiz" GIT_AUTHOR_EMAIL=tomas@harbor.example ;;
    priya) GIT_AUTHOR_NAME="Priya Nair" GIT_AUTHOR_EMAIL=priya@harbor.example ;;
    jonas) GIT_AUTHOR_NAME="Jonas Berg" GIT_AUTHOR_EMAIL=jonas@harbor.example ;;
    *) echo "unknown author $1" >&2; exit 1 ;;
  esac
  GIT_COMMITTER_NAME="$GIT_AUTHOR_NAME" GIT_COMMITTER_EMAIL="$GIT_AUTHOR_EMAIL"
  GIT_AUTHOR_DATE="$2 +0000" GIT_COMMITTER_DATE="$2 +0000"
}

put() { # put <path>: writes stdin to <path> in the current repository
  mkdir -p "$(dirname "$repo/$1")"
  cat >"$repo/$1"
}

rep() { # rep <path> <perl substitution>: edits a file of the current repository; fails when nothing matched
  local before
  before="$(cat "$repo/$1")"
  perl -0pi -e "$2" "$repo/$1"
  [ "$(cat "$repo/$1")" != "$before" ] || { echo "showcase-repos.sh: the edit of $1 no longer matches" >&2; exit 1; }
}

commit() { # commit <who> <date> <subject>: stages everything and commits
  as "$1" "$2"
  g add -A
  g commit -q -m "$3"
}

merge() { # merge <who> <date> <branch> <subject>: a merge commit, never a fast-forward
  as "$1" "$2"
  g merge -q --no-ff -m "$4" "$3"
}

# ---------------------------------------------------------------------------------------------------------------- harbor
repo="$root/harbor"
mkdir -p "$repo"
g init -q

put go.mod <<'EOF'
module github.com/harbor-dev/harbor

go 1.23
EOF
put README.md <<'EOF'
# harbor

A small job queue service: enqueue over HTTP, process with a worker pool.

## Running

    go run ./cmd/harbor

Configuration comes from the environment (`HARBOR_ADDR`, `HARBOR_WORKERS`).
EOF
put cmd/harbor/main.go <<'EOF'
package main

import (
	"log"
	"net/http"

	"github.com/harbor-dev/harbor/internal/api"
)

func main() {
	log.Println("harbor listening on :8080")
	log.Fatal(http.ListenAndServe(":8080", api.Routes()))
}
EOF
commit mira "2026-09-01T09:12:00" "Initial commit"

put internal/queue/queue.go <<'EOF'
package queue

import (
	"context"
	"sync"
	"time"
)

// Job is one unit of work.
type Job struct {
	ID        string
	Kind      string
	Payload   []byte
	Attempts  int
	CreatedAt time.Time
}

// Queue is an in-memory FIFO of jobs.
type Queue struct {
	mu     sync.Mutex
	jobs   []Job
	wake   chan struct{}
	closed bool
}

// New returns an empty queue.
func New() *Queue {
	return &Queue{wake: make(chan struct{}, 1)}
}

// Push adds a job to the end of the queue.
func (q *Queue) Push(j Job) error {
	q.mu.Lock()
	defer q.mu.Unlock()
	if q.closed {
		return ErrClosed
	}
	q.jobs = append(q.jobs, j)
	select {
	case q.wake <- struct{}{}:
	default:
	}
	return nil
}

// Pop waits for the next job.
func (q *Queue) Pop(ctx context.Context) (Job, error) {
	for {
		q.mu.Lock()
		if len(q.jobs) > 0 {
			j := q.jobs[0]
			q.jobs = q.jobs[1:]
			q.mu.Unlock()
			return j, nil
		}
		closed := q.closed
		q.mu.Unlock()
		if closed {
			return Job{}, ErrClosed
		}
		select {
		case <-ctx.Done():
			return Job{}, ctx.Err()
		case <-q.wake:
		}
	}
}

// Close stops the queue; Pop returns ErrClosed once it is empty.
func (q *Queue) Close() {
	q.mu.Lock()
	q.closed = true
	q.mu.Unlock()
}
EOF
put internal/queue/errors.go <<'EOF'
package queue

import "errors"

// ErrClosed is returned by Push and Pop after Close.
var ErrClosed = errors.New("queue closed")
EOF
commit tomas "2026-09-02T14:40:00" "Add an in-memory job queue"

put internal/worker/pool.go <<'EOF'
package worker

import (
	"context"
	"log"

	"github.com/harbor-dev/harbor/internal/queue"
)

// Handler processes one job.
type Handler func(context.Context, queue.Job) error

// Pool runs n workers over a queue.
type Pool struct {
	q       *queue.Queue
	handler Handler
	n       int
}

// NewPool returns a pool of n workers.
func NewPool(q *queue.Queue, n int, h Handler) *Pool {
	return &Pool{q: q, handler: h, n: n}
}

// Run starts the workers and blocks until ctx is done.
func (p *Pool) Run(ctx context.Context) {
	done := make(chan struct{})
	for i := 0; i < p.n; i++ {
		go func() {
			defer func() { done <- struct{}{} }()
			for {
				j, err := p.q.Pop(ctx)
				if err != nil {
					return
				}
				if err := p.handler(ctx, j); err != nil {
					log.Printf("job %s failed: %v", j.ID, err)
				}
			}
		}()
	}
	for i := 0; i < p.n; i++ {
		<-done
	}
}
EOF
commit tomas "2026-09-04T10:05:00" "Add a worker pool"

put internal/api/handlers.go <<'EOF'
package api

import (
	"encoding/json"
	"net/http"
)

type enqueueRequest struct {
	Kind    string          `json:"kind"`
	Payload json.RawMessage `json:"payload"`
}

// Routes returns the HTTP routes of the service.
func Routes() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("POST /jobs", enqueue)
	mux.HandleFunc("GET /jobs/{id}", status)
	return mux
}

func enqueue(w http.ResponseWriter, r *http.Request) {
	var req enqueueRequest
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		http.Error(w, "bad request", http.StatusBadRequest)
		return
	}
	w.WriteHeader(http.StatusAccepted)
}

func status(w http.ResponseWriter, r *http.Request) {
	w.WriteHeader(http.StatusOK)
}
EOF
commit priya "2026-09-07T16:22:00" "Add HTTP handlers for enqueue and status"

put internal/config/config.go <<'EOF'
package config

import (
	"os"
	"strconv"
)

// Config is the service configuration.
type Config struct {
	Addr    string
	Workers int
}

// FromEnv reads the configuration from the environment.
func FromEnv() Config {
	c := Config{Addr: ":8080", Workers: 4}
	if v := os.Getenv("HARBOR_ADDR"); v != "" {
		c.Addr = v
	}
	if v, err := strconv.Atoi(os.Getenv("HARBOR_WORKERS")); err == nil && v > 0 {
		c.Workers = v
	}
	return c
}
EOF
commit jonas "2026-09-09T11:30:00" "Load config from the environment"

put internal/queue/queue_test.go <<'EOF'
package queue

import (
	"context"
	"testing"
)

func TestPushPop(t *testing.T) {
	q := New()
	if err := q.Push(Job{ID: "a"}); err != nil {
		t.Fatal(err)
	}
	j, err := q.Pop(context.Background())
	if err != nil || j.ID != "a" {
		t.Fatalf("got %v, %v", j, err)
	}
}
EOF
commit tomas "2026-09-10T09:48:00" "Cover push and pop with a test"

# feature/store: merged
g switch -q -c feature/store
put internal/store/store.go <<'EOF'
package store

import (
	"context"

	"github.com/harbor-dev/harbor/internal/queue"
)

// Store keeps jobs across restarts.
type Store interface {
	Save(ctx context.Context, j queue.Job) error
	Load(ctx context.Context) ([]queue.Job, error)
}
EOF
commit jonas "2026-09-14T13:10:00" "Add a Store interface"
put internal/store/postgres.go <<'EOF'
package store

import (
	"context"
	"database/sql"

	"github.com/harbor-dev/harbor/internal/queue"
)

// Postgres is a Store backed by a jobs table.
type Postgres struct{ db *sql.DB }

// NewPostgres returns a Store over db.
func NewPostgres(db *sql.DB) *Postgres { return &Postgres{db: db} }

func (p *Postgres) Save(ctx context.Context, j queue.Job) error {
	_, err := p.db.ExecContext(ctx, `INSERT INTO jobs (id, kind, payload, attempts) VALUES ($1, $2, $3, $4)`,
		j.ID, j.Kind, j.Payload, j.Attempts)
	return err
}

func (p *Postgres) Load(ctx context.Context) ([]queue.Job, error) {
	rows, err := p.db.QueryContext(ctx, `SELECT id, kind, payload, attempts FROM jobs`)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var jobs []queue.Job
	for rows.Next() {
		var j queue.Job
		if err := rows.Scan(&j.ID, &j.Kind, &j.Payload, &j.Attempts); err != nil {
			return nil, err
		}
		jobs = append(jobs, j)
	}
	return jobs, rows.Err()
}
EOF
commit jonas "2026-09-16T17:45:00" "Add Postgres store behind a Store interface"
g switch -q main
merge mira "2026-09-18T10:00:00" feature/store "Merge feature/store"
g branch -q -d feature/store
as mira "2026-09-22T09:00:00"
g tag -a v1.0.0 -m "harbor 1.0.0"

# hotfix/1.0.1: merged and tagged, branch kept
g switch -q -c hotfix/1.0.1
rep internal/api/handlers.go 's/\tif err := json.NewDecoder\(r.Body\).Decode\(&req\); err != nil \{/\tif err := json.NewDecoder(r.Body).Decode(&req); err != nil || len(req.Payload) == 0 {/'
commit mira "2026-09-24T19:00:00" "Fix panic on an empty payload"
g switch -q main
merge mira "2026-09-25T05:00:00" hotfix/1.0.1 "Merge hotfix/1.0.1"
as mira "2026-09-25T05:10:00"
g tag -a v1.0.1 -m "harbor 1.0.1"

put internal/queue/park.go <<'EOF'
package queue

import "time"

// Parked holds jobs that ran out of attempts until someone replays them.
type Parked struct {
	Job      Job
	ParkedAt time.Time
}

// Replay moves parked jobs back onto the queue.
func (q *Queue) Replay(parked []Parked) error {
	for _, p := range parked {
		p.Job.Attempts = 0
		if err := q.Push(p.Job); err != nil {
			return err
		}
	}
	return nil
}
EOF
commit tomas "2026-10-08T23:00:00" "Add replay for parked jobs"

# fix/store-timeout: merged, branch kept (it has a worktree)
g switch -q -c fix/store-timeout
put internal/store/timeout.go <<'EOF'
package store

import (
	"context"
	"time"
)

// callTimeout bounds every store call, so a slow database cannot stall a worker.
const callTimeout = 5 * time.Second

func withTimeout(ctx context.Context) (context.Context, context.CancelFunc) {
	return context.WithTimeout(ctx, callTimeout)
}
EOF
rep internal/store/postgres.go 's/func \(p \*Postgres\) Save\(ctx context.Context, j queue.Job\) error \{\n/func (p *Postgres) Save(ctx context.Context, j queue.Job) error {\n\tctx, cancel := withTimeout(ctx)\n\tdefer cancel()\n/'
commit jonas "2026-10-09T16:00:00" "Apply the job timeout to store calls"
g switch -q main
merge jonas "2026-10-11T22:00:00" fix/store-timeout "Merge fix/store-timeout"

# refactor/api-errors: open
g switch -q -c refactor/api-errors main
put internal/api/errors.go <<'EOF'
package api

import (
	"encoding/json"
	"net/http"
)

// Error is the JSON error body of every failed request.
type Error struct {
	Status  int    `json:"-"`
	Code    string `json:"code"`
	Message string `json:"message"`
}

func (e Error) write(w http.ResponseWriter) {
	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(e.Status)
	_ = json.NewEncoder(w).Encode(e)
}
EOF
commit priya "2026-10-12T02:00:00" "Introduce a typed api.Error"
rep internal/api/handlers.go 's/http.Error\(w, "bad request", http.StatusBadRequest\)/Error{Status: http.StatusBadRequest, Code: "bad_request", Message: "the body is not a job"}.write(w)/'
commit priya "2026-10-12T06:00:00" "Use api.Error in every handler"

g switch -q main
put migrations/0001_jobs.sql <<'EOF'
CREATE TABLE IF NOT EXISTS jobs (
    id         TEXT PRIMARY KEY,
    kind       TEXT NOT NULL,
    payload    BYTEA NOT NULL,
    attempts   INT NOT NULL DEFAULT 0,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
EOF
commit priya "2026-10-12T08:00:00" "Add schema migrations on start"

# The remote: origin knows main up to here, and the shared branches.
git -c init.defaultBranch=main init -q --bare "$root/origin.git"
g remote add origin "$root/origin.git"
g push -q origin main hotfix/1.0.1 fix/store-timeout refactor/api-errors v1.0.0 v1.0.1
g branch -q -u origin/main main

# Open branches off the current main.
g switch -q -c chore/go-1.24
rep go.mod 's/^go 1.23$/go 1.24/m'
commit tomas "2026-10-12T11:00:00" "Bump Go to 1.24"
g switch -q -c feature/dead-letter main
put internal/queue/expire.go <<'EOF'
package queue

import "time"

// parkedTTL is how long a parked job waits for a replay before it is dropped.
const parkedTTL = 7 * 24 * time.Hour

// Expire drops parked jobs older than parkedTTL.
func Expire(parked []Parked, now time.Time) []Parked {
	kept := parked[:0]
	for _, p := range parked {
		if now.Sub(p.ParkedAt) < parkedTTL {
			kept = append(kept, p)
		}
	}
	return kept
}
EOF
commit tomas "2026-10-12T15:00:00" "Expire parked jobs after 7 days"
g switch -q -c feature/priority-queues main
rep internal/queue/queue.go 's/\tAttempts  int\n/\tAttempts  int\n\tPriority  int\n/'
commit mira "2026-10-12T10:30:00" "Add a priority field to jobs"
g switch -q -c feature/metrics main
put internal/api/metrics.go <<'EOF'
package api

import "net/http"

// metrics serves the job counters in the Prometheus text format.
func metrics(w http.ResponseWriter, r *http.Request) {
	w.Header().Set("Content-Type", "text/plain; version=0.0.4")
	_, _ = w.Write([]byte("harbor_jobs_enqueued_total 0\n"))
}
EOF
commit priya "2026-10-12T12:15:00" "Expose job counters at /metrics"
g switch -q -c fix/worker-shutdown main
rep internal/worker/pool.go 's|\t\t\t\tif err != nil \{\n\t\t\t\t\treturn\n|\t\t\t\tif err != nil {\n\t\t\t\t\t// ErrClosed and a cancelled ctx both end the worker.\n\t\t\t\t\treturn\n|'
commit jonas "2026-10-12T13:40:00" "Stop workers cleanly on shutdown"
g switch -q -c release/1.1 main
put CHANGELOG.md <<'EOF'
# Changelog

## 1.1.0 (unreleased)

- Replay parked jobs.
- Store calls time out after five seconds.
- Schema migrations run on start.
EOF
commit mira "2026-10-12T09:30:00" "Prepare release 1.1"
as mira "2026-10-12T09:35:00"
g tag -a v1.1.0-rc1 -m "harbor 1.1.0-rc1"

# HEAD: one commit ahead of origin/main, the one the Diffs shot opens.
g switch -q main
put internal/queue/queue.go <<'EOF'
package queue

import (
	"context"
	"sync"
	"time"
)

// Job is one unit of work.
type Job struct {
	ID        string
	Kind      string
	Payload   []byte
	Attempts  int
	MaxTries  int
	NotBefore time.Time
	CreatedAt time.Time
}

// Queue is an in-memory FIFO of jobs.
type Queue struct {
	mu     sync.Mutex
	jobs   []Job
	wake   chan struct{}
	closed bool
}

// New returns an empty queue.
func New() *Queue {
	return &Queue{wake: make(chan struct{}, 1)}
}

// Push adds a job to the end of the queue.
func (q *Queue) Push(j Job) error {
	q.mu.Lock()
	defer q.mu.Unlock()
	if q.closed {
		return ErrClosed
	}
	q.jobs = append(q.jobs, j)
	select {
	case q.wake <- struct{}{}:
	default:
	}
	return nil
}

// Pop waits for the next ready job.
func (q *Queue) Pop(ctx context.Context) (Job, error) {
	for {
		q.mu.Lock()
		if i := q.ready(); i >= 0 {
			j := q.take(i)
			q.mu.Unlock()
			return j, nil
		}
		closed := q.closed
		q.mu.Unlock()
		if closed {
			return Job{}, ErrClosed
		}
		select {
		case <-ctx.Done():
			return Job{}, ctx.Err()
		case <-q.wake:
		case <-time.After(time.Second):
		}
	}
}

// Close stops the queue; Pop returns ErrClosed once it is empty.
func (q *Queue) Close() {
	q.mu.Lock()
	q.closed = true
	q.mu.Unlock()
}

// ready returns the index of the oldest job whose NotBefore has passed, or -1.
func (q *Queue) ready() int {
	now := time.Now()
	for i, j := range q.jobs {
		if !j.NotBefore.After(now) {
			return i
		}
	}
	return -1
}

// take removes job i from the queue and returns it.
func (q *Queue) take(i int) Job {
	j := q.jobs[i]
	q.jobs = append(q.jobs[:i], q.jobs[i+1:]...)
	return j
}
EOF
put internal/queue/retry.go <<'EOF'
package queue

import (
	"math/rand/v2"
	"time"
)

// Backoff returns the wait before attempt n: exponential from base, capped at max, with full jitter.
func Backoff(n int, base, max time.Duration) time.Duration {
	d := base << n
	if d <= 0 || d > max {
		d = max
	}
	return time.Duration(rand.Int64N(int64(d)))
}

// Retry puts a failed job back with a delay, or reports false when it is out of attempts.
func (q *Queue) Retry(j Job, now time.Time) (bool, error) {
	j.Attempts++
	if j.MaxTries > 0 && j.Attempts >= j.MaxTries {
		return false, nil
	}
	j.NotBefore = now.Add(Backoff(j.Attempts, time.Second, 5*time.Minute))
	return true, q.Push(j)
}
EOF
put internal/queue/retry_test.go <<'EOF'
package queue

import (
	"testing"
	"time"
)

func TestBackoffStaysUnderTheCap(t *testing.T) {
	for n := 0; n < 40; n++ {
		if d := Backoff(n, time.Second, time.Minute); d < 0 || d > time.Minute {
			t.Fatalf("attempt %d: %v", n, d)
		}
	}
}
EOF
rep internal/worker/pool.go 's|\t\t\t\tif err := p.handler\(ctx, j\); err != nil \{\n\t\t\t\t\tlog.Printf\("job %s failed: %v", j.ID, err\)\n\t\t\t\t\}|\t\t\t\tif err := p.handler(ctx, j); err != nil {\n\t\t\t\t\tlog.Printf("job %s failed: %v", j.ID, err)\n\t\t\t\t\tif again, _ := p.q.Retry(j, time.Now()); !again {\n\t\t\t\t\t\tlog.Printf("job %s parked after %d attempts", j.ID, j.Attempts+1)\n\t\t\t\t\t}\n\t\t\t\t}|; s|\t"log"\n|\t"log"\n\t"time"\n|'
rep internal/config/config.go 's|\tWorkers int\n|\tWorkers int\n\tMaxTries int\n|; s|c := Config\{Addr: ":8080", Workers: 4\}|c := Config{Addr: ":8080", Workers: 4, MaxTries: 5}|'
rep README.md 's|\(`HARBOR_ADDR`, `HARBOR_WORKERS`\)|(`HARBOR_ADDR`, `HARBOR_WORKERS`, `HARBOR_MAX_TRIES`)|'
rep internal/api/handlers.go 's|\tw.WriteHeader\(http.StatusAccepted\)|\t// Failed jobs are retried with backoff (see queue.Retry).\n\tw.WriteHeader(http.StatusAccepted)|'
commit mira "2026-10-13T01:00:00" "Retry failed jobs with exponential backoff and jitter"

# Linked worktrees, a stash and a reflog trail (checkouts, a reset).
as mira "2026-10-13T02:00:00"
g worktree add -q "$root/harbor-priority" feature/priority-queues
g worktree add -q "$root/harbor-release-1.1" release/1.1
g worktree add -q "$root/harbor-store-timeout" fix/store-timeout
g switch -q refactor/api-errors
g switch -q main
printf '\n## Metrics\n\nScrape `/metrics` for job counters and a latency histogram.\n' >>"$repo/README.md"
g stash push -q -m "wip: metrics section in the README"
g reset -q --hard HEAD

# ------------------------------------------------------------------------------------------------------ the other tabs
small() { # small <name> <who> <first date> <file> <content> <subject>...: a short linear history
  local name="$1" who="$2" date="$3" file="$4" content="$5" i=0
  shift 5
  repo="$root/$name"
  mkdir -p "$repo"
  g init -q
  printf '# %s\n' "$name" | put README.md
  printf '%s\n' "$content" | put "$file"
  commit "$who" "${date}T10:00:00" "Initial commit"
  for subject in "$@"; do
    i=$((i + 1))
    printf '%s %d\n' "$content" "$i" >>"$repo/$file"
    commit "$who" "${date}T1$i:30:00" "$subject"
  done
}
small lumen-ui priya 2026-10-01 src/Button.tsx "export const Button = () => null;" "Add the Button component" "Theme tokens for light and dark"
small tidepool jonas 2026-09-20 src/lib.rs "pub fn pool() {}" "Bounded connection pool" "Health checks every 30 s"
small nightjar-cli tomas 2026-10-03 main.go "package main" "Parse flags with a subcommand table" "Shell completion for bash and zsh"
small quill-docs mira 2026-09-28 docs/index.md "# Quill" "Getting started page" "Fix broken links in the API reference"

# -------------------------------------------------------------------------------------------------------- the session
entries=""
for name in harbor lumen-ui tidepool nightjar-cli quill-docs; do
  entries+="{\"workingTreePath\":\"$root/$name\",\"gitDirectory\":\"$root/$name/.git\",\"commonDirectory\":\"$root/$name/.git\",\"focusedPane\":\"Graph\"},"
done
printf '{"version":1,"activeTabIndex":0,"tabs":[%s],"recents":[],"pins":[]}\n' "${entries%,}" >"$root/session.json"
echo "showcase in $root (session: $root/session.json)"
