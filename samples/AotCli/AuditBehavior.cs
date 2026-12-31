using D20Tek.Functional;
using D20Tek.Vertically;
using D20Tek.Vertically.Pipeline;

namespace AotCli;

/// <summary>
/// Custom open generic behavior, added through the generated <see cref="AotCliSlices.AddAudit"/>
/// instead of <c>Add(typeof(AuditBehavior&lt;,&gt;))</c>, which would need reflection. Its constraint
/// limits it to commands: the generated method skips queries, so it applies to
/// <see cref="PrintMessage"/> and not to <see cref="CountWords"/>.
/// </summary>
public sealed class AuditBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : ICommand<TResult>
    where TResult : notnull
{
    public async Task<Result<TResult>> HandleAsync(
        TRequest request,
        RequestHandlerDelegate<TResult> next,
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"[audit] {typeof(TRequest).Name} started");
        var result = await next().ConfigureAwait(false);
        Console.WriteLine($"[audit] {typeof(TRequest).Name} finished");
        return result;
    }
}
