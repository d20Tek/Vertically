# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

D20Tek.Vertically is a NuGet library for vertical-slice architecture in .NET: typed command and query handlers that return `Result<T>` (from D20Tek.Functional), a pipeline of behaviors applied as DI decorators, validators, and self-registering `IFeature` slices. There is no mediator or dispatcher. Hosts inject `ICommandHandler<TCommand, TResult>` / `IQueryHandler<TQuery, TResult>` directly. The library targets `net9.0;net10.0` and is marked `IsAotCompatible`. Samples and tests target `net10.0`.

## Commands

The solution file is `d20tek-vertically.slnx`. `global.json` sets the test runner to **Microsoft.Testing.Platform** (MSTest runner), so VSTest-style `dotnet test` arguments don't work.

```shell
dotnet build                                   # whole solution (library, tests, samples)
dotnet test                                    # all tests
dotnet test --project tests/D20Tek.Vertically.Tests --filter "FullyQualifiedName~DecoratorOrderingTests"

# Coverage: use the MTP syntax. `--collect "Code Coverage;Format=cobertura"` is rejected by this runner.
dotnet test --project tests/D20Tek.Vertically.Tests --coverage --coverage-output-format cobertura --results-directory <scratch dir>

# Native AOT publish check for the AOT sample. On Windows it needs the C++ desktop workload, and the
# ILCompiler link step needs vswhere.exe on PATH (C:\Program Files (x86)\Microsoft Visual Studio\Installer).
# The SDK supplies ILCompiler; don't pin it, because a pin older than the SDK's runtime pack fails to publish.
dotnet publish samples/AotCli/AotCli.csproj -c Release -r win-x64
```

`Directory.Build.props` sets `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, nullable, and `GenerateDocumentationFile`, so style violations and missing XML docs on public members break the build. Package versions are centrally managed in `Directory.Packages.props`, so `<PackageReference>` elements carry no `Version`. The library has `GeneratePackageOnBuild=true`. Releases are published by pushing a `vX.Y.Z` tag (`.github/workflows/nuget-release.yml`). Record changes in `CHANGELOG.md` (Keep a Changelog format).

## Architecture

All library code is in `src/D20Tek.Vertically`. Tests in `tests/D20Tek.Vertically.Tests` mirror its folders, with shared test doubles in `Fakes/`. `InternalsVisibleTo` exposes internals to the tests.

**Registration is two-phase.** `services.AddVertically(v => ...)` (`Registration/ServiceCollectionExtensions.cs`) creates an internal `VerticallyBuilder`, runs the configure callback to collect *intent*, then calls `Build()` to materialize it:
- `v.Handlers` (`HandlerRegistrationBuilder`) records `HandlerRegistration`s and validator registrations. Only one handler is allowed per service type. Re-registering the same (service, impl) pair is a no-op, so feature registration and an assembly scan can overlap safely. `RegisterFromAssembly` runs every `IFeature` first, then loosely scans the remaining types, skipping types nested inside features. Registrations are tagged with a `RegistrationSource` (Manual / Feature / Scan / Generated). Each feature type runs `Register` once per builder, and the scan and generated methods skip `[ExcludeFromRegistration]` types.
- `v.Behaviors` / `v.ForCommand<T>()` / `v.ForQuery<T>()` record global and per-handler behavior placements in `BehaviorRegistry`. Ordering: global behaviors wrap in registration order, outermost first. Per-handler behaviors are innermost by default unless placed `Outermost` or `Before(anchor)`. A global behavior that doesn't fit a request/result pair is skipped. A per-handler behavior that doesn't fit throws.
- `Build()` registers validators with `TryAddEnumerable`, so a request can have several validators. It then calls `HandlerDecoratorComposer`, which asks each registration's typed `HandlerComposer` (`CommandHandlerComposer<THandler,TCommand,TResult>` / `QueryHandlerComposer<...>`) to register the handler. With no behaviors, the interface maps straight to the impl. Otherwise it is registered as a scoped factory that builds `CommandHandlerBehaviorDecorator` / `QueryHandlerBehaviorDecorator` around the concrete handler.

**Lifetimes:** handlers and validators are Scoped. Behaviors are Singleton unless they implement the `IScopedBehavior` marker (needed when a behavior resolves scoped services, like `ValidationBehavior` does).

**AOT/trimming is a core design constraint.** Composition uses closed generics carried by `HandlerComposer` and `BehaviorDescriptor.Bind<TRequest,TResult>()` instead of `MakeGenericType` or reflection. There are four descriptor kinds: `BuiltInBehaviorDescriptor`, `TypedBehaviorDescriptor` (closed types via `Add<TBehavior>()`), `OpenGenericBehaviorDescriptor` (`Add(typeof(X<,>))`), and `GeneratedBehaviorDescriptor` (generated `[RegisterBehavior]` maps, keyed by request and result, merged per open generic identity; an unmapped request throws at build, and `Add(Type)` or a built-in with the same identity replaces it). The reflection-based APIs (`RegisterFromAssembly(ies)`, single-type-arg `AddCommandHandler<THandler>()` / `AddQueryHandler<THandler>()`, `Add(Type)`) are annotated `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`. AOT-safe alternatives are the three-type-arg handler overloads, `AddFeature<TFeature>()`, `Add<TBehavior>()`, and the generated `[RegisterSlices]` and `[RegisterBehavior]` methods. New public APIs must keep this split and carry correct trim annotations. `samples/AotCli` must publish with no trim or AOT warnings. The `aot` job in `.github/workflows/ci-build.yml` publishes and runs it on Linux, and publishes `IssueTracker.WebAot` trimmed, failing only on warnings that mention D20Tek.Vertically (that host's Blazor and EF Core warnings are expected).

**Other areas:**
- `Behaviors/`: built-in `LoggingBehavior`, `TimingBehavior`, `ValidationBehavior` (runs `IValidator<T>` / `IAsyncValidator<T>` and short-circuits with a validation failure `Result`), and `ExceptionToResultBehavior`.
- `Queries/Pagination/`: offset and cursor paged requests, sorted/filtered variants with a `FilterNode` tree (`FilterExpression` / `FilterGroup`), result types `PageOf` / `CursorPageOf`, and matching validators.
- `Registration/VerticallyDiagnostics.cs`: registration diagnostics exposed through `IVerticallyBuilder.HandlerRegistrations` / `ValidatorRegistrations`.

**Source generator** (`src/D20Tek.Vertically.Generators`, designed in `.plans/source-generator-design.md`, user docs in `docs/source-generation.md`): a `netstandard2.0` incremental generator that implements user-declared `[RegisterSlices]` partial methods with typed calls through `GeneratedRegistrations.Run`, and writes `Register` for `partial` features that don't declare one (the IssueTracker features and `AotCli`'s `CountWords` use this; `CreateIssue` and `PrintMessage` keep hand-written ones). It also implements `[RegisterBehavior]` methods with `GeneratedRegistrations.AddBehavior` and a map that closes the open generic behavior over every handler contract in the project, emitting `Skip` where the behavior's constraints exclude a request (`BehaviorMethodDiscovery.Satisfies`); that pipeline combines with the compilation, so it reruns per edit but stays cached by its equatable model. `AddIssueTrackerApplicationTyped` and `AotCli` register through generated `[RegisterSlices]` methods, and `AotCli` adds its `AuditBehavior<,>` through a generated `[RegisterBehavior]` method. It must register exactly what `RegisterFromAssembly` would (design section 6), using `VerticallySymbols` to mirror `HandlerTypeInspector`. Models hold only strings, flags, and `EquatableArray<T>`, never Roslyn symbols, so the pipeline caches. `SliceAnalyzer` (in the same assembly, helpers in `Analysis/`) reports the VERT diagnostics from design section 8. It reuses the `Discovery/` rules (`ReferenceProblem`, `GetShapeProblem`, `GetRegisterStatus`, `GetNestedSlices`), so every type the generator skips gets a diagnostic. It runs on the compilation that already includes generator output and recognizes that output by its `[GeneratedCode("D20Tek.Vertically.Generators", ...)]` attribute. New IDs go in `AnalyzerReleases.Unshipped.md`. It ships as its own package, `D20Tek.Vertically.Generators` (analyzer DLL only, development dependency, package README in the project folder), packed by the same release workflow as core. `Microsoft.CodeAnalysis.CSharp` is pinned to 4.12.0 on purpose; don't raise it. In `tests/D20Tek.Vertically.Generators.Tests`, output tests compare against checked-in `Snapshots/*.g.cs`: a missing snapshot is written and the test fails for review, and setting `VERTICALLY_UPDATE_SNAPSHOTS=1` rewrites them all. `SliceAnalyzerTests` and `BehaviorAnalyzerTests` use `GeneratorHarness.AnalyzeAsync`, which runs the generator and then the analyzer the way a build does. The `Parity/` folder is compiled with the generator as a real analyzer, and its slices are compared against a scan of the test assembly, so keep that assembly free of other slice types.

**Samples:** `samples/IssueTracker` is the end-to-end demo. A single Application layer (features under `Features/`) plus Persistence (EF Core + SQLite) is consumed by four hosts: Api (Minimal API, problem details), Web (Blazor Server), WebAot (same as Web, but registers through the generated `[RegisterSlices]` method instead of scanning; only partially trimmable because of EF Core), and Cli (System.CommandLine). Each host translates `Result<T>` into its own idiom and chooses its own behavior policy. Web and WebAot are near-duplicates, so changes to one usually apply to the other.

User-facing docs are `README.md` and `docs/` (getting-started, per-area API reference, and `source-generation.md`). Update them when the public API changes. Design proposals live in `.plans/`.
