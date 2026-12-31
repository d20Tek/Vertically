# D20Tek.Vertically.Generators

Compile-time registration for [D20Tek.Vertically](https://www.nuget.org/packages/D20Tek.Vertically).
The generated code calls the same typed registration methods you would write by hand, so it needs no
reflection and produces no trim or AOT warnings.

Install it next to `D20Tek.Vertically`, using the same version, in every project that declares slices:

```shell
dotnet add package D20Tek.Vertically
dotnet add package D20Tek.Vertically.Generators
```

## Register every slice in the project

Declare a partial method and the generator fills it in:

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

To register one area only, use `[RegisterSlices(Namespace = "MyApp.Features.Issues")]`.

## Drop `Register` from a feature

Make the feature `partial` and leave out `Register`. The generator writes it, registering every
handler and validator nested in the feature, including private ones:

```csharp
public sealed partial class CreateIssue : IFeature
{
    public sealed record Command(string Title) : ICommand<IssueResponse>;
    private sealed class Validator : IValidator<Command> { /* ... */ }
    private sealed class Handler(IIssueDbContext db) : ICommandHandler<Command, IssueResponse> { /* ... */ }
}
```

A feature with its own `Register` is left alone.

## Add an open generic behavior without reflection

`Behaviors.Add(typeof(RetryBehavior<,>))` closes the behavior with `MakeGenericType` at startup. Declare a
`[RegisterBehavior]` method instead, and the generator closes it over every request in the project at
build time:

```csharp
[RegisterBehavior(typeof(RetryBehavior<,>))]
public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);

builder.Behaviors.AddLogging().AddRetry().AddValidation();   // order is still the call order
```

Requests the behavior's generic constraints exclude are skipped, so a behavior constrained to commands
can be added globally. When handlers live in several projects, declare the method in each one and call
them all; a request with no generated form throws at startup.

## Diagnostics

The package also includes an analyzer that reports slices registration would miss or reject: two
handlers for one request, types too private or obsolete to register, contracts that are only inherited,
features without a public parameterless constructor, nested types a `Register` method never registers,
misdeclared `[RegisterSlices]` and `[RegisterBehavior]` methods, and reflection-based registration a
generated method could replace. The IDs are `VERT001` to `VERT012`.

To keep a type out of registration, mark it `[ExcludeFromRegistration]`.

Full documentation: [Source Generation](https://github.com/d20Tek/Vertically/blob/main/docs/source-generation.md).
