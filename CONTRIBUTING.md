# Contributing

This repository follows [Git Flow](https://nvie.com/posts/a-successful-git-branching-model/):

- `main` holds released code only. Every commit on it is a tagged release (`vX.Y.Z`).
- `develop` is the default branch: what the next release will contain.
- Every change reaches `main` or `develop` through a pull request. Don't push to either directly.

| Branch                         | Branch off      | Pull request into | Merge method |
|--------------------------------|-----------------|-------------------|--------------|
| `<type>/<description>`         | `develop`       | `develop`         | Squash       |
| `release/X.Y.Z`                | `develop`       | `main`            | Merge commit |
| `<type>/<description>` (fix)   | `release/X.Y.Z` | `release/X.Y.Z`   | Squash       |
| `hotfix/X.Y.Z`                 | `main`          | `main`            | Merge commit |
| `main` (back-merge)            | –               | `develop`         | Merge commit |

Release and hotfix pull requests use a merge commit, not a squash, so `main` and `develop` share history and later back-merges stay clean.

## Workflow

### Features and fixes

1. Branch off the latest `develop`.
2. Commit small, focused changes. Write the tests first.
3. Open a pull request into `develop`. CI must pass.
4. Squash-merge, then delete the branch.

### Releases

1. Branch `release/X.Y.Z` off `develop` ([SemVer](https://semver.org/)).
2. Only stabilisation goes in: fix pull requests into the release branch, version bumps, release notes.
3. Open a pull request from `release/X.Y.Z` into `main`, titled `chore(release): X.Y.Z`, and merge it with a merge commit.
4. The Release workflow tags the merge commit `vX.Y.Z` and creates a GitHub Release with generated notes.
5. Open a pull request from `main` into `develop` and merge it with a merge commit, so the release fixes reach `develop`.

### Hotfixes

1. Branch `hotfix/X.Y.Z` off `main`, bumping the patch version.
2. Fix it, test first, open a pull request into `main` and merge it with a merge commit. It is tagged like a release.
3. Back-merge `main` into `develop` as above.

## Branch names

```
<type>/<short-description>
release/X.Y.Z
hotfix/X.Y.Z
```

- Lowercase letters, digits, `.`, `_` and `-` only, e.g. `feat/report-message` or `fix/post-length-validation`.
- To link an issue, put its number in the description: `feat/42-report-message`.
- `X.Y.Z` is the version that will be released, e.g. `release/1.2.0` or `hotfix/1.2.1`.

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

CI rejects a pull request whose branch doesn't match these patterns, or whose branch may not target its base: only `release/X.Y.Z` and `hotfix/X.Y.Z` may target `main`.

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

Feature and fix pull requests are squash-merged, so the **PR title** becomes the commit on `develop`. It must follow this format too. Release and hotfix pull requests are merge commits; title them `chore(release): X.Y.Z` or `fix(<scope>): <summary>`.

## Before opening a pull request

Run `dotnet husky install` once after cloning: the pre-commit hook then checks the formatting of staged files. Before opening a pull request, also run:

```bash
dotnet csharpier format .
npm run format --prefix src/Frontend/forum-client
dotnet build Forum.slnx
dotnet test Forum.slnx
```
