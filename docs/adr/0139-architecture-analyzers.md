# 0139. Architecture analyzers

- **Status:** accepted (M75a, 2026-12-16; D67's defaults, under the maintainer's standing go-ahead for the milestones, pending their review)
- **Date:** 2026-12-16
- **Deciders:** maintainer
- **Builds on:** [ADR 0098](0098-no-telemetry-from-the-tools-the-ide-runs.md) (the tools' telemetry opt-outs and their source scan)

## Context

CLAUDE.md states the architecture's rules in prose. Two were checked by source scans in the tests: `ProcessTreeTests` for `Process.Kill(entireProcessTree: true)`, and `ToolTelemetryTests` for files that start a process without the telemetry opt-outs, with a list of the files that may and why. A scan is a regular expression over `src/` that runs with the tests: a line break or an alias gets past it, and it says nothing while the code is written. The other rules weren't checked at all. D67 asked: where the rules hold, how an exception is written, whether the simple bans go through Roslyn's banned-API analyzer, what becomes of the scans, and whether a process start without the opt-outs is a rule.

## Decisions

1. **One analyzer assembly of our own**, `src/Codalus.Analyzers` (`netstandard2.0`, Roslyn `$(RoslynVersion)`, the same as the language host's), with its tests in `tests/Codalus.Analyzers.Tests` (D67 (3)). Roslyn's banned-API analyzer would cover CDL0001 and CDL0008 alone, with a text file of symbols; the others need code anyway, and one place for every rule is simpler to read and to test. No new dependency.
2. **Wired through `Directory.Build.props`.** Every C# project under `src/` (but `src/ThirdParty`, code that isn't ours) and `tests/` references the analyzer project as an analyzer (`OutputItemType="Analyzer"`, `ReferenceOutputAssembly="false"`, without the runtime identifier and AOT properties so one build serves every project), and the build property `CodalusArchitectureScope` (`src` or `tests`) tells the rules where they are. A compiler without the property (an editor that doesn't pass build properties) goes by the file's path. `samples/`, `eng/`, `benchmarks/` and `website/` don't get it; nothing of it ships.
3. **Where each rule holds** (D67 (1)): every rule in `src/`; CDL0001 and CDL0008 in `tests/` too, as a test that hangs a macOS runner or forks the test host breaks CI as much as the product. CDL0005 holds only in assemblies that are `IsAotCompatible` or `PublishAot`.
4. **The rules of M75a**: CDL0001 (`Process.Kill(true)` outside `ProcessTree`), CDL0005 (reflection by name in an AOT assembly), CDL0006 (the OS credential stores outside `SecretStorage`, a secret written to a file), CDL0007 (a model request outside `AiService` and the plugin host's transport), CDL0008 (`fork`, `vfork`, `forkpty` imported), CDL0009 (a process start in a file that applies none of the telemetry opt-outs, D67 (5)). CDL0002 (blocking the UI thread), CDL0003 (`Ui.Post`) and CDL0004 (literal UI text) need to know which thread code runs on and what is UI text: they come in M75b, narrow at first.
5. **Warnings, made errors by the build.** The rules are warnings, so `TreatWarningsAsErrors` fails the build and an editor shows them as the build does; a user's `WarningsNotAsErrors` can see every hit at once.
6. **An exception is a `[SuppressMessage]` with its reason** (D67 (2)), on the method that breaks the rule, not on a `partial` type (that would cover its other files) and never `NoWarn` or an `.editorconfig` severity. The reason stands next to the code a reviewer reads. M75a's checkpoint lists each one.
7. **CDL0009 is per file, as the scan was**: a file that starts a process and applies none of the opt-outs (`ToolTelemetry`, `ProcessLaunchInfo.Host`, `ToolTelemetryOptOut`) reports each start. A finer rule (per start, following the `ProcessStartInfo` to where it's started) would report starts whose opt-out is applied by a helper in another method; the file is the scan's grain, and M59's list moved over as it was. The 43 files of `ToolTelemetryTests`' list in `src/` (the 44th, Mono's, is in `src/ThirdParty`) became 54 `[SuppressMessage]`s on their methods, with the list's reasons.
8. **The scans an analyzer covers go** (D67 (4)): `ProcessTreeTests.The_product_ends_process_trees_through_ProcessTree_Kill` and `ToolTelemetryTests.Every_process_the_product_starts_gets_the_opt_outs_or_says_why_not` with its list. Their behavior tests stay. `LocalizationCatalogTests`' scan stays until CDL0004 (M75b).
9. **Help links** open `CONTRIBUTING.md`'s section of the rule (`#cdl0001`…), which says what it reports, why, and what to do instead; a test checks each rule has its section and its line in the release tracking file.

## Consequences

- A broken rule fails `dotnet build Codalus.slnx`, locally and on CI, with the rule's id, the place and a link to what to do.
- CDL0006's file check knows a secret by its name (`token`, `password`, `apiKey`…), only in the content argument of `File.Write*`/`File.Append*`: a secret under another name, or written through a stream, gets past it.
- CDL0007 knows the two request APIs of today (`LanguageModelService.ChatAsync` and `LanguageModelProvider.ChatAsync`); a new one needs a line in the rule.
- `src/ThirdParty` (Mono's soft debugger client) isn't checked: its process start was on the scan's list, as the user's program.
- The analyzers add to every compilation; their cost is in the build budget M75 proposes (5% of a full build), measured on CI.
