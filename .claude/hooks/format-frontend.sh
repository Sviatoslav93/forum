#!/usr/bin/env bash
# PostToolUse hook: format the edited Angular client file with Prettier.
# Reads the hook JSON from stdin; does nothing for files outside src/Frontend/forum-client.

input=$(cat)

# Extract tool_input.file_path without requiring jq, then unescape JSON backslashes.
file=$(printf '%s' "$input" \
  | grep -o '"file_path"[[:space:]]*:[[:space:]]*"[^"]*"' \
  | head -n 1 \
  | sed -E 's/^"file_path"[[:space:]]*:[[:space:]]*"(.*)"$/\1/; s/\\\\/\\/g')

normalized=${file//\\//}
case "$normalized" in
  */src/Frontend/forum-client/node_modules/*) exit 0 ;;
  */src/Frontend/forum-client/*) ;;
  *) exit 0 ;;
esac

client="${CLAUDE_PROJECT_DIR:-.}/src/Frontend/forum-client"
prettier="$client/node_modules/prettier/bin/prettier.cjs"
[ -f "$prettier" ] || exit 0

cd "$client" || exit 0
node "$prettier" --write --ignore-unknown "$file"
