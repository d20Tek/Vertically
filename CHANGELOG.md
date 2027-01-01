# Changelog

All notable changes to D20Tek.Vertically are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.10.2]

### Changed

- The source generator and analyzer now ship inside the `D20Tek.Vertically` package, so generated
  registration needs no second package and can't drift out of step with core. The
  `D20Tek.Vertically.Generators` package is deprecated; remove its reference when you upgrade. See
  [Source Generation](docs/source-generation.md#turning-it-on).
- Generated registration and its diagnostics are opt-in per project. A project gets generated code and
  `VERT` diagnostics only if it has a `[RegisterSlices]` method, a `[RegisterBehavior]` method, or a
  `partial` feature without `Register`. Otherwise it sees only `VERT010` (Info), so projects that scan
  or register by hand build as before, including with `TreatWarningsAsErrors`.
- `VERT004` and `VERT005` are now reported at compilation end, so in the IDE they appear on build or with
  full solution analysis rather than as you type.

## [0.10.1]

### Added

- New `D20Tek.Vertically.Generators` package: a source generator and analyzer that writes slice
  registration at compile time with the typed, reflection-free registration methods. Install it with the
  same version as `D20Tek.Vertically` in every project that declares slices. See
  [Source Generation](docs/source-generation.md).
  - `[RegisterSlices]` partial methods on `IVerticallyBuilder` are implemented to register every feature,
    handler, and validator in the project, or in one namespace with `Namespace = "..."`.
  - `partial` features that don't declare `Register` get a generated one that registers every handler
    and validator nested in them, including private ones.
  - `[RegisterBehavior(typeof(X<,>))]` partial methods on `IBehaviorRegistrationBuilder` add an open
    generic behavior closed per request at build time, so it is trim- and AOT-safe. Requests the
    behavior's constraints exclude are skipped, so a command-only behavior can be global.
  - Analyzer diagnostics `VERT001` to `VERT012` for duplicate handlers, types registration can't find
    or name, features without a public parameterless constructor, nested types a `Register` method misses,
    misdeclared generated methods, and reflection-based registration a generated method could replace.
- `RegisterSlicesAttribute`, `RegisterBehaviorAttribute`, and `ExcludeFromRegistrationAttribute` in
  `D20Tek.Vertically`.
- `GeneratedRegistrations` and `GeneratedBehaviorMap` in `D20Tek.Vertically.Registration`, the entry
  points generated code calls. They are hidden from IntelliSense and not meant to be called directly.
- `samples/AotCli` registers through generated methods, with a generated `Register` for `CountWords` and a
  command-only open generic `AuditBehavior<,>`. CI now publishes and runs it as Native AOT on Linux, and
  publishes `IssueTracker.WebAot` trimmed.

### Changed

- Each feature type runs its `Register` method once per `AddVertically` call. Adding a feature again,
  through `AddFeature<TFeature>()`, assembly scanning, or a generated method, is ignored, so per-handler
  behaviors a feature adds are no longer applied twice when registration paths overlap.
- `RegisterFromAssembly` and `RegisterFromAssemblies` skip types marked `[ExcludeFromRegistration]` and
  the types nested in them.
- `RegistrationSource.Generated` is now used, for registrations made directly by a generated method.
- If an open generic behavior is added with `Add(Type)`, or a built-in behavior with its own method, as
  well as through a generated method, the non-generated version covers every request and is used.
- The IssueTracker features are `partial` with generated `Register` methods (except `CreateIssue`, which
  adds a per-handler behavior), and `AddIssueTrackerApplicationTyped` registers through a generated
  `[RegisterSlices]` method.

## [0.9.7]

### Changed

- Updated Microsoft ASP.NET Core, Entity Framework Core, and Extensions dependencies from 10.0.15
  to 10.0.16.

### Security

- Checked the reported `Microsoft.Extensions.Validation` security concern against resolved dependencies;
  the package is not present in the project graphs and NuGet reported no vulnerable packages.

## [0.9.6]

### Changed

- Updated our Functionally package references to bring through the latest AOT and trimming fixes
  so that the `samples/AotCli` sample can be published as a fully trimmed Native AOT executable and
  downstream users will get trimmable versions of both Functionally and Vertically.

## [0.9.5]

### Added

- `<IsAotCompatible>true</IsAotCompatible>` on the `D20Tek.Vertically` package.
- Typed handler overloads `AddCommandHandler<THandler, TCommand, TResult>()` and
  `AddQueryHandler<THandler, TQuery, TResult>()` that compose pipeline behaviors without reflection.
- `Add<TBehavior>()` on `IBehaviorRegistrationBuilder` and `IHandlerBehaviorScope` for closed,
  trim- and AOT-compatible custom behaviors.
- `IHandlerRegistrationBuilder.AddFeature<TFeature>()` for explicit, AOT-compatible feature registration.
- `samples/IssueTracker/IssueTracker.WebAot` sample host that uses typed registrations instead of
  assembly scanning. The IssueTracker features now register handlers with the typed overloads.
- `samples/AotCli` minimal console sample that publishes as a fully trimmed Native AOT executable
  with no trim or AOT warnings, validating the typed registration and behavior composition paths.

### Changed

- Pipeline behavior composition now uses generic code instead of `MakeGenericType`,
  `Array.CreateInstance`, and reflection-based constructor calls. Built-in behaviors are AOT-safe
  on every registration path.
- `RegisterFromAssembly`, `RegisterFromAssemblies`, the single-type-argument `AddCommandHandler<THandler>()`
  and `AddQueryHandler<THandler>()`, and `Add(Type)` on behavior builders are annotated with
  `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`, so the trim and AOT analyzers flag them.
- `IHandlerBehaviorScope.InsertBefore` accepts closed behavior types as anchors; its parameter is
  renamed to `anchorBehaviorType`.

## [0.9.4]

### Added

- `RegistrationSource` enum tracking how each handler/validator registration was discovered
  (`Feature`, `Scan`, `Manual`, or `Generated`).
- `IVerticallyBuilder.HandlerRegistrations` and `IVerticallyBuilder.ValidatorRegistrations`,
  exposing the collected registrations (as `HandlerRegistrationInfo` / `ValidatorRegistrationInfo`)
  along with their `RegistrationSource` for diagnostics and tooling.
- `VerticallyDiagnostics` static class with `PrintRegistrations(...)` (formatted registration
  table dump) and `PrintDuplicateRegistrations(...)` (duplicate/overlap report) debug helpers.

### Changed

- Updated package dependencies to their latest versions.
- `samples/IssueTracker/IssueTracker.Api` now maps `Result<T>` to HTTP responses using the
  `D20Tek.Functional.AspNetCore` package's Minimal API extensions instead of a custom `ResultHttpExtensions` helper.

## [0.9.3] - 2026-09-11

### Changed

- Updated package dependencies to their latest versions.
- Switched the NuGet release workflow to trusted publishing, using OIDC to obtain a temporary
  nuget.org API key instead of a long-lived secret.

## [0.9.1] - 2026-09-02

Initial public release of D20Tek.Vertically, a vertical-slice engine for modern .NET
applications targeting net9.0 and net10.0.

### Added

- Core vertical-slice abstractions for commands, queries, and their handlers, plus the
  self-registering feature model used to group a slice's request, validator, and handler.
- Validation abstractions for synchronous and asynchronous validators.
- A pipeline model with IBehavior definition and built-in behaviors for logging, timing, validation, and
  exception-to-result translation, composable per handler.
- Dependency-injection registration, including assembly scanning to discover feature
  handlers and a builder for selecting pipeline behaviors as a host-owned policy.
- Query pagination support, including offset and cursor paged requests, sorting, and a
  composable filtering model, along with their request validators.
- Package documentation (README and a segmented API reference under docs/) and Source Link
  enabled symbol packages.

### Samples

- Issue Tracker sample suite demonstrating a single Application and Persistence layer
  (EF Core, SQLite) consumed by three hosts that share the same vertical slices:
  - A Minimal API host with RFC 7807 problem-details translation and an OpenAPI/Scalar UI.
  - A Blazor Web App host with interactive server rendering.
  - A command-line host built with System.CommandLine.

[0.9.2]: https://github.com/d20Tek/Vertically/releases/tag/v0.9.2
[0.9.1]: https://github.com/d20Tek/Vertically/releases/tag/v0.9.1
