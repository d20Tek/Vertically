# Source Generation

`D20Tek.Vertically` includes a source generator that writes slice registration at compile time. The generated code calls the same typed registration methods you would write by hand, so it needs no reflection, produces no trim or AOT warnings, and can be read with Go To Definition. It replaces three hand-kept lists: the `AddFeature<TFeature>()` calls in a host, the `Register` body of each feature, and the per-request closed types an AOT host needs for an open generic behavior.

The package also includes an analyzer that reports slices registration would miss or reject, with the `VERT` diagnostics listed [below](#diagnostics).

See the [API Reference hub](api-reference.md) for the attribute and builder reference.

## Table of Contents

- [Turning It On](#turning-it-on)
- [Registering Every Slice: RegisterSlices](#registering-every-slice-registerslices)
- [Generated Register for Partial Features](#generated-register-for-partial-features)
- [Keeping Types Out: ExcludeFromRegistration](#keeping-types-out-excludefromregistration)
- [Open Generic Behaviors: RegisterBehavior](#open-generic-behaviors-registerbehavior)
- [How Generated Registration Matches Assembly Scanning](#how-generated-registration-matches-assembly-scanning)
- [Diagnostics](#diagnostics)

## Turning It On

There is nothing extra to install: the generator and analyzer come with the `D20Tek.Vertically` package. They stay out of the way until a project asks for generated registration. A project opts in when it has any of:

- a `[RegisterSlices]` method;
- a `[RegisterBehavior]` method;
- a `partial` feature with no `Register` method.

Each of these produces its own generated code, and any one of them turns on the [diagnostics](#diagnostics) for the whole project. A project with none of them gets no generated code and no diagnostics except VERT010, an Info message that points out where a generated method could replace reflection-based registration. So projects that scan assemblies or register by hand build exactly as before, even with `TreatWarningsAsErrors`.

The package's analyzers reach every project that references `D20Tek.Vertically`, including hosts that reference your application project. Each project generates for its own slices only, and only if it opts in itself. Handlers are usually `internal`, so another assembly couldn't name them anyway. A host calls the generated method of each project it uses.

If you reference the `D20Tek.Vertically` project from source rather than the package, as this repository's samples do, add the generator yourself, because a project reference doesn't pass analyzers on:

```xml
<ProjectReference Include="path/to/D20Tek.Vertically.Generators.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
```

## Registering Every Slice: RegisterSlices

Declare a static partial extension method on `IVerticallyBuilder` and mark it `[RegisterSlices]`. The generator writes its body.

```csharp
using D20Tek.Vertically;
using D20Tek.Vertically.Registration;

public static partial class ApplicationSlices
{
    [RegisterSlices]
    public static partial IVerticallyBuilder AddApplicationSlices(this IVerticallyBuilder builder);
}

builder.Services.AddVertically(v =>
{
    v.AddApplicationSlices();
    v.Behaviors.AddLogging()
               .AddValidation()
               .AddExceptionToResult();
});
```

The generated body looks like this:

```csharp
partial class ApplicationSlices
{
    [global::System.CodeDom.Compiler.GeneratedCode("D20Tek.Vertically.Generators", "0.10.0.0")]
    public static partial global::D20Tek.Vertically.Registration.IVerticallyBuilder AddApplicationSlices(this global::D20Tek.Vertically.Registration.IVerticallyBuilder @builder)
    {
        global::D20Tek.Vertically.Registration.GeneratedRegistrations.Run(@builder.Handlers, static handlers =>
        {
            handlers.AddFeature<global::MyApp.Features.CreateProduct>();
            handlers.AddFeature<global::MyApp.Features.GetProductById>();
            handlers.AddQueryHandler<global::MyApp.Reports.CountProducts.Handler, global::MyApp.Reports.CountProducts.Query, int>();
        });
        return @builder;
    }
}
```

**The method's shape.** It must be a `static partial` method with no body, it can't be generic, and it must take a single `IVerticallyBuilder` parameter and return that type. You choose its name, its accessibility, and whether it is an extension method. Its containing types must be `partial` and can't be generic. A method with the wrong shape is not implemented, and VERT007 says why.

The method must return the builder. C# removes calls to a `void` partial method that has no implementation, so with a `void` method, a build where the generator didn't run would make every registration disappear without an error. With a return type, an unimplemented method is error CS8795.

**What it registers.** Features come first, each through `AddFeature<TFeature>()`, followed by the handlers and validators that no feature contains. A class with several contracts gets one call per contract. Each group is sorted by full type name, so the output is the same on every machine. Types nested in a feature are left to that feature's `Register`.

**Registering one area.** Pass a namespace to limit the method to that namespace and the namespaces below it. This suits applications split into modules:

```csharp
[RegisterSlices(Namespace = "MyApp.Features.Issues")]
internal static partial IVerticallyBuilder AddIssueSlices(this IVerticallyBuilder builder);
```

Overlapping methods are safe. Each feature type runs its `Register` once per `AddVertically` call, however many methods (or scans) add it, and registering the same handler twice is ignored. So you can call an area method and the whole-project method together, or call a generated method and `RegisterFromAssembly` together.

**Registration source.** Handlers and validators the method registers directly are reported as `RegistrationSource.Generated` in `IVerticallyBuilder.HandlerRegistrations`. Those a feature registers are reported as `Feature`.

## Generated Register for Partial Features

Make a feature `partial` and leave out `Register`. The generator writes it, registering every concrete handler and validator nested in the feature:

```csharp
public sealed partial class CreateIssue : IFeature
{
    public sealed record Command(string Title) : ICommand<IssueResponse>;

    private sealed class Validator : IValidator<Command> { /* ... */ }

    private sealed class Handler(IIssueDbContext db) : ICommandHandler<Command, IssueResponse> { /* ... */ }
}
```

The generated `Register` sits inside the class, so the nested types can be `private`. It runs whether the feature is added by a `[RegisterSlices]` method, `AddFeature<TFeature>()`, or assembly scanning.

The rules:

- The opt-in is `partial` with no `Register` method. A feature that writes its own `Register` is never changed, so keep one when the feature needs more than registration, such as `builder.ForCommand<Command>().AddTiming()`.
- The class must name `IFeature` in its own base list.
- Every type that contains the feature must be `partial` too. Otherwise nothing is generated, and VERT012 explains the resulting CS0535 error.
- Handlers and validators are found at any depth, except inside a nested feature (which registers its own) or inside an excluded or generic nested type.
- A nested type the generated method can't access, such as a private class inside a private nested class, is left out and reported as VERT005.
- Generic and abstract partial features also get a `Register`, so they compile. `[ExcludeFromRegistration]` on the feature itself doesn't stop it either: the class needs the method to compile, and exclusion only keeps the feature out of discovery.
- A feature with nothing to register gets an empty `Register` and VERT008.

## Keeping Types Out: ExcludeFromRegistration

Mark a feature, handler, or validator `[ExcludeFromRegistration]` to keep it out of discovery. Generated registration and `RegisterFromAssembly` both skip the class and every type nested in it. Explicit calls such as `AddFeature<TFeature>()`, or a call inside a hand-written `Register`, still register it.

Use it for alternative handlers kept in the same project, which would otherwise be two handlers for one request (VERT001), and for types you register by hand on purpose.

## Open Generic Behaviors: RegisterBehavior

`Behaviors.Add(typeof(RetryBehavior<,>))` closes the behavior for each handler with `MakeGenericType` at startup, so it isn't trim- or AOT-safe. A `[RegisterBehavior]` method does the same work at compile time:

```csharp
public static partial class ApplicationBehaviors
{
    [RegisterBehavior(typeof(RetryBehavior<,>))]
    public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);
}

builder.Services.AddVertically(v =>
{
    v.AddApplicationSlices();
    v.Behaviors.AddLogging()
               .AddRetry()          // order is still the call order
               .AddValidation();
});
```

The generator closes the behavior over the request and result of every handler in the project and passes the closed forms to `GeneratedRegistrations.AddBehavior`:

```csharp
global::D20Tek.Vertically.Registration.GeneratedRegistrations.AddBehavior(@behaviors, typeof(global::MyApp.RetryBehavior<,>), static map => map
    .Add<global::MyApp.RetryBehavior<global::MyApp.Features.CreateProduct.Command, global::MyApp.ProductResponse>, global::MyApp.Features.CreateProduct.Command, global::MyApp.ProductResponse>()
    .Skip<global::MyApp.Reports.CountProducts.Query, int>());
```

**The method's shape** follows the `[RegisterSlices]` rules, with `IBehaviorRegistrationBuilder` as the parameter and return type.

**The behavior type** must be a non-abstract open generic class with two type parameters, such as `typeof(RetryBehavior<,>)`, that implements `IPipelineBehavior<TRequest, TResult>` with its own type parameters in that order. It can't be nested in a generic type. Anything else is VERT007.

**Which requests it covers.** Every request and result pair named by a concrete, non-excluded handler in the project, including handlers nested in features, private handlers, and handlers that only inherit their contract. If generated code can't name a pair's request or result type, the pair is left out and VERT002 or VERT011 reports the handler.

**Constraints.** If the behavior's generic constraints exclude a request, the generator emits `Skip` for it and the behavior doesn't run for that handler. A behavior declared `where TRequest : ICommand<TResult>` therefore applies to every command and skips every query. With `Add(Type)` such a behavior throws at startup when it meets a query, so **a command-only behavior can be global only through `[RegisterBehavior]`**. This is the one deliberate difference between the two paths.

**Behaviors shared by several projects.** Each project that declares handlers declares its own `[RegisterBehavior]` method for the behavior, and the host calls all of them. Calls for the same behavior merge: the first call fixes its position in the pipeline, and later calls only add requests. A handler whose request has no generated form makes `AddVertically` throw, naming the behavior, the request, and the fix. It is never skipped quietly, because the missing behavior could be one the application depends on, such as authorization.

**Mixing with the reflection form.** If the same open generic is also added with `Add(Type)`, or is a built-in behavior added with its own method, that version covers every request and wins, keeping the position of whichever call came first.

**Placement and lifetime.** The behavior's identity is still its open generic type, so `InsertBefore(typeof(RetryBehavior<,>))` works in a per-handler scope. Behaviors are singletons unless they implement `IScopedBehavior`, as with every other registration path.

## How Generated Registration Matches Assembly Scanning

A `[RegisterSlices]` method for the whole project registers the same services as `RegisterFromAssembly` for that project, except where this table says otherwise.

| Case | `RegisterFromAssembly` | Generated |
|---|---|---|
| Concrete feature | Created, and `Register` is called | Same, through `AddFeature<TFeature>()` |
| Type nested in a feature | Left to the feature | Same |
| Loose handler or validator | Registered | Same |
| Abstract type, or open generic at any level | Skipped | Same |
| `[ExcludeFromRegistration]` | Skipped | Same |
| Two handlers for one request | Throws at startup | VERT001 at build; still throws at startup |
| Private or file-local loose handler | Registered | Not possible; VERT002 |
| Contract only inherited from a base class | Registered | Not found; VERT003 |
| Feature that only inherits `IFeature` | Run | Not found; VERT003 |
| Obsolete type, or a contract that names one | Registered | Left out; VERT011 |
| Reported source | `Scan` | `Generated`, or `Feature` for types a feature registers |
| Order | Metadata order | Ordinal by name |

The order isn't observable in the resulting services, because the behaviors a feature adds apply only to its own requests.

## Diagnostics

All IDs use the category `Vertically`. Except for VERT010, they are reported only in projects that [opt in](#turning-it-on) to generated registration. Warnings break builds that use `TreatWarningsAsErrors`; configure severities in `.editorconfig` as for any analyzer.

| ID | Severity | Reports | Fix |
|---|---|---|---|
| VERT001 | Warning | Two handlers implement the same request and result. Registration throws at startup. | Remove one, or mark the alternatives `[ExcludeFromRegistration]`. |
| VERT002 | Warning | Generated code can't name a loose handler or validator, or a request or result a `[RegisterBehavior]` map needs, because it is private or file-local. | Make the types internal or public, or exclude the type. |
| VERT003 | Warning | A feature, handler, or validator only inherits its contract, so `[RegisterSlices]` doesn't find it. | Repeat the interface in the class's own base list. |
| VERT004 | Error | A feature has no public parameterless constructor, so no registration path can create it. | Add the constructor. |
| VERT005 | Warning | A handler or validator nested in a feature is never registered: a hand-written `Register` doesn't mention it, or the generated one can't access it. | Register it, make it accessible, or exclude it. |
| VERT006 | Info | A command or query has no handler in this project. | Usually expected when handlers live in another project. |
| VERT007 | Error | A `[RegisterSlices]` or `[RegisterBehavior]` method, or its behavior type, has the wrong shape, so it isn't implemented. | Follow the reason in the message. |
| VERT008 | Warning | A partial feature with a generated `Register` has no nested handlers or validators. | Add them, or write `Register` by hand. |
| VERT009 | Warning | A `[RegisterSlices]` namespace filter matches nothing the method can register. | Correct the namespace. |
| VERT010 | Info | `RegisterFromAssembly` scans this project (`typeof(T).Assembly`), or `Behaviors.Add(typeof(X<,>))` adds a behavior the generator could close. Reported whether or not the project opts in. | Use a `[RegisterSlices]` or `[RegisterBehavior]` method. |
| VERT011 | Warning | A slice type, or a type its contract names, is `[Obsolete]`, so generated registration leaves it out rather than produce obsolete warnings in generated code. | Register it by hand, or exclude it. |
| VERT012 | Warning | A partial feature with no `Register` is nested in a type that isn't `partial`, so `Register` can't be generated. | Make the containing types `partial`. |

VERT002, VERT003, VERT009, and VERT011 only apply in projects that declare a `[RegisterSlices]` or `[RegisterBehavior]` method, and for `[RegisterSlices]` only to types inside its namespace. VERT001 to VERT006, VERT009, and VERT011 need the whole project, or wait until it is known whether the project opts in, so they appear on build and with full solution analysis in the IDE rather than as you type.
