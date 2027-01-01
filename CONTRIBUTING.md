# Contributing

## Prerequisites

- .NET SDK 10 or newer, to build the repo and run its tests. The plugin packages target `netstandard2.0` (some also `net48`); only the `Ohirok.Reporting.Combine` tool needs the .NET 10 runtime.
- PowerShell 7 (`pwsh`) for the scripts under `scripts/`.

## Everyday commands

| Command | What it does |
| --- | --- |
| `dotnet build Ohirok.Reqnroll.slnx -c Release` | Builds every package, test project and example. |
| `./scripts/run-tests.ps1` | The test gate CI runs: every project under `tests/`, each on its own test host. |
| `./scripts/run-tests.ps1 -Filter 'Retry*'` | Only the matching projects. |
| `./scripts/test-packages.ps1` | Packs every `src/` project and runs the packaging smoke tests against the packages. |
| `./scripts/sync-upstream.ps1 -Ref v3.3.5 -ShowDiff` | Shows what changed upstream in the Reqnroll generator files the SDK shadow-copies. |
| `./examples/ReportShowcase/showcase.ps1` | Runs the showcase test projects over simulated builds and renders every report into `examples/ReportShowcase/output/`. |

## What runs on GitHub

- A draft pull request runs nothing: check it locally with the commands above.
- A pull request that is ready for review runs the build, the test gate and the packaging smoke tests, and markdownlint when a document changed.
- The oldest supported versions of the test frameworks run weekly, and when the **CI** workflow is started by hand. Locally: `dotnet build Ohirok.Reqnroll.slnx -c Release -p:OhirokNUnitVersion=4.4.0 -p:OhirokNUnitAdapterVersion=5.2.0`, then `./scripts/run-tests.ps1 -Filter '*NUnit*'`; the other versions are in `ci.yml`. The same job builds and tests with the newest releases of the packages' dependencies.
- A merge to `main` runs no tests: publishing repeats them all.

## Dependencies of the packages

The version of a dependency in a package is the lowest that its users can have: a project that references an older one gets NU1605. So `src` is built with the minimums in `Directory.Packages.props`. A minimum is the oldest version that

- the code compiles and works with,
- brings no package with a known vulnerability, also not through its own dependencies,
- works after an update: the assembly built with it runs with the newest release.

The newest version is where the work starts, and the minimum follows from the API that the code uses. There is one way through the code, without a second one for older versions: when a newer API makes the code clearly simpler or gives users something they notice, the minimum goes up, and those who stay on an older version keep the previous package. Without such a gain it stays. Never add an upper limit such as `[3.0,4.0)`: it keeps users from a new major version that works.

Before a release with new features, read what the newer versions of the dependencies brought.

The databases other than SQLite have no tests here, as they need a server.

## Report assets

The report's `report.js`, `report.css` and themes live readable in `src/Reporting/Ohirok.Reporting.Core/Rendering/Assets/`; edit those. Release builds (and so the packages) embed minified copies made by `build/AssetMinifier` (NUglify, local names shortened) under the same resource names; Debug builds embed the readable files. `-p:OhirokMinifyAssets=false` turns minification off in Release too. The icons in `report.js` are a Lucide subset written by `build/lucide-icons.js` (usage in its header); bundled fonts live in `Rendering/Assets/Fonts/` with their licenses.

## Code rules

The compiler, the code style rules and SonarAnalyzer check `src`, `tests`, `examples` and `build`, and a warning fails the build. Which rules are on is chosen in `.editorconfig`; a rule that is off has its reason there. `dotnet format style Ohirok.Reqnroll.slnx --severity warn` fixes most of the style. The projects of `PackagingSmokeTests` are not checked: they stand for the projects of a user.

## How the tests are organised

**Runner parity.** Behaviour a test framework can influence (generated test methods, retries, hooks, attachments)
is tested on NUnit, MSTest, xUnit v3 and TUnit from one set of scenarios. For example `tests/RetryTests/Features/`
holds the Retry scenarios, and each `Retry<Runner>Tests` project only declares its test-framework packages and
links those files through `RetryTests.Runner.props`. Add a scenario once and it runs on every runner. Pure logic
that no runner can affect (history storage, report combining) is tested on NUnit only.

**Expected failures.** A scenario whose correct outcome is a failed step is written with a step hashtag
(`#xfail:SomeException`) inside a normal project, so it is green exactly when it fails the expected way.

**Negative projects.** Some failures cannot be expressed that way, for example a scenario that tests XFail itself,
or one that must fail after its last step (retry exhaustion, soft-assert flush). Those scenarios live in a
`*.Negative` project, where every test must fail. Next to the project (or in its parent folder, shared by the
runner twins) an `expected-failures.json` records why each scenario must fail:

```json
[
  { "scenario": "FAIL_Max_Attempts", "error": "Always fails", "attempts": "3", "log": "Test failed after 3 attempts" }
]
```

`scenario` is a name prefix (punctuation and case are ignored), `error` a regex for the failing step's
exception, `attempts` the number of test-case attempts (`"3"` or a range `"1-4"`), and `log` / `noLog` regexes over
the text the scenario wrote. `run-tests.ps1` checks them against the Cucumber messages Reqnroll writes, so the
check is the same on every runner. A negative scenario that passes, or fails for a different reason, fails the
gate.

**Expected tests.** When a positive project's correctness is in which tests it generates (Variants does), an
`expected-tests.json` next to it (or in its parent folder) lists, per scenario name prefix, the tag set of each test:

```json
[
  { "scenario": "One test per browser", "tags": [ [ "@Browser:Chrome" ], [ "@Browser:Firefox" ] ] }
]
```

`run-tests.ps1` checks it against the Cucumber messages: every pickle ran once, there are as many pickles as tests
(no two tests share a pickle), every pickle matches a rule, and each rule's tag sets are exactly the listed ones.

**Compatibility tests.** `tests/CompatibilityTests/` runs the plugins next to popular plugins that are not built on the
SDK, from their real packages: ReportPortal.Reqnroll (its binding invoker must stay the base of the chain) and
Reqnroll.ExternalData (its data rows multiplied by Variants). They back the compatibility table in the SDK README.

**Packaging smoke tests.** `tests/PackagingSmokeTests/` consumes the packages only through `PackageReference`, the
way a user does. Building any of those projects packs a fresh local feed when `src/` changed. Close Visual Studio
(or unload those projects) while running `test-packages.ps1`, because a design-time build regenerates their
code-behind in the background.

## Releasing

Packages are published by the **Publish to NuGet** workflow (Actions → Run workflow), through NuGet Trusted Publishing.

- **What.** `scope` is a dropdown: `all`, `SDK only`, `all except SDK` (the SDK stays at its published version unless a picked package needs it changed), `all except SoftAssert`, `SoftAssert only` (the SoftAssert package builds on Catchy, so it can follow Catchy and take the release number the other packages already have), or `listed`, which takes the `packages` field: a comma-separated list of groups (the folders under `src/`: `PluginChains.Sdk`, `Retry`, `XFail`, `SoftAssert`, `Parallel`, `StepHashtags`, `SharedContexts`, `Secrets`, `Variants`, `AutoTags`, `Ignore`, `OpenTelemetry`, `PersistentCleanup`, `Reporting`) and package ids. An in-repo package a picked one depends on stays at its published version when its code has not changed since then (compared with the commit NuGet.org records in it; documentation and central versions of packages it does not use do not count): the picked packages are built against that version and depend on it. One that changed, or was never published, is published with them. Every published package therefore depends only on versions that exist.
- **Version.** All packages share one release number, read from NuGet.org only (no tags, no tools): leave `version` empty for the next one, the highest version of any package + 1. Packages left out of a release keep their last version; nothing is republished without a reason.
- **Adding to a release.** Give an existing number to publish the picked packages that do not have it yet, for example a new package for the current release. Packages that already have it are skipped, and the run stops if their code differs from the commit that version was built from (NuGet.org records it in each package), because the new packages would then depend on what is not published. A number below the current release is refused.
- **A failed run.** Nothing is pushed before the build, the test gate and the packaging smoke tests pass, so such a failure takes no number. If pushing itself fails half-way, run again with that version and the same packages: the rest are pushed, the ones already there are skipped.
- Every run builds and tests the whole repository and runs the packaging smoke tests against all packages of that commit, whatever it publishes.
- **GitHub Release.** After publishing, the run creates the GitHub Release `vX.Y.Z` with the packages it pushed and the changes since the previous release, or appends the packages to it when they join an existing release. It is a page for people; nothing reads it or its tag back. Creating a release by hand does not publish anything.

## Issues

An issue starts from a form: a bug report or a feature request. The form is all that is needed from outside; the rest is set by the owner.

| Field | Rule |
| --- | --- |
| Title | What will be true when it is done, or what is wrong. |
| Type | Always: `Bug`, `Feature` or `Task`. |
| Priority | Always one label: `priority: high`, `medium` or `low`. `critical` is for a published package that is broken. |
| Area | Always one label: `area: sdk`, `area: plugins`, `area: report`, `area: build`, `area: docs`. |
| `decision` | A label on what waits for an answer of the owner. It goes away with the answer. |
| Milestone | The release it is planned for. None means: not planned. |
| Parent, blocked by | The relations of GitHub, and not only a number in the text. |
| Assignee | Set when the work starts. |
| Text | Why, then what is to be done as a list, then what is left open. |
| Closing | By `Closes #N` in the pull request. "Not planned" has its reason in a comment. |

Dates and estimates stay empty.

## Pull requests

- Keep each package's README in sync with its behaviour; the README is also the package page on nuget.org.
- Run the checklist in the pull request template.
