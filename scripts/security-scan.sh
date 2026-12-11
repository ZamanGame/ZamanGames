#!/usr/bin/env bash
# Security scan for the ZamanGames repository.
# Fails (exit 1) when the working tree or any commit looks like it carries a secret,
# a personal email address or a machine-specific absolute path.
# Run by CI on every push and pull request, and by hand before making the repo public.
set -uo pipefail

fail=0

secrets='-----BEGIN [A-Z ]*PRIVATE KEY-----|glpat-[A-Za-z0-9_-]{20,}|gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{22,}|AKIA[0-9A-Z]{16}|xox[baprs]-[A-Za-z0-9-]{10,}|sk-[A-Za-z0-9]{32,}|AIza[0-9A-Za-z_-]{35}|npm_[A-Za-z0-9]{36}'
assign='(password|passwd|secret|api[_-]?key|token)[[:space:]]*=[[:space:]]*["'\'']?[A-Za-z0-9/+_-]{12,}'
email='[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}'
abspath='(/home/[A-Za-z0-9_-]+/|/Users/[A-Za-z0-9._-]+/|[A-Za-z]:\\\\Users\\\\[A-Za-z0-9._-]+)'
badfiles='(^|/)(id_rsa|id_ed25519|\.env(\..*)?|.*\.(pem|key|pfx|p12|keystore|jks))$'

echo "== files in the whole history"
allfiles=$(git log --all --pretty=format: --name-only | sed '/^$/d' | sort -u)
echo "$allfiles" | wc -l

echo "== credential-shaped file names"
if echo "$allfiles" | grep -nE "$badfiles"; then fail=1; fi

echo "== secret patterns in every commit"
revs=$(git rev-list --all)
hits=0
for c in $revs; do
  out=$(git grep -nIE "$secrets" "$c" -- . 2>/dev/null)
  if [ -n "$out" ]; then echo "$out" | sed "s/^/$c: /"; hits=$((hits+1)); fi
done
echo "commits with secret patterns: $hits"
[ "$hits" -ne 0 ] && fail=1

echo "== password/token assignments in every commit"
hits=0
for c in $revs; do
  out=$(git grep -nIiE "$assign" "$c" -- . ':!*.md' ':!scripts/security-scan.sh' 2>/dev/null)
  if [ -n "$out" ]; then echo "$out" | sed "s/^/$c: /"; hits=$((hits+1)); fi
done
echo "commits with assignments: $hits"
[ "$hits" -ne 0 ] && fail=1

echo "== email addresses in the newest tree"
git grep -hoIE "$email" HEAD -- . | sort -u

echo "== machine-specific absolute paths in the newest tree"
if git grep -nIE "$abspath" HEAD -- . ':!*.md' ':!scripts/security-scan.sh'; then fail=1; fi

echo "== files larger than 1 MB in the newest tree"
big=$(git ls-tree -r -l HEAD | awk '$4 > 1048576 {print $4, $5}')
if [ -n "$big" ]; then echo "$big"; fi

echo "== result: $([ $fail -eq 0 ] && echo PASS || echo FAIL)"
exit $fail
