#!/usr/bin/env bash
# SessionEnd hook: rename this session's plan files in plans/ from
# "<words>-of-<session-id>.md" to "YYYY-MM-DD-<slug>.md".
# The slug comes from the plan's first "# " heading (falls back to the
# auto-generated words). Plans from other sessions are left alone, since a
# running session still refers to its plan by the original path.

input=$(cat)
session_id=$(printf '%s' "$input" \
  | grep -o '"session_id"[[:space:]]*:[[:space:]]*"[^"]*"' \
  | head -n 1 \
  | sed -E 's/.*"([^"]*)"$/\1/')
[ -n "$session_id" ] || exit 0

plans_dir="${CLAUDE_PROJECT_DIR:-.}/plans"
[ -d "$plans_dir" ] || exit 0

slugify() {
  printf '%s' "$1" \
    | tr '[:upper:]' '[:lower:]' \
    | sed -E 's/[^a-z0-9]+/-/g; s/^-+//; s/-+$//' \
    | cut -c1-60 \
    | sed -E 's/-+$//'
}

shopt -s nullglob
for file in "$plans_dir"/*-of-"$session_id".md; do
  heading=$(grep -m 1 -E '^# ' "$file" | sed -E 's/^# +//; s/^[Pp]lan:[[:space:]]*//')
  slug=$(slugify "$heading")
  if [ -z "$slug" ]; then
    base=$(basename "$file" .md)
    slug=$(slugify "${base%-of-"$session_id"}")
  fi
  [ -n "$slug" ] || slug="plan"

  date=$(date -r "$file" +%F 2>/dev/null || date +%F)
  target="$plans_dir/$date-$slug.md"
  n=2
  while [ -e "$target" ]; do
    target="$plans_dir/$date-$slug-$n.md"
    n=$((n + 1))
  done

  mv "$file" "$target"
done
