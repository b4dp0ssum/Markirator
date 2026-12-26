# Automatic Versioning and Git Hooks

Build, run, and test commands: [build.md](build.md).

## Version Source

`Directory.Build.props` defines a single `<Version>major.minor.patch</Version>`
for all projects. The .NET SDK derives assembly and file versions from it.
`build-release.ps1` retrieves the effective `Version` through MSBuild rather than using
an independent default for the ZIP. A normal build does not change the version.
The initial value is `1.0.0`, matching previous builds.

`MainWindowViewModel.WindowTitle` uses the `Markirator.App` assembly version
in `major.minor.patch` format, without a fourth component or Git hash.
The main window title is bound to this property; source files or Git
are not required to display the version in a prebuilt release.

## Installing Hooks

After cloning, enable local Git hooks once:

```powershell
git config --local core.hooksPath .githooks
```

If you already use custom hooks, combine them before changing `core.hooksPath`.
The hooks require PowerShell 7 (`pwsh`) or Windows PowerShell; they work for
commits from the terminal and Git clients that run standard Git hooks.

## Automatic Version Changes

| Exact branch | Change on a commit containing changes |
|--------------|---------------------------------------|
| `develop` | Minor version +1, patch → 0: `1.2.3` → `1.3.0` |
| `release` | Major version +1, minor and patch → 0: `1.3.0` → `2.0.0` |
| Any other, including `master`, `archive`, and feature branches | No version change |

The version change is included in **the same commit**, without an additional automatic commit.
Branches are not created or renamed: the rules take effect after your
reorganization. For merge commits on these branches, use
`git merge --no-ff --no-commit <branch>`, then `git commit`.

## Hooks

- `.githooks/pre-commit` runs `scripts/update-version.ps1` only for the exact
  names `develop` and `release`.
- `.githooks/pre-merge-commit` stops automatic merge commits on
  `develop`/`release`, prompting you to finish the prepared merge with `git commit`.
  Git records the automatic merge tree before this hook, so simply
  staging the version file here would not include it in the merge commit.
- `.gitattributes` preserves LF for shell hooks, including on Windows.
  On Linux/macOS, make the hooks executable if necessary:

  ```bash
  chmod +x .githooks/pre-commit .githooks/pre-merge-commit
  ```

The hook checks the Git index and stages only the `Directory.Build.props` change.
Unstaged changes in other files are not included in the commit. If the version
file itself has unstaged changes, including partial staging, the commit is aborted:
user changes are not overwritten.

For a normal commit, the next version is calculated from `HEAD`, not from a version
left in the index by a previous attempt. Therefore, a subsequent
`commit-msg` hook rejection, canceling the message editor, or another commit failure does not
cause a double increment on retry. The prepared version remains staged.
If you abandon the commit entirely, it is up to you whether to keep
that change.

Merges use the highest parent version from `HEAD` and `MERGE_HEAD`.
For example, merging `release` at `2.0.0` back into `develop` produces `2.1.0` rather than
reverting to an older major version. If the version file conflicts during a merge,
resolve it by keeping one parent's version and run a normal `git commit`.
When adding versioning to older history without this file, `1.0.0` is used as the base.

An arbitrary manual version change on `develop`/`release` aborts a normal
commit with guidance: either the parent version or the already prepared next version is expected.
If you intentionally need to change the base version, do so on another
branch; the hook must not silently replace a manually set version.
Components are limited to 65534 for compatibility with .NET AssemblyVersion.

## Automation Limits

- Hooks are local, are not distributed through Git config, and are not installed
  automatically when cloning. Configure `core.hooksPath` in every clone.
- `git commit --no-verify` and Git clients that ignore hooks bypass the automation.
  Commits through the server's web interface do not run local hooks either.
- Fast-forward, checkout, branch creation/renaming, and push do not themselves
  create commits or increment the version. For a release transition through a merge,
  run the following on `release`:

  ```powershell
  git merge --no-ff --no-commit develop
  git commit
  ```

  If you forget `--no-commit`, the hook stops the automatic commit without changing
  files or aborting the merge; simply run `git commit`.
- An empty index without a merge does not become a commit just to change the version.
  Explicit `--allow-empty` does not change the version either. `--amend` with staged changes
  increments it like a normal commit; without staged changes, it does not.
- `git commit --only` and commits listing paths on `develop`/`release`
  are blocked: Git uses a temporary index, and automatically staging the version
  there would leave a staged version rollback in the main index. Instead, stage
  the required files and run a normal `git commit`. `git commit -a` is supported.
- The version does not change in detached HEAD. Rebase/cherry-pick do not guarantee that
  these hooks run; this is not a mechanism for renumbering rewritten history.
- Versions are not reserved centrally: parallel clones may prepare
  identical numbers. These are local commit rules, not a server-side uniqueness
  guarantee. This automation does not add CI checks or release publishing.

## Verification

`GitVersionHookTests` (NUnit) create separate temporary Git repositories, isolate
them from global Git configuration, and test real commits and merges. The working
history and configuration of the main repository are not changed by the tests.
Git and PowerShell are required to run them:

```powershell
dotnet test Markirator.Tests/Markirator.Tests.csproj --filter "FullyQualifiedName~GitVersionHookTests"
```
