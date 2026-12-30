namespace D20Tek.Vertically.Tests.Fakes;

/// <summary>Command handled only by <see cref="ExcludedCommandHandler"/>.</summary>
[ExcludeFromCodeCoverage]
public sealed record ExcludedCommand(string Value) : ICommand<string>;

/// <summary>Loose handler that assembly scanning must skip.</summary>
[ExcludeFromCodeCoverage]
[ExcludeFromRegistration]
public sealed class ExcludedCommandHandler : ICommandHandler<ExcludedCommand, string>
{
    public Task<Result<string>> HandleAsync(ExcludedCommand command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<string>.Success(command.Value));
}

/// <summary>
/// Excluded static slice container. The nested handler and validator are not marked themselves,
/// so scanning must skip them because of the containing class.
/// </summary>
[ExcludeFromCodeCoverage]
[ExcludeFromRegistration]
public static class ExcludedSlice
{
    public sealed record Command(string Value) : ICommand<string>;

    public sealed class Validator : IValidator<Command>
    {
        public ValidationErrors Validate(Command input) => ValidationErrors.Create();
    }

    public sealed class Handler : ICommandHandler<Command, string>
    {
        public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string>.Success(command.Value));
    }
}

/// <summary>
/// Feature that adds a per-handler behavior, used to verify that a feature type runs once per
/// builder. Excluded so assembly scanning of the test assembly doesn't run it.
/// </summary>
[ExcludeFromCodeCoverage]
[ExcludeFromRegistration]
public sealed class RepeatedFeature : IFeature
{
    public void Register(IVerticallyBuilder builder)
    {
        builder.Handlers.AddCommandHandler<Handler, Command, string>();
        builder.ForCommand<Command>().AddTiming();
    }

    public sealed record Command(string Value) : ICommand<string>;

    public sealed class Handler : ICommandHandler<Command, string>
    {
        public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string>.Success(command.Value));
    }
}

/// <summary>Feature whose <c>Register</c> calls generated registration code.</summary>
[ExcludeFromCodeCoverage]
[ExcludeFromRegistration]
public sealed class GeneratedCallingFeature : IFeature
{
    public void Register(IVerticallyBuilder builder) =>
        GeneratedRegistrations.Run(builder.Handlers, static handlers =>
            handlers.AddCommandHandler<Handler, Command, string>());

    public sealed record Command(string Value) : ICommand<string>;

    public sealed class Handler : ICommandHandler<Command, string>
    {
        public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string>.Success(command.Value));
    }
}
