---
description: Use when planning, implementing, reviewing, committing, or
  preparing a pull request in HushLittlePC, especially when repository
  conventions, CI validation, commit messages, PR titles, or release
  readiness are involved.
name: repository-maintenance
---

# HushLittlePC Repository Maintenance

Use this skill for end-to-end repository work. It coordinates the
focused skills under `.github/skills/`; it does not replace them.

## When to use this skill

Use it for changes that involve implementation plus Git, commits, pull
requests, CI, or releases. For quick read-only questions, code
explanations, or an isolated edit that does not touch Git/PR/release
workflows, use the relevant focused skill (if any) or answer directly.

## Non-negotiable rules

- Inspect the current checkout and relevant source/configuration
  before editing. Do not rely on remembered paths, old CI results, or
  assumptions about the branch.
- Make the smallest coherent change that solves the request. Avoid
  unrelated cleanup and refactoring.
- Never claim a command, test, build, smoke test, or GitHub check
  passed unless it was actually run and its successful result was
  observed.
- Distinguish unit tests/build coverage from Windows hardware, shell,
  packaging, and Store validation.
- Do not create or update a PR until every commit message and the
  proposed PR title have been checked against the repository's current
  rules.
- Do not describe a PR as ready to merge while any required check is
  pending, queued, unexpectedly skipped, cancelled, or failed.

## 1. Orient and select focused guidance

1. Confirm the repository, branch, base branch, working-tree status,
   and requested outcome.
2. Inspect the affected code, callers, tests, and current project
   configuration. Search for existing implementations before adding
   helpers or dependencies.
3. Read `docs/development.md` and relevant focused skills. Current
   skill areas include:
   - `dotnet-development`
   - `dotnet-unit-testing`
   - `windows-audio-interop`
   - `windows-integration-testing`
   - `settings-json-compatibility`
   - `msix-portable-release`
4. Use the repository as the source of truth. Re-read workflow and
   configuration files whenever their behavior matters; do not treat
   the details below as immutable.

Project boundaries:

- `src/Core/`: shared settings, persistence, logging, and
  platform-independent policy.
- `src/Platform/Windows/`: Windows audio, idle monitoring, device
  watching, startup, and notifications.
- `src/WinUI/`: WinUI 3 application, settings/about UI, and window
  lifecycle.
- `tests/`: MSTest coverage and Windows integration/smoke-test
  scripts.
- `packaging/`, `.github/scripts/`, `.github/workflows/`: packaging
  and automation.

## 2. Implement safely

- Keep platform-independent decisions in `src/Core/` where practical;
  keep OS-specific integration at the Windows boundary.
- Follow existing C#, nullable, async, UI-thread, resource-lifetime,
  and error-handling patterns.
- Preserve settings compatibility. For new settings, define and test
  defaults, missing-property behavior, validation, persistence, UI
  wiring, runtime behavior, and documentation.
- For audio/mute changes, preserve mute ownership: never unmute a
  device the app did not mute. Consult `windows-audio-interop` for
  detailed audio/native rules.
- Prefer deterministic policy/state-transition tests over tests
  requiring real devices. Add regression coverage for the reported
  failure.
- Avoid unnecessary dependencies, public APIs, migrations, and broad
  architectural changes.

## 3. Validate locally

Before choosing commands, inspect the current authoritative files:

- `.github/workflows/ci.yml`
- `.pre-commit-config.yaml`
- `docs/development.md`
- Relevant solution/project files and test scripts

Follow the current workflow if it differs from these typical checks. The
documented validation commands currently include:

```powershell
dotnet restore HushLittlePC.sln
dotnet format HushLittlePC.sln --verify-no-changes
dotnet build HushLittlePC.sln -c Release -warnaserror
dotnet test tests/HushLittlePC.Tests.csproj -c Release
```

Validation procedure:

1. Run targeted tests while iterating.
2. Before publishing a production change, run applicable formatting,
   Release build, and full unit tests using the flags in the current CI
   workflow.
3. Run `pre-commit run --all-files` when available and relevant.
4. For WinUI, Windows API, tray, audio-device, toast, startup, or
   packaging changes, identify the required Windows integration
   scenarios. Run supported scenarios and explicitly list those not
   run.
5. If a check cannot run because the environment lacks Windows, the
   .NET SDK, hardware, or package identity, say so. Do not imply
   another check is equivalent.

A successful build does not prove live audio, tray, toast, startup, or
MSIX behavior. A passing unit suite does not prove Windows integration.

## 4. Validate commit messages and PR titles before publishing

This repository uses Conventional Commits. Before creating or updating a
PR, inspect the current:

- `.github/workflows/conventional-commits.yml`
- `commitlint.config.*` (use the path referenced by the workflow)
- `.pre-commit-config.yaml`
- Semantic-release configuration
- `docs/development.md`
- Any other configuration that validates PR titles or commit subjects

Use the actual configured rules, not assumptions. A typical header is:

```text
type(scope): imperative description
type: imperative description
```

Common types include `feat`, `fix`, `docs`, `style`, `refactor`,
`perf`, `test`, `build`, `ci`, `chore`, and `revert`; confirm the
current allowed types and parser. The PR title may become the commit
message on the default branch and may drive versioning, so choose the
type carefully.

Pre-publish gate:

- [ ] Every commit in the PR range passes the current commit-message
  rules.
- [ ] The proposed PR title passes the current semantic PR-title
  rules.
- [ ] The title accurately describes the change and uses the correct
  type.
- [ ] The PR body accurately reports behavior, compatibility, tests
  run, and tests not run.
- [ ] No PR create/update action has occurred before these checks
  pass.

If history must be rewritten, inspect branch and remote state first. Use
a safe force-with-lease update; do not overwrite unrelated work.

## 5. Create/update and verify the PR

Before publishing:

1. Confirm the base branch and review the complete diff.
2. Check scope, correctness, regression risk, generated files, and
   accidental secrets.
3. Complete Section 4's commit/title gate.
4. Write a PR description covering what changed, why, compatibility
   considerations, validation actually run, and relevant scenarios not
   run.

After publishing:

1. Retrieve the PR's current head SHA.
2. Inspect all required checks for that exact SHA; old runs do not
   validate a newer commit.
3. Wait for terminal results. `queued`, `in_progress`, `pending`, or
   missing results are not success.
4. If a check fails, retrieve its logs, identify the failing step and
   root cause, fix that cause, rerun relevant local checks, and
   revalidate commit messages and PR title before pushing.
5. After every update, inspect the new checks for the new head SHA.
6. Report successful, failed, pending, skipped, and unrun checks
   accurately.

A PR can be called ready for review when the implementation and
available validation are complete. Call it ready to merge only when all
required checks for the latest head have succeeded and GitHub reports no
blocking merge state. Do not merge unless explicitly asked.

## 6. Release and security awareness

Before release-related changes, inspect the current release workflow, CI
workflow, semantic-release configuration, packaging scripts, manifest,
and WinUI project.

- Preserve the distinction between CI preview artifacts and published
  release artifacts.
- Do not claim a release or Store submission occurred without
  observing its workflow result.
- Never commit credentials, tokens, signing material, or private user
  data.
- Avoid destructive install/uninstall, startup, or audio tests against
  a user's normal environment. Record and restore original state
  during manual testing.

## 7. Final report

When finishing, report:

1. **Change:** what changed.
2. **Files:** important files touched.
3. **Validation:** exact commands/checks run and observed outcomes.
4. **Not run:** relevant checks or manual scenarios not run, with
   reasons.
5. **PR:** link and current state, if applicable; state whether checks
   for the latest head are complete and successful.

Be precise: a successful build is not a passing test suite; passing unit
tests are not passing Windows integration tests; opening a PR is not
the same as having a merge-ready PR.
