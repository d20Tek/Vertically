using D20Tek.Vertically.Pipeline;

namespace D20Tek.Vertically.Generators.Tests.Parity;

/// <summary>Records which behaviors ran, for the generated behavior tests.</summary>
public sealed class ParityBehaviorLog
{
    public List<string> Entries { get; } = [];
}

/// <summary>An open generic behavior with no constraints, added through a generated method.</summary>
public sealed class ParityTrace<TRequest, TResult>(ParityBehaviorLog log) : IPipelineBehavior<TRequest, TResult>
    where TRequest : notnull
    where TResult : notnull
{
    public Task<Result<TResult>> HandleAsync(
        TRequest request,
        RequestHandlerDelegate<TResult> next,
        CancellationToken cancellationToken = default)
    {
        log.Entries.Add($"trace:{typeof(TRequest).Name}");
        return next();
    }
}

/// <summary>A behavior constrained to commands, so the generated map skips queries.</summary>
public sealed class ParityCommandAudit<TRequest, TResult>(ParityBehaviorLog log) : IPipelineBehavior<TRequest, TResult>
    where TRequest : ICommand<TResult>
    where TResult : notnull
{
    public Task<Result<TResult>> HandleAsync(
        TRequest request,
        RequestHandlerDelegate<TResult> next,
        CancellationToken cancellationToken = default)
    {
        log.Entries.Add($"audit:{typeof(TRequest).Name}");
        return next();
    }
}

public static partial class ParitySlices
{
    [RegisterBehavior(typeof(ParityTrace<,>))]
    public static partial IBehaviorRegistrationBuilder AddParityTrace(this IBehaviorRegistrationBuilder behaviors);

    [RegisterBehavior(typeof(ParityCommandAudit<,>))]
    public static partial IBehaviorRegistrationBuilder AddParityCommandAudit(this IBehaviorRegistrationBuilder behaviors);
}
