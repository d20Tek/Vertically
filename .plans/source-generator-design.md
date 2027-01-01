# D20Tek.Vertically — Source Generator Design & Plan

> Status: Implemented for release 0.10.0 (steps 1 to 8). Packaging (section 3.7) superseded by `v1-release-plan.md`, item 1.
> Scope: Add `D20Tek.Vertically.Generators`, an analyzer package that writes feature, handler, validator and
> open generic behavior registrations at compile time. Add the small core seam it needs.
> Constraint: Low-magic and explicit-first. Generated code calls the same typed registration methods a person
> would write. No reflection, no trim or AOT warnings, no change for projects that don't install the package.
> Target: core stays **`net9.0` + `net10.0`**; the generator is **`netstandard2.0`**. Central Package
> Management, MSTest.

---

## 1. Motivation

There are two ways to register slices today, and each has a cost.

| Path | Cost |
|---|---|
| `RegisterFromAssembly` | Reflection. Annotated as unsafe for trimming and AOT. |
| `AddFeature<T>()` per slice | A hand-kept list. Forget a line and the slice fails at runtime. |

The list also repeats inside every slice: `Register` names a handler, command, result and validator that are
already nested a few lines below. Forgetting the validator there is worse than forgetting the feature, because
nothing fails. The command just runs unvalidated.

Open generic behaviors have the same split. `Behaviors.Add(typeof(Retry<,>))` closes the type with
`MakeGenericType`, so an AOT host can only use the built-in behaviors or one closed type per request.

The generator removes all three lists. Release 1 planned for it: requests carry their result type, handler
interfaces are closed generics, and `RegistrationSource.Generated` is already reserved.

## 2. What the user writes

**Register everything in the project.** Declare a partial method; the generator fills it in.

```csharp
public static partial class ApplicationSlices
{
    [RegisterSlices]
    public static partial IVerticallyBuilder AddApplicationSlices(this IVerticallyBuilder builder);
}

services.AddVertically(builder =>
{
    builder.Behaviors.AddLogging().AddValidation();
    builder.AddApplicationSlices();
});
```

**Register one area**, for apps split into modules:

```csharp
[RegisterSlices(Namespace = "MyApp.Features.Issues")]
internal static partial IVerticallyBuilder AddIssueSlices(this IVerticallyBuilder builder);
```

**Drop `Register` from a slice** by making the feature `partial`:

```csharp
public sealed partial class CreateIssue : IFeature
{
    public sealed record Command(string Title) : ICommand<IssueResponse>;
    private sealed class Validator : IValidator<Command> { /* ... */ }
    private sealed class Handler(IIssueDbContext db) : ICommandHandler<Command, IssueResponse> { /* ... */ }
}
```

A feature that needs more than registration, such as `builder.ForCommand<Command>().Add<Audit>()`, keeps its
hand-written `Register`. The generator never touches a feature that has one.

**Use an open generic behavior under AOT:**

```csharp
[RegisterBehavior(typeof(RetryBehavior<,>))]
public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);

builder.Behaviors.AddLogging().AddRetry().AddValidation();   // order is still the call order
```

**Keep a type out:** `[ExcludeFromRegistration]` on the class, or on a class that contains it.

## 3. Key design decisions

### 3.1 A partial method the user declares, not a method the generator invents
- **Decision:** Generated registration always fills in a user-declared partial method.
- **Why:** The user picks the name, accessibility and location, so two projects can't collide. It can be found
  with Go To Definition. It is the pattern `[LoggerMessage]` and `[GeneratedRegex]` already use.
- **Rejected:** A fixed `AddGeneratedSlices()` extension (ambiguous when two referenced projects both have it).
  Interceptors that rewrite `RegisterFromAssembly` calls, and module initializers (both invisible at the call site).

### 3.2 The method must return the builder
- **Decision:** `void` is not supported, and VERT007 says so.
- **Why:** C# erases calls to a `void` partial method that has no accessibility modifier and no body. If the
  package were missing, every registration would vanish without an error. With a return type, the compiler
  reports CS8795 instead.

### 3.3 `partial` is the opt-in for a generated `Register`
- **Decision:** Generate `Register` only when the class is `partial`, names `IFeature` directly, and has no
  `Register` of its own.
- **Why:** No new attribute, and no silent change to existing features. Without the package the compiler
  reports CS0535.
- The generated body registers every concrete nested handler and validator at any depth, except inside a
  nested feature. It runs inside the class, so **nested types can be `private`**.
- Settled while building step 3:
  - Every containing type of the feature must be `partial` too, because generated code can't reopen a
    non-partial outer class. Otherwise nothing is generated, the compiler reports CS0535, and VERT012 explains why.
  - Generic and abstract partial features get `Register` as well, so they don't fail with CS0535. The file name
    carries the arity, for example `Lookup_1.Register.g.cs`.
  - `[ExcludeFromRegistration]` on the feature itself doesn't stop `Register` from being generated: the class needs
    it to compile, and exclusion only keeps the feature out of discovery.
  - Inside an `[Obsolete]` feature, or one nested in an obsolete type, obsolete nested types are registered,
    because references inside an obsolete type don't warn.
  - A nested type the feature can't access, such as a private class inside a private nested container, is
    skipped. VERT005 reports it.
  - Descent stops at nested concrete features, generic nested types and excluded types. An abstract nested
    feature is not run by anything, so its nested types belong to the outer feature.

### 3.4 Slices don't have to be features
- **Decision:** Handlers and validators outside any `IFeature` are registered directly, as the scan does today.
- **Why:** Parity with `RegisterFromAssembly`. A `static class CountIssues { Query, Handler }` is a complete slice.

### 3.5 Contracts must be named in the class's own base list
- **Decision:** The generator only looks at classes whose base list spells `IFeature`, `ICommandHandler`,
  `IQueryHandler`, `IValidator` or `IAsyncValidator`. Once a class qualifies, all its contracts are registered,
  inherited ones included.
- **Why:** Roslyn's own guidance is not to scan for types that implement an interface indirectly, because it
  needs semantic work on every class for every edit. A name check on syntax is cheap.
- **Cost:** `class Special : HandlerBase` is found by the scan but not by the generator. The same applies to a
  feature that only inherits `IFeature`, and then its whole slice is missed. VERT003 catches both, and the fix is
  to repeat the interface on the class.

### 3.6 Each project generates for itself
- **Decision:** No walking of referenced assemblies. Each feature project declares its own method and the host
  calls them.
- **Why:** Handlers are usually `internal`, so another assembly couldn't name them anyway. It also keeps
  registration visible in the host.

### 3.7 Separate package
- **Decision:** Ship `D20Tek.Vertically.Generators` on its own, as Release 1 decided. The attributes live in core.
- **Why:** Bundling it would switch new warnings on for every existing user, which breaks builds that use
  `TreatWarningsAsErrors`. Attributes in core avoid duplicate internal copies when projects share internals.
- **Note:** NuGet doesn't pass analyzers through project references by default. Every project that declares
  slices needs its own `PackageReference`. Forgetting is a compile error, per 3.2 and 3.3.
- **Superseded** by item 1 of `v1-release-plan.md`: the generator and analyzer now ship inside
  `D20Tek.Vertically`, and the separate package is deprecated. The warning concern above is met by making both
  opt-in per project: nothing is generated or reported, except VERT010, unless the project has a
  `[RegisterSlices]` or `[RegisterBehavior]` method or a partial feature without `Register`.

### 3.8 Diagnostics come from an analyzer, not the generator
- **Decision:** One assembly, two classes: the generator emits code, a `DiagnosticAnalyzer` reports problems.
- **Why:** Roslyn recommends it. Source locations in the generator's models would defeat its caching.

## 4. Public surface

New in `D20Tek.Vertically` (core):

```csharp
namespace D20Tek.Vertically;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RegisterSlicesAttribute : Attribute
{
    /// <summary>Limits the method to this namespace and the ones below it.</summary>
    public string? Namespace { get; init; }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class RegisterBehaviorAttribute(Type openGenericBehaviorType) : Attribute
{
    public Type OpenGenericBehaviorType { get; }
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExcludeFromRegistrationAttribute : Attribute;
```

The seam for generated code, public only because generated code has to call it:

```csharp
namespace D20Tek.Vertically.Registration;

[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedRegistrations
{
    public static void Run(IHandlerRegistrationBuilder handlers, Action<IHandlerRegistrationBuilder> register);
    public static void AddBehavior(IBehaviorRegistrationBuilder behaviors, Type openGenericBehaviorType,
        Action<GeneratedBehaviorMap> configure);
}

[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedBehaviorMap
{
    public GeneratedBehaviorMap Add<TBehavior, TRequest, TResult>();   // TBehavior keeps its public constructors
    public GeneratedBehaviorMap Skip<TRequest, TResult>();             // constraints exclude this request
}
```

No existing interface gains a member, so custom implementations of the builder interfaces keep compiling.

`RegisterFromAssembly` must also honor `[ExcludeFromRegistration]`, so both paths agree. The prototype doesn't
do this yet.

## 5. Generated output

This is the shape the prototype emits, with example names and namespaces shortened to `…`.

```csharp
partial class ApplicationSlices
{
    [global::System.CodeDom.Compiler.GeneratedCode("D20Tek.Vertically.Generators", "0.0")]
    public static partial global::….IVerticallyBuilder AddApplicationSlices(this global::….IVerticallyBuilder @builder)
    {
        global::….GeneratedRegistrations.Run(@builder.Handlers, static handlers =>
        {
            handlers.AddFeature<global::….Issues.CreateIssue>();
            handlers.AddQueryHandler<global::….CountIssues.Handler, global::….CountIssues.Query, int>();
        });
        return @builder;
    }
}

partial class CreateIssue
{
    public void Register(global::….IVerticallyBuilder builder)
    {
        builder.Handlers.AddCommandHandler<global::….CreateIssue.Handler, global::….CreateIssue.Command, global::….IssueResponse>();
        builder.Handlers.AddValidator<global::….CreateIssue.Validator>();
    }
}

partial class ApplicationSlices
{
    public static partial global::….IBehaviorRegistrationBuilder AddRetry(this global::….IBehaviorRegistrationBuilder @behaviors)
    {
        global::….GeneratedRegistrations.AddBehavior(@behaviors, typeof(global::….RetryBehavior<,>), static map => map
            .Add<global::….RetryBehavior<global::….CreateIssue.Command, global::….IssueResponse>, global::….CreateIssue.Command, global::….IssueResponse>()
            .Skip<global::….CountIssues.Query, int>());
        return @behaviors;
    }
}
```

Output rules:

- Features first, then loose handlers and validators. Each group is sorted by full name with ordinal comparison,
  so the output is the same on every machine.
- All type names are `global::` qualified and keep nullable annotations. Without them, `IQuery<List<string?>>`
  is emitted as `List<string>`, which risks a nullability warning in generated code.
- One file per method or feature, named `<Full.Type.Name>.<Method>.g.cs`.
- A class with several contracts gets one line per contract.
- The containing types of the method are reproduced as `partial class`, `struct`, `record`, `record struct` or
  `interface` (a `static partial` method may be declared in a `partial interface`).

## 6. Matching `RegisterFromAssembly`

Both paths must produce the same service collection, except where this table says otherwise.

| Case | Scan | Generator |
|---|---|---|
| Concrete feature | Creates it and calls `Register` | Same, through `AddFeature<T>()` |
| Type nested in a feature | Skipped, the feature owns it | Same |
| Loose handler or validator | Registered | Same |
| Abstract, or open generic at any level | Skipped | Same |
| Two handlers for one request | Throws at startup | VERT001 at build, still throws at startup |
| Same handler registered twice | Ignored | Same |
| Private or file-local loose handler | Registered | Not possible; VERT002 |
| Contract only inherited from a base class | Registered | Not found; VERT003 |
| Feature that only inherits `IFeature` | Run | Not found; VERT003 |
| Obsolete type, or a contract that names one | Registered | Skipped; VERT011 |
| Reported source | `Scan` | `Generated`; `Feature` for types a feature registers |
| Order | Metadata order | Ordinal by name |

Order isn't observable in the service graph: behaviors a feature adds apply only to that feature's own requests.

**Overlapping calls need a core fix.** Calling an area method and the whole-project method together, or the scan
and the generator, runs a feature's `Register` twice. Handlers and validators ignore the repeat, but a behavior
added with `ForCommand<T>().Add<…>()` is then applied twice. The prototype confirmed this. It can happen today
with two `AddFeature<T>()` calls; area methods just make it easier. Step 1 makes the builder run each feature type
once, which the feature group design needs as well.

## 7. Core changes

All in `src/D20Tek.Vertically/Registration`. The prototype's `core-seams.patch` has working versions.

1. **`HandlerRegistrationBuilder.RunGenerated`** sets `_currentSource` to `Generated` for the callback and
   restores it afterwards. It only does so when the current source is `Manual`, so a feature that calls a
   generated method still reports `Feature`.
2. **`GeneratedRegistrations.Run`** calls it. For any other implementation of the interface it just runs the callback.
3. **`GeneratedBehaviorDescriptor`**, a new `BehaviorDescriptor` whose `Identity` is the open generic type. It
   looks up the closed form for each request in a dictionary instead of calling `MakeGenericType`.
4. **`BehaviorRegistry.AddGenerated`** merges maps with the same identity.
5. **`HandlerRegistrationBuilder.RunFeature`** remembers the feature types it has run and skips repeats. This one
   is not in the patch.

What follows from 3 and 4:

- `InsertBefore(typeof(RetryBehavior<,>))` still works, because the identity is unchanged.
- A shared behavior can be declared in several projects. The first call fixes its position; later calls only add
  requests to it.
- A request with no entry throws at startup and names the behavior, the request and the fix. It must never be
  skipped quietly, because the missing behavior could be authorization.
- If the same open generic was already added with `Add(Type)`, the generated map is ignored. The reflection
  version already covers every request. Settled in step 7: in the other order, `Add(Type)` (or the built-in
  method for a built-in behavior) replaces the generated descriptor in place, so both orders give the same result.

### Behaviors with narrower constraints

A behavior declared `where TRequest : ICommand<TResult>` can't be closed over a query. The reflection path throws
in that case. The generator checks constraints at build time and emits `Skip` for requests that don't fit, so
**a command-only behavior becomes possible as a global behavior**. This is the one deliberate difference in
behavior, and it needs a line in the docs.

Roslyn has no public "does this satisfy the constraints" call, so the check is written by hand: `class`,
`struct`, `unmanaged`, `new()`, and each type constraint through `ClassifyConversion` after substitution. See
`Slices.Satisfies` in the prototype.

## 8. Diagnostics

Category `Vertically`. IDs are permanent once released.

| ID | Severity | Reports |
|---|---|---|
| VERT001 | Warning | Two handlers for the same request and result in this project |
| VERT002 | Warning | A loose handler or validator, or a request a generated behavior needs, is too private to name |
| VERT003 | Warning | A feature, handler or validator only inherits its contract, so the generator can't find it |
| VERT004 | Error | A feature has no public parameterless constructor |
| VERT005 | Warning | A nested handler or validator is never registered: the hand-written `Register` misses it, or the generated one can't access it |
| VERT006 | Info | A command or query has no handler in this project |
| VERT007 | Error | A `[RegisterSlices]` or `[RegisterBehavior]` method has the wrong shape |
| VERT008 | Warning | A partial feature with a generated `Register` has nothing to register |
| VERT009 | Warning | A `[RegisterSlices]` namespace matches nothing |
| VERT010 | Info | `RegisterFromAssembly` or `Add(Type)` used where the generated form would work |
| VERT011 | Warning | A slice type, or a type its contract names, is `[Obsolete]`, so the generator leaves it out |
| VERT012 | Warning | A partial feature with no `Register` is nested in a type that isn't `partial`, so `Register` can't be generated |

Rules that keep them quiet when they should be:

- **VERT005** collects every type argument used inside `Register`. If the builder is passed to a helper method
  outside Vertically, it stays silent, because it can't see what the helper does.
- **VERT001** is a warning, not an error, since a project may hold alternatives on purpose. Marking one with
  `[ExcludeFromRegistration]` clears it.
- **VERT002, 003, 009 and 011** only matter to projects that declare a `[RegisterSlices]` or `[RegisterBehavior]` method.
- **VERT006** is `Info` because contracts and handlers can live in different projects.
- When VERT002, VERT004 or VERT011 fires, the generator leaves that type out, so the user sees the diagnostic and
  not a compile error, or an obsolete warning that breaks `TreatWarningsAsErrors` builds, in generated code.

VERT005 is useful even to teams that keep every `Register` by hand.

Settled while building step 4:

- The analyzer runs on the compilation that already includes the generator's output. It recognizes that output by
  `[GeneratedCode("D20Tek.Vertically.Generators", …)]`, so a generated implementation doesn't trigger VERT007, and a
  generated `Register` is neither checked by VERT005 nor mistaken for a hand-written one.
- The analyzer and the generator share their rules (`ReferenceProblem`, the shape check, the `Register` status and
  the nested-type walk in `Discovery/`), so a type the generator leaves out always gets a diagnostic.
- VERT001, 002, 003, 006, 009 and 011 need the whole project, so they are compilation-end diagnostics. They appear
  on build and with full solution analysis in the IDE, not as you type. VERT011 for a type nested in a partial
  feature is deferred to compilation end too, so the ID has one descriptor.
- VERT002, 003 and 011 for loose types fire only for types inside the namespace of at least one `[RegisterSlices]`
  method, not for every type in a project that has one. VERT003 skips types nested in a feature, because the feature
  registers them.
- VERT004 fires in every project, with or without the generator, because no registration path can create such a
  feature. Excluded, abstract and generic features are left alone.
- VERT005 also reports a type nested in a partial feature that the generated `Register` can't access. An obsolete
  one gets VERT011 instead.
- VERT005 stays quiet when the builder or `builder.Handlers` is passed as an argument to anything outside
  D20Tek.Vertically. It doesn't see the builder inside `__arglist` or a `dynamic` call, so those still report.
- VERT006 counts a handler as handling a request even if the handler is abstract or excluded. Abstract and interface
  requests aren't reported; generic requests match through their definition.
- VERT007 also covers a method that isn't partial, one with a hand-written implementation, and generic or non-partial
  containing types. Before step 4 those were silently skipped.
- VERT008 fires only when the feature has no nested handlers or validators at all. If they exist but are all skipped,
  VERT005 or VERT011 explains why instead.
- VERT001 is reported on every handler after the first, with handlers ordered by full name.

## 9. Generator internals

### Project

```
src/D20Tek.Vertically.Generators/
  D20Tek.Vertically.Generators.csproj
  VerticallyGenerator.cs        pipelines only
  SliceAnalyzer.cs              diagnostics only
  Analysis/                     descriptors and the analyzer's checks
  Discovery/                    symbols to models; rules shared with the analyzer
  Models/                       equatable records, EquatableArray<T>
  Emit/                         models to text
  AnalyzerReleases.Shipped.md, AnalyzerReleases.Unshipped.md
tests/D20Tek.Vertically.Generators.Tests/
```

```xml
<TargetFramework>netstandard2.0</TargetFramework>
<TargetFrameworks></TargetFrameworks>
<LangVersion>latest</LangVersion>
<IsRoslynComponent>true</IsRoslynComponent>
<EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>
<IncludeBuildOutput>false</IncludeBuildOutput>
<DevelopmentDependency>true</DevelopmentDependency>
<SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
<IncludeSymbols>false</IncludeSymbols>
```

```xml
<PackageReference Include="Microsoft.CodeAnalysis.CSharp" PrivateAssets="all" />
<None Include="$(OutputPath)$(AssemblyName).dll" Pack="true" PackagePath="analyzers/dotnet/cs" Visible="false" />
```

- **Pin `Microsoft.CodeAnalysis.CSharp` to 4.12.0.** That version sets the oldest compiler that can load the
  generator, and 4.12 is Visual Studio 2022 17.12, the .NET 9 release. Don't let routine package updates raise it:
  put a comment beside it in `Directory.Packages.props` and exclude it from any update bot.
- `netstandard2.0` needs an internal `IsExternalInit` for records. Avoid APIs it lacks instead of adding a
  runtime dependency, since a generator must carry every DLL it uses.
- `Directory.Build.props` requires XML docs and treats warnings as errors. Keep both; keep types internal
  except the generator and analyzer.

### Pipelines

| Pipeline | Input | Model |
|---|---|---|
| Slice types | Classes that pass the base-list name check | `SliceType`: names, flags, contracts |
| Slices methods | `ForAttributeWithMetadataName` on `[RegisterSlices]` | `SlicesMethod` |
| Feature bodies | `partial` classes that pass the name check and lack `Register` | `FeatureBody` |
| Behavior methods | `[RegisterBehavior]`, combined with the compilation | `BehaviorMethod` |

- Models hold strings, bools and `EquatableArray<T>` only. Never a symbol, syntax node, `Location` or compilation.
- The behavior pipeline does combine with `CompilationProvider`, because closing a behavior needs every handler
  symbol. It is acceptable because it only runs when such a method exists, and it is reduced to an equatable model
  at once, so output is still cached.
- A partial class yields one candidate per declaration that has a base list. Remove duplicates after `Collect`.
  Only the declaration that names `IFeature` may emit `Register`.
- Pass the cancellation token everywhere and check it inside loops.

## 10. What the prototype proved

The prototype is a working generator, a small analyzer and the core seam. VERT001, 003 and 005 fired on the
right cases; VERT006 is written but its output wasn't checked. It was
run against copies of Vertically 0.9.7 and Functional with .NET SDK 10.0.116 on Linux.

| Check | Result |
|---|---|
| IssueTracker sample, generated against scanned | Identical: 48 registration and service rows |
| Same sample with all 10 hand-written `Register` methods deleted | Still identical |
| Native AOT publish of a demo host | No trim or AOT warnings; slices and behaviors run |
| Control: `Add(typeof(…))` added to that host | IL2026 and IL3050 appear, so the clean result is meaningful |
| Edit a handler body, 500 slices | Every model and output step reported `Cached` |
| Private nested handler and validator in a partial feature | Registered and run, including under AOT |
| One behavior shared by two projects | Runs for both; omitting one project's call throws with the fix named |
| Package removed | CS8795 and CS0535, no silent loss |

The IssueTracker run used a stub in place of Entity Framework Core, because nuget.org wasn't reachable. The
handlers were registered but not executed.

**Cost per edit.** With 500 slices and 2,000 other classes on a 2-core machine, a generator pass took roughly
50 to 110 ms. Repeat runs varied by up to 2x, so treat that as a rough size. The name check from 3.5 helped by
somewhere between nothing and half.

**Not checked yet:**

- Building as `netstandard2.0` against Roslyn 4.12
- Packing, and installing from a real package
- Visual Studio and Rider
- The existing test suite with the core seam applied
- Blazor WebAssembly trimming

**Known gaps in the prototype.** Don't copy these forward:

- VERT002, 004, 007, 008, 009 and 010 don't exist, and a feature without a usable constructor breaks the generated code.
- Overloaded registration methods in one class would produce the same file name.
- Registration methods in generic containing classes are untested.
- The code is compressed. Rewrite it to the repo's style.

## 11. Feature groups

`IFeatureGroup` is approved but not built, and this design doesn't depend on it. Whichever lands second handles
the overlap:

- `[RegisterSlices]` emits groups first, then ungrouped features, then loose types, as the group design specifies.
- Group membership is decided in code at runtime, so the generator can't fully know it. The runtime check that
  skips an already grouped feature stays the authority.
- Until groups exist, the generator emits nothing for them.

## 12. Testing

MSTest, like the rest of the repo. New project: `tests/D20Tek.Vertically.Generators.Tests`.

1. **Output tests.** Run the generator over small sources and compare with checked-in `.g.cs` files. Cover each
   row of section 6, plus nested partial containers, records, nullable results, arrays, keyword parameter names
   and the global namespace.
2. **Compile check.** Every output test also asserts that the resulting compilation has no errors or warnings.
3. **Caching test.** With `trackIncrementalGeneratorSteps`, edit a method body and assert that each named step is
   `Cached` or `Unchanged`. This guards against a symbol leaking into a model.
4. **Parity test.** In one test assembly, build a service collection by scan and by generator and compare service
   type, implementation and lifetime.
5. **Analyzer tests.** For each ID, one source that triggers it and one close neighbor that must not.
6. **Core tests** in the existing project: source tracking, a feature registered twice, map merging, the missing-form exception,
   `InsertBefore` with a generated behavior, and `[ExcludeFromRegistration]` in the scan.
7. **AOT test in CI.** Publish `samples/AotCli` with warnings as errors and run it. CI publishes nothing today.

## 13. Out of scope

- Emitting whole pipelines or handler composition as static code. The composer is already reflection-free for
  typed registrations.
- Generating HTTP endpoints or CLI commands from slices.
- Discovering slices in referenced assemblies.
- Lifetime options per handler. Handlers stay scoped.
- Code fixes. VERT003, 005 and 010 are good candidates later, in a separate assembly.

## 14. Implementation steps

Each step is one pull request that builds, passes tests and leaves `main` releasable.

| # | Step | Done when |
|---|---|---|
| 1 | Core seam: attributes, `Run`, source tracking, each feature runs once, scan honors `[ExcludeFromRegistration]` | Core tests pass; no existing test changed |
| 2 | Generator project, `[RegisterSlices]`, output, caching and parity tests | Every row of section 6 is covered |
| 3 | Generated `Register` for partial features | IssueTracker matches the scan with no hand-written `Register` |
| 4 | Analyzer: VERT001 to VERT009, VERT011 and VERT012 | Each has a positive and a negative test |
| 5 | Packaging: pack, install from a local feed into a new project, check in Visual Studio | Works from the `.nupkg` on the .NET 9 and .NET 10 SDKs |
| 6 | Samples and AOT job in CI | `AotCli` publishes with no warnings; `WebAot` publishes with none from Vertically |
| 7 | `[RegisterBehavior]`, generated maps, VERT010 | A custom open generic behavior runs in `AotCli` |
| 8 | Docs, changelog, package description; release | See below |

**One release.** Everything ships together after step 8, so the docs are written once against the finished
feature, and the attributes, `GeneratedRegistrations` and every VERT ID become public API at the same time. Step 7
is the largest core change; it comes after the registration work because nothing else depends on it. To get
feedback before the IDs are permanent, a prerelease such as `v0.10.0-preview001` can be tagged after any step; the
release workflow already accepts those tags.

**Step 5 results.** Packed with the release workflow's commands (`build -c Release -p:Version=…`, then
`pack --no-build`). The generator package holds only `analyzers/dotnet/cs/D20Tek.Vertically.Generators.dll`, the
README and the icon, with `developmentDependency` set and no dependencies. `dotnet add package` writes
`PrivateAssets=all`, so the generator doesn't flow to projects that reference the consumer. Installed from a local
feed into a new console project with warnings as errors and the trim and AOT analyzers on:

| Toolchain | Compiler | Result |
|---|---|---|
| .NET SDK 9.0.317, `net9.0` | Roslyn 4.14 | Builds and runs; private nested types registered; VERT006 reported |
| .NET SDK 10.0.400, `net10.0` | Roslyn 5.9 | Same |
| Visual Studio 2022 17.14 MSBuild, SDK 9 | Roslyn 4.14 | Same |
| Visual Studio 2026 18.13 MSBuild, SDK 10 | Roslyn 5.9 | Same |

A warning-level VERT diagnostic fails a warnings-as-errors build, and removing the package gives CS8795 and
CS0535. The release workflow needs no change: its `D20Tek.*.nupkg` glob picks up the new package. Not checked:
the Visual Studio editor itself (live diagnostics, Go To Definition into generated code, the Analyzers node),
Rider, a compiler older than Roslyn 4.14 (no .NET 9.0.1xx SDK installed), and packing on Linux.

**Step 6 details.** `AddIssueTrackerApplicationTyped` replaces its ten `AddFeature` calls with one generated call.
Convert the IssueTracker slices to partial features, but leave `PrintMessage` in `AotCli` with its hand-written
`Register`, since it shows custom behavior wiring.

**Step 6 results.**
- `AddIssueTrackerApplicationTyped` calls a private `[RegisterSlices]` method. Its services match the scan row for
  row (50 each), as the hand-kept list did.
- `AotCli` registers through a generated `AddAotCliSlices()`. `PrintMessage` keeps its `Register`, and a new partial
  feature, `CountWords`, has a private handler and validator. That way the CI job also runs a generated `Register`
  under Native AOT; without it, nothing generated would run there beyond `AddFeature<PrintMessage>()`.
- The new `aot` job in `ci-build.yml` runs on Linux. It publishes `AotCli` with Native AOT, fails on any warning,
  runs it and checks both slices. Then it publishes `WebAot` trimmed. A control run that added `RegisterFromAssembly`
  to `AotCli` failed the publish with IL2026 and IL3050.
- The original done-when, "`WebAot` publishes with no warnings", can't be met. Blazor Server, EF Core and the
  sample's expression-based query translator raise 21 trim warnings, before and after this step, and the project
  allows them with `WarningsNotAsErrors`. The job fails only on warnings that mention D20Tek.Vertically, which
  covers the library and generated code.
- `AotCli` pinned `Microsoft.DotNet.ILCompiler` to 10.0.15 to avoid a vulnerable default in SDK 10.0.402. A pinned
  compiler fails to publish whenever the SDK's runtime pack is newer, as it already was on SDK 11.0.101 (runtime
  10.0.16), so the pin is removed and the SDK supplies a matching compiler. CI installs the latest 10.0 SDK.

**Step 7 results.**
- Core: `RegisterBehaviorAttribute`, `GeneratedRegistrations.AddBehavior`, `GeneratedBehaviorMap` (`Add` and `Skip`),
  `GeneratedBehaviorDescriptor` and `BehaviorRegistry.AddGenerated`, as in sections 4 and 7. `AddBehavior` throws
  `ArgumentException` for a builder that `AddVertically` didn't supply, because nothing else can hold the map.
- The map has one entry per request and result pair named by a handler contract in the project: concrete, not
  excluded, at any depth, including handlers nested in features and handlers that only inherit their contract
  (the generator walks the compilation's symbols, so the base-list rule from 3.5 doesn't apply). Pairs generated
  code can't name are left out. Closed forms come first, then skips, each sorted by request and result.
- The behavior type must be a non-abstract open generic class with two type parameters and no generic containing
  type, implementing `IPipelineBehavior<TRequest, TResult>` with its own parameters in that order, which is what
  `Add(Type)` assumes. Anything else is VERT007.
- The constraint check handles `class`, `struct` (not `Nullable<T>`), `unmanaged`, `new()` and constraint types,
  substituting through arrays and generic containing types. Nullability is ignored, since it only warns.
- With no handlers the method still calls `AddBehavior`, so the behavior is placed and a request from another
  project fails at startup with the fix in the message.
- Analyzer: VERT007 covers `[RegisterBehavior]`, and its message now names the attribute. When a project has a
  `[RegisterBehavior]` method, VERT002 and VERT011 also report handlers whose request or result the map can't name,
  wherever they are declared; a type already reported for a generated `Register` is reported once.
- VERT010 (Info) reports `RegisterFromAssembly(ies)` when an argument is `typeof(T).Assembly` for a type in the same
  project, and `Behaviors.Add(typeof(X<,>))` when `X` passes the behavior-type check and isn't a built-in. Arguments
  it can't see through, such as a variable, stay quiet. It fires on `AddIssueTrackerApplication`, which scans on
  purpose; as an Info diagnostic it shows in the IDE and doesn't affect the build.
- `AotCli` adds `AuditBehavior<,>`, constrained to commands, through a generated `AddAudit()`. The native AOT publish
  has no warnings, the behavior wraps `PrintMessage` and is skipped for `CountWords`, and the CI job checks both.
- Where this document was wrong or vague: VERT007's message named only `[RegisterSlices]`; VERT010's trigger
  ("where the generated form would work") needed the definition above; the reverse order of `Add(Type)` and a
  generated map wasn't specified (see section 7); and `Satisfies` in the prototype didn't substitute through arrays
  or generic containing types. A handler marked `[ExcludeFromRegistration]` but registered by hand gets no entry,
  so it throws at startup when a generated behavior applies; the message names the fix.

**Step 8 details.**
- `docs/`: a new `source-generation.md` covering `[RegisterSlices]`, partial features, `[RegisterBehavior]` and every
  VERT ID, and the `Generated` row in `api-reference-registration.md`. Include the one deliberate difference from
  section 7: a command-only behavior can be global under the generator.
- `README.md`: show the generated form first and the scan second.
- `D20Tek.Vertically.csproj`: drop "[coming soon]" from the description.
- `CHANGELOG.md`: one entry for the whole feature, including the change that runs each feature type once.
- `AnalyzerReleases.Unshipped.md`: move every rule to `AnalyzerReleases.Shipped.md` under the release version.
- The release workflow packs both packages with one version and pushes `D20Tek.*.nupkg` without changes, as step 5
  confirmed.

**Step 8 results.**
- The release version is 0.10.0, still before 1.0 as open question 1 recommends.
- Docs: `docs/source-generation.md` is new. The API reference gained the hub row, the three attributes in the core
  reference, the `Generated` row, `GeneratedRegistrations`, and notes that features run once and that scanning honors
  `[ExcludeFromRegistration]`. The getting-started guide, the introduction and the README show the generated form
  first. The getting-started guide had lost part of a paragraph on registering custom behaviors in an earlier change,
  and "three ways" to register handlers listed two; both are fixed.
- Both package descriptions and the generator's package README cover `[RegisterBehavior]`. The changelog has one
  0.10.0 entry, and every VERT rule moved to `AnalyzerReleases.Shipped.md` under `Release 0.10.0`.
- Checked with the release workflow's commands at `-p:Version=0.10.0`: the Release build and all 366 tests pass,
  and both packages pack at 0.10.0 with the expected contents. A new console project installed both from a local
  feed, with warnings as errors and the AOT analyzers on, and ran a generated `[RegisterSlices]` method, generated
  `Register` methods, and a command-only `[RegisterBehavior]` behavior that skipped the query.
- Releasing needs the branch merged to `main` and pushed, then a `v0.10.0` tag pushed: the workflow refuses a tag
  whose commit isn't on `origin/main`.

## 15. Rules for whoever builds this

- Read this document, `D20Tek.Vertically-Release1-Design.md` and the prototype first. Where they disagree, this
  document wins.
- Generated code may only call public API. If it needs something new, add it to `GeneratedRegistrations`.
- Never suppress a trim or AOT warning in generated code. A warning means the design is wrong there.
- Don't add members to the existing builder interfaces.
- Prefer a diagnostic to a guess. If the generator can't register a type, it must say so.
- Don't raise the Roslyn pin.

## 16. Open questions

| # | Question | Recommendation |
|---|---|---|
| 1 | Release before or after 1.0? | Before. The attributes and VERT IDs are public API and should settle while versions are 0.x |
| 2 | Should VERT001 be an error? | Warning. The runtime already throws |
| 3 | Is `partial` alone enough of an opt-in for a generated `Register`? | Yes. An attribute would add noise to every slice |
| 4 | Keep `net9.0`? .NET 9 support ended in November 2026 | A separate decision. The Roslyn pin can stay at 4.12 either way |

## 17. Decision log

| Topic | Decision |
|---|---|
| Entry point | User-declared partial method with `[RegisterSlices]` |
| Return type | Must return the builder |
| Slice-level generation | `partial` feature with no `Register` |
| Discovery | Contract named in the class's own base list |
| Scope | Per project, optional namespace filter |
| Open generic behaviors | `[RegisterBehavior]`, closed per request at build time, step 7 |
| Releases | One, after step 8; prereleases allowed before it |
| Unfit requests | `Skip` when constraints exclude them; throw when nothing was generated |
| Package | Separate `D20Tek.Vertically.Generators`, same version as core. Superseded: bundled into core, opt-in per project (`v1-release-plan.md`, item 1) |
| Attributes | In core |
| Diagnostics | Analyzer, not generator |
| Roslyn | Pinned to 4.12.0 |

## Sources

- [Incremental generators cookbook](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md): separate analyzers, value-equal models, no indirect interface scans
- [Roslyn package and Visual Studio versions](https://learn.microsoft.com/visualstudio/extensibility/roslyn-version-support)
- [.NET 8 and 9 end of support](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)
- [PackageReference asset defaults](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files)
