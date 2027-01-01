# D20Tek.Vertically — v1 Release Plan

> Status: Planning. Lists the work that must land before 1.0.
> Scope: Changes to public shape (packages, interfaces, attributes) that would be breaking after 1.0.
> Each required feature gets a design pass before it's built.

---

## Required for v1

### 1. Bundle the generator into the core package

#### Status
Implemented on branch `feature/bundle-generators` (steps 1 to 7), including the Visual Studio check from step 4.

#### Motivation
`D20Tek.Vertically.Generators` ships as its own package (source generator design, section 3.7). That has three
costs:

- **Version skew.** Generated code calls `GeneratedRegistrations` and `GeneratedBehaviorMap`, which are public only
  so generated code can reach them. "Same version as core" is a convention, so nothing stops Generators 1.2 from
  being paired with core 1.0 and emitting calls that don't exist.
- **Every project needs its own reference.** NuGet doesn't pass analyzers through project references, so each
  project that declares slices needs a `PackageReference` to the generator.
- **Two installs for the path the docs show first.** Generated registration is the recommended path, but it's the
  only one that needs a second package.

Section 3.7 kept the packages apart because bundling would switch the analyzer on for every core user, and several
VERT rules (duplicate handlers, unhandled requests, no feature constructor, hand-written `Register` checks) are
warnings that would fail `TreatWarningsAsErrors` builds in projects that never asked for them. Gating both the
generator and the analyzer on an explicit opt-in removes that objection. System.Text.Json, the logging generator,
and CommunityToolkit.Mvvm bundle their generators for the same reasons, and their diagnostics fire only on code
that uses their attributes.

#### Decision
- Ship the generator and analyzer assembly inside `D20Tek.Vertically` under `analyzers/dotnet/cs`.
- **Opt-in gate:** the generator emits nothing, and the analyzer reports nothing, unless the compilation opts in.
  A compilation opts in when it has any of:
  - a method with `[RegisterSlices]`;
  - a method with `[RegisterBehavior]`;
  - a `partial` feature that doesn't declare `Register`. Such a type is already an explicit request for a
    generated `Register`, and today it doesn't compile without the generator, so counting it can't change a
    project that builds now.
- **VERT010 is exempt from the gate.** It suggests a generated alternative to reflection-based registration, so it
  only makes sense in projects that haven't opted in. It stays an Info diagnostic, which never fails a build.
- Stop publishing `D20Tek.Vertically.Generators`. It is already deprecated on NuGet, marked before anyone used it,
  so it needs no forwarding release or migration path.

#### Design notes
- **Generator gate.** No combined gate is needed: each output already exists only for its own signal. A
  `[RegisterSlices]` method writes its method, a `[RegisterBehavior]` method writes its map, and a partial feature
  with no `Register` writes that `Register`. The slice types are combined into the `[RegisterSlices]` output only,
  and with no such method the driver never asks for them, so a project that hasn't opted in runs the syntax filters
  and does no semantic work. Step 1 locks this in with tests instead of adding a boolean gate.
- **Analyzer gate.** The signals can be on any type, so they aren't known until compilation end. `ProjectSlices`
  sets an opted-in flag when it sees a `[RegisterSlices]` or `[RegisterBehavior]` attribute (even on a misdeclared
  method) or a partial feature that leaves `Register` to the generator (even one a non-partial container blocks).
  Its compilation-end action reports nothing unless the flag is set. Diagnostics whose own cause is a signal
  (VERT007, VERT008, VERT012) stay immediate, because a signal is present by definition. VERT004 and VERT005 can
  fire without a signal, so they're held until compilation end and now carry the `CompilationEnd` tag. VERT010
  isn't gated. The analyzer already did all of this work; the gate only drops reports, so there's no extra cost
  to measure.
- **IDE effect.** Visual Studio shows compilation-end diagnostics on build, or live only with full solution
  analysis on. VERT004 (no feature constructor) and VERT005 (nested type never registered) used to appear while
  typing and now appear on build. VERT007, 008 and 012 are unchanged.
- **Packing.** Core is multi-targeted; the analyzer is `netstandard2.0`. Reference the generator project from
  core with `ReferenceOutputAssembly="false"` and pack its DLL once into `analyzers/dotnet/cs`, not per target
  framework. Keep the `Microsoft.CodeAnalysis.CSharp` 4.12.0 pin. Any SDK that builds `net9.0` can load it.
- **Transitive flow.** Package analyzers flow through project references, so every project above one that
  references core also runs the generator. The gate keeps those projects silent unless they opt in themselves.
- **Packaging checks to repeat** (source generator design, step 5): pack, install from a local feed into a new
  project on the .NET 9 and .NET 10 SDKs, and confirm:
  - with no opt-in signal: no generated file and no VERT diagnostic except VERT010 on reflection-based calls;
  - with each of the three opt-in signals on its own: generated output and the full rule set.
  Check Visual Studio too.
- **Generator project.** `src/D20Tek.Vertically.Generators` stays as the analyzer's source project, but it is no
  longer packed: set `IsPackable` to false and drop its package metadata and package README. The release workflow
  then produces only `D20Tek.Vertically`, with no workflow change, since its `D20Tek.*.nupkg` glob matches one
  package.

#### Open questions
- **Opt-out.** Should an MSBuild property (for example `<VerticallyGenerators>false</VerticallyGenerators>`) turn
  the analyzer off even in projects that opt in? Probably not needed at first; `.editorconfig` severity settings
  already cover single rules.

#### Implementation steps
1. Add the opt-in gate to the generator, with output, caching and parity tests for each opt-in signal and for a
   compilation with none.
   **Result:** the generator was already gated by construction (see Design notes), so the only source change is
   its class comment. `GeneratorOptInTests` checks that a project with slices, a behavior, a partial handler, a
   partial feature with its own `Register` and reflection-based registration gets no files, and that each signal
   added alone yields only its own file. Two caching tests check that a project without a signal describes nothing
   on an edit, and that adding a `[RegisterSlices]` method turns output on. Parity tests were unaffected: their
   inputs all opt in. 372 tests pass; the generator assembly is at 100% line and branch coverage.
2. Add the gate to the analyzer by buffering diagnostics until compilation end. Give each rule a negative test (no
   opt-in signal, no diagnostic) and keep its positive test. Give VERT010 a test that it still fires without one.
   **Result:** as described under Analyzer gate. Only VERT001, 004, 005 and 006 can fire without a signal, so
   `AnalyzerOptInTests` checks one project that breaks all four: it reports nothing when not opted in, only VERT010
   for its reflection-based calls, and all four rules with each of five signals added alone ([RegisterSlices],
   [RegisterBehavior], a partial feature, a partial feature in a non-partial container, a misdeclared
   [RegisterSlices] method). The other rules need a signal to fire at all. `GeneratorHarness.AnalyzeAsync` now adds
   a neutral partial feature (`Sources.OptInSignal`) unless told not to, so the existing tests that expect no
   diagnostic still test their rule and not the gate. 379 tests pass; the touched analyzer files are at 100% line
   and branch coverage.
3. Pack the generator into the core package, and stop packing the generator project.
   **Result:** core has a `ProjectReference` to the generator with `ReferenceOutputAssembly="false"` and
   `PrivateAssets="all"`, which only orders the build, and packs the generator's
   `bin/$(Configuration)/netstandard2.0` DLL to `analyzers/dotnet/cs` once. The path is fixed rather than asked of
   the generator project; it matches the SDK default, and packing with `--no-build` (as the release workflow does)
   needs the build first either way. The generator project is `IsPackable=false` with its package metadata and
   README removed. A Release build and solution pack at `-p:Version=1.0.0-step3` produced only
   `D20Tek.Vertically` (and its `.snupkg`): `lib/net9.0`, `lib/net10.0`, one
   `analyzers/dotnet/cs/D20Tek.Vertically.Generators.dll` with the same version as core, and the same three
   dependencies as before. The release workflow needs no change. The pack still warns that the three web samples
   can't be packed, as it did before this step.
4. Repeat the packaging checks above.
   **Result:** core packed at `1.0.0-step4` to a local feed and installed into eight new console projects, one per
   scenario on SDK 9.0.317 (`net9.0`) and SDK 10.0.400 (`net10.0`), each pinned with `global.json`, with
   warnings as errors and generated files emitted. Every project shares a VERT006 probe (an unhandled query, Info)
   and a VERT005 probe (a hand-written `Register` that leaves out its validator, Warning). Same results on both SDKs:

   | Scenario | Generated files | VERT diagnostics | Run |
   |---|---|---|---|
   | No opt-in (`RegisterFromAssembly`, `Add(typeof(Audit<,>))`) | none | VERT010 ×2 | audit and handler ran |
   | `[RegisterSlices]` method | `AddSmokeSlices.g.cs` | VERT005, VERT006 | handler ran |
   | `[RegisterBehavior]` method | `AddAudit.g.cs` | VERT005, VERT006 | audit and handler ran |
   | Partial feature without `Register` | `PingFeature.Register.g.cs` | VERT005, VERT006 | handler ran |

   The project with no opt-in built cleanly with every warning an error, and with no `WarningsNotAsErrors`. The
   opted-in projects let VERT005 through as a warning; a rebuild of one with that exception removed failed on
   VERT005, so the probe is real. The forwarding-package check was dropped from the plan. Visual Studio was
   checked by hand afterwards and behaved as expected.
5. Update the samples and tests that reference the generator as an analyzer project.
   **Result:** the references stay. Inside the repo the samples and tests reference core as a project, and a
   project reference doesn't pass analyzers on, so `AotCli`, `IssueTracker.Application` and the generator tests
   still reference the generator project with `OutputItemType="Analyzer"`. Their comments now say the package
   brings the generator with it, and the sample comments and the IssueTracker README call it the source generator
   in `D20Tek.Vertically` instead of naming the old package. The hosts that scan (Api, Web, Cli) don't run the
   analyzer here; from the package they would get VERT010 at Info. No code changed. 379 tests pass and the build has
   no warnings.
6. Update `README.md`, `docs/source-generation.md`, `docs/getting-started-detailed.md`, the core package
   description and `CHANGELOG.md`. Remove the instructions to install the generator package.
   **Result:** `docs/source-generation.md` replaces Installation with "Turning It On": the three opt-in signals,
   that a project without one gets no code and only VERT010, that the analyzers reach referencing projects but
   stay quiet there, and the analyzer `ProjectReference` needed when core is referenced from source. Its
   diagnostics section says only VERT010 ignores the gate, drops VERT004's "with or without the generator
   methods", and lists VERT004 and VERT005 among the build-time rules. The `void` return explanation no longer
   relies on a missing package. The README, introduction, getting-started guide and API reference no longer name
   `D20Tek.Vertically.Generators`; the README's install section says the generator is included. The core package
   description mentions the built-in, opt-in generator and analyzer, and its tags gain `source-generator` and
   `aot`. `CHANGELOG.md` has an `[Unreleased]` entry: the generator moved into core, the old package is
   deprecated, generation and diagnostics are opt-in, and VERT004 and VERT005 now report at compilation end.
   The step also covered `api-reference.md`, `api-reference-core.md`, `api-reference-registration.md` and
   `introduction.md`, which the plan didn't list. 379 tests pass and the build has no warnings.
7. Update `CLAUDE.md`, and add a note to the source generator design (section 3.7 and the decision log) that this
   plan supersedes it.
   **Result:** `CLAUDE.md` describes the generator as bundled into core and opt-in, how the generator and analyzer
   gates work, why repo projects still reference the generator project, and the `optIn` default in
   `GeneratorHarness.AnalyzeAsync`. The source generator design marks section 3.7, its status line and the
   decision log row as superseded by this item. Docs only; the build and tests are unchanged from step 6.

#### Source references
- Separate-package decision: `.plans/source-generator-design.md`, section 3.7
- Generator pipeline: `src/D20Tek.Vertically.Generators/VerticallyGenerator.cs`
- Analyzer entry point: `src/D20Tek.Vertically.Generators/SliceAnalyzer.cs`
- Always-on rules: `src/D20Tek.Vertically.Generators/Analysis/ProjectSlices.cs`,
  `HandWrittenRegisterAnalysis.cs`, `ReflectionRegistrationAnalysis.cs`
- Packing: `src/D20Tek.Vertically/D20Tek.Vertically.csproj`,
  `src/D20Tek.Vertically.Generators/D20Tek.Vertically.Generators.csproj`, `.github/workflows/nuget-release.yml`
