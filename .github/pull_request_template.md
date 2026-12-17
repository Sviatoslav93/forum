## Summary

<!-- What does this PR change, and why? Link the issue if there is one. -->

## How it was tested

<!-- Tests added or updated, and any manual checks. -->

## Checklist

- [ ] Branch name follows `<type>/<short-description>` (or `release/X.Y.Z`, `hotfix/X.Y.Z`)
- [ ] Targets `develop` (only release and hotfix branches target `main`)
- [ ] PR title follows Conventional Commits (it becomes the squash commit message)
- [ ] Tests written first and passing (`dotnet test Forum.slnx`)
- [ ] Formatting passes (`dotnet csharpier check .`)
- [ ] Expected user errors are returned as `Result`, not thrown
