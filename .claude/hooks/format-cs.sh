#!/usr/bin/env bash
# PostToolUse hook: format the edited C# file with CSharpier.
# Reads the hook JSON from stdin; does nothing for non-.cs files.

input=$(cat)

# Extract tool_input.file_path without requiring jq, then unescape JSON backslashes.
file=$(printf '%s' "$input" \
  | grep -o '"file_path"[[:space:]]*:[[:space:]]*"[^"]*"' \
  | head -n 1 \
  | sed -E 's/^"file_path"[[:space:]]*:[[:space:]]*"(.*)"$/\1/; s/\\\\/\\/g')

case "$file" in
  *.cs) ;;
  *) exit 0 ;;
esac

cd "${CLAUDE_PROJECT_DIR:-.}" || exit 0
dotnet csharpier format "$file"
