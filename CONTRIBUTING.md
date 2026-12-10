# Contributing

This repository follows [GitHub Flow](https://docs.github.com/en/get-started/using-github/github-flow): `main` is always releasable, and every change reaches it through a pull request from a short-lived branch.

## Workflow

1. Branch off the latest `main`.
2. Commit small, focused changes. Write the tests first.
3. Open a pull request into `main`. CI must pass.
4. Squash-merge, then delete the branch.

Don't push directly to `main`.

## Branch names

```
<type>/<short-description>
```

- Lowercase letters, digits, `.`, `_` and `-` only, e.g. `feat/report-message` or `fix/post-length-validation`.
- To link an issue, put its number in the description: `feat/42-report-message`.

| Type       | Use for                                        |
|------------|------------------------------------------------|
| `feat`     | A new feature                                  |
| `fix`      | A bug fix                                      |
| `refactor` | A code change that doesn't change behaviour    |
| `test`     | Adding or fixing tests only                    |
| `docs`     | Documentation only                             |
| `chore`    | Tooling, dependencies, maintenance             |
| `ci`       | CI/CD pipeline changes                         |
| `perf`     | Performance improvements                       |

CI rejects pull requests from branches that don't match this pattern.

## Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<scope>): <summary>
```

- `type` is one of the branch types above.
- `scope` is the service or area, e.g. `posts`, `reporting` or `common`.
- `summary` is in the imperative mood, lowercase, with no trailing period.

Examples:

```
feat(reporting): add ReportMessage command
fix(posts): reject empty message body
chore: pin dotnet-ef to 11.0.0
```

Add `!` after the type or scope for a breaking change (e.g. `feat(posts)!: ...`) and explain it in the commit body.

Pull requests are squash-merged, so the **PR title** becomes the commit on `main`. It must follow this format too.

## Before opening a pull request

Run `dotnet husky install` once after cloning: the pre-commit hook then checks the formatting of staged files. Before opening a pull request, also run:

```bash
dotnet csharpier format .
npm run format --prefix src/Frontend/forum-client
dotnet build Forum.slnx
dotnet test Forum.slnx
```
