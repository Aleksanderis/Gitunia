#!/usr/bin/env bash
# Tests scripts/release-upload.sh with a fake gh that keeps the release in a folder (no network): create a draft, refill a
# draft, and on a published release add only missing files (#1612).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
fail() { echo "FAIL: $*" >&2; exit 1; }

mkdir -p "$tmp/stubs"
cat > "$tmp/stubs/gh" <<'STUB'
#!/usr/bin/env bash
# gh release view|create|upload|download against $FAKE_RELEASE (assets/ and a draft file).
set -euo pipefail
command="$2"; shift 3
files=(); clobber=""; pattern=""; output=""; fields=""
while [ "$#" -gt 0 ]; do
  case "$1" in
    --repo|--title|--jq) shift ;;
    --json) fields="$2"; shift ;;
    --pattern) pattern="$2"; shift ;;
    --output) output="$2"; shift ;;
    --clobber) clobber=1 ;;
    --draft|--verify-tag|--generate-notes) ;;
    *) files+=("$1") ;;
  esac
  shift
done
case "$command" in
  view)
    [ -f "$FAKE_RELEASE/draft" ] || exit 1
    if [ "$fields" = isDraft ]; then cat "$FAKE_RELEASE/draft"; else ls "$FAKE_RELEASE/assets"; fi ;;
  create|upload)
    if [ "$command" = create ]; then mkdir -p "$FAKE_RELEASE/assets"; echo true > "$FAKE_RELEASE/draft"; fi
    for file in "${files[@]}"; do
      name="$(basename "$file")"; name="${name//\~/.}"
      if [ -e "$FAKE_RELEASE/assets/$name" ] && [ -z "$clobber" ]; then echo "already exists: $name" >&2; exit 1; fi
      cp "$file" "$FAKE_RELEASE/assets/$name"
    done ;;
  download) cp "$FAKE_RELEASE/assets/$pattern" "$output" ;;
esac
STUB
chmod +x "$tmp/stubs/gh"

make_dist() { # <dir> <content> <name>...
  local dir="$1" content="$2" name; shift 2
  rm -rf "$dir"; mkdir -p "$dir"
  for name in "$@"; do
    printf '%s %s' "$content" "$name" > "$dir/$name"
    (cd "$dir" && sha256sum "$name" > "$name.sha256")
  done
}
run_upload() { env PATH="$tmp/stubs:$PATH" FAKE_RELEASE="$tmp/release" GITHUB_REPOSITORY=o/r "$root/scripts/release-upload.sh" v1.0.0 "$1"; }
asset() { cat "$tmp/release/assets/$1"; }

make_dist "$tmp/first" first a.tar.gz 'b~rc1.deb'
run_upload "$tmp/first" >/dev/null || fail "create failed"
[ "$(cat "$tmp/release/draft")" = true ] || fail "not a draft"
[ "$(asset a.tar.gz)" = "first a.tar.gz" ] || fail "asset not uploaded"

make_dist "$tmp/second" second a.tar.gz 'b~rc1.deb'
run_upload "$tmp/second" >/dev/null || fail "draft rerun failed"
[ "$(asset a.tar.gz)" = "second a.tar.gz" ] || fail "draft asset not replaced"

# Published: nothing is replaced, only missing files arrive. c lacks its checksum, d lacks its file, e lacks both.
echo false > "$tmp/release/draft"
printf 'published c' > "$tmp/release/assets/c.zip"
printf '%064d  d.zip\n' 0 > "$tmp/release/assets/d.zip.sha256"
make_dist "$tmp/third" third a.tar.gz 'b~rc1.deb' c.zip d.zip e.zip f.zip
cp "$tmp/third/f.zip.sha256" "$tmp/release/assets/f.zip.sha256"
out="$(run_upload "$tmp/third")" || fail "published rerun failed: $out"
[ "$(asset a.tar.gz)" = "second a.tar.gz" ] || fail "published asset replaced"
[ "$(asset b.rc1.deb)" = "second b~rc1.deb" ] || fail "published pre-release package replaced"
[ "$(asset c.zip)" = "published c" ] || fail "published c replaced"
(cd "$tmp/release/assets" && sha256sum -c c.zip.sha256 >/dev/null) || fail "added checksum does not match the published file"
[ ! -e "$tmp/release/assets/d.zip" ] || fail "file that fails its published checksum was added"
grep -q "d.zip is not added" <<<"$out" || fail "no warning: $out"
[ "$(asset e.zip)" = "third e.zip" ] || fail "missing file not added"
[ -e "$tmp/release/assets/e.zip.sha256" ] || fail "missing checksum not added"
[ "$(asset f.zip)" = "third f.zip" ] || fail "file matching its published checksum not added"
echo "ok"
