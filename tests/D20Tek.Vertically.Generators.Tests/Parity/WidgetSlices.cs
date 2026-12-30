namespace D20Tek.Vertically.Generators.Tests.Parity.Widgets;

/// <summary>Feature with a hand-written <c>Register</c> that adds a per-handler behavior.</summary>
[ExcludeFromCodeCoverage]
public sealed class CreateWidget : IFeature
{
    public void Register(IVerticallyBuilder builder)
    {
        builder.Handlers.AddCommandHandler<Handler, Command, Guid>().AddValidator<Validator>();
        builder.ForCommand<Command>().AddTiming();
    }

    public sealed record Command(string Name) : ICommand<Guid>;

    public sealed class Validator : IValidator<Command>
    {
        public ValidationErrors Validate(Command input) => ValidationErrors.Create();
    }

    public sealed class Handler : ICommandHandler<Command, Guid>
    {
        public Task<Result<Guid>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<Guid>.Success(Guid.NewGuid()));
    }
}

/// <summary>Feature whose nested handler is private; only its own <c>Register</c> can name it.</summary>
[ExcludeFromCodeCoverage]
public sealed class RenameWidget : IFeature
{
    public void Register(IVerticallyBuilder builder) =>
        builder.Handlers.AddCommandHandler<Handler, Command, string>();

    public sealed record Command(Guid Id, string Name) : ICommand<string>;

    private sealed class Handler : ICommandHandler<Command, string>
    {
        public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string>.Success(command.Name));
    }
}

/// <summary>A feature nested in a plain container, and a feature nested in another feature.</summary>
[ExcludeFromCodeCoverage]
public static class WidgetAdmin
{
    public sealed class ResetWidgets : IFeature
    {
        public void Register(IVerticallyBuilder builder) =>
            builder.Handlers.AddCommandHandler<Handler, Command, int>().AddFeature<Audit>();

        public sealed record Command : ICommand<int>;

        public sealed class Handler : ICommandHandler<Command, int>
        {
            public Task<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                Task.FromResult(Result<int>.Success(0));
        }

        public sealed class Audit : IFeature
        {
            public void Register(IVerticallyBuilder builder) =>
                builder.Handlers.AddQueryHandler<Handler, Query, int>();

            public sealed record Query : IQuery<int>;

            public sealed class Handler : IQueryHandler<Query, int>
            {
                public Task<Result<int>> HandleAsync(Query query, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Result<int>.Success(0));
            }
        }
    }
}

/// <summary>A slice that is not a feature: loose handler and validator.</summary>
[ExcludeFromCodeCoverage]
public static class CountWidgets
{
    public sealed record Query(string? Prefix) : IQuery<int>;

    internal sealed class Handler : IQueryHandler<Query, int>
    {
        public Task<Result<int>> HandleAsync(Query query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<int>.Success(0));
    }

    internal sealed class Validator : IAsyncValidator<Query>
    {
        public Task<ValidationErrors> ValidateAsync(Query input, CancellationToken cancellationToken = default) =>
            Task.FromResult(ValidationErrors.Create());
    }
}

/// <summary>
/// Abstract feature: the scan doesn't run it, so its nested handler is a loose type for both paths.
/// </summary>
[ExcludeFromCodeCoverage]
public abstract class WidgetFeatureBase : IFeature
{
    public abstract void Register(IVerticallyBuilder builder);

    public sealed record SharedQuery : IQuery<int>;

    public sealed class SharedHandler : IQueryHandler<SharedQuery, int>
    {
        public Task<Result<int>> HandleAsync(SharedQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<int>.Success(0));
    }
}

/// <summary>A struct container is not a feature, so its nested handler is a loose type.</summary>
[ExcludeFromCodeCoverage]
public struct WidgetDefaults
{
    public sealed record Query : IQuery<int>;

    public sealed class Handler : IQueryHandler<Query, int>
    {
        public Task<Result<int>> HandleAsync(Query query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<int>.Success(0));
    }
}

/// <summary>Partial feature: the generator writes <c>Register</c>, so its handler and validator can be private.</summary>
[ExcludeFromCodeCoverage]
public sealed partial class ArchiveWidget : IFeature
{
    public sealed record Command(Guid Id) : ICommand<bool>;

    private sealed class Validator : IValidator<Command>
    {
        public ValidationErrors Validate(Command input) => ValidationErrors.Create();
    }

    private sealed class Handler : ICommandHandler<Command, bool>
    {
        public Task<Result<bool>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<bool>.Success(true));
    }
}
