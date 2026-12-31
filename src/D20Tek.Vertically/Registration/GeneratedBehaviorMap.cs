using System.ComponentModel;

namespace D20Tek.Vertically.Registration;

/// <summary>
/// The closed forms of one open generic behavior, one per request and result pair. Filled by code
/// the D20Tek.Vertically.Generators source generator emits. Not intended to be used directly.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedBehaviorMap
{
    internal Dictionary<(Type Request, Type Result), GeneratedBehaviorBinder?> Binders { get; } = [];

    /// <summary>Applies <typeparamref name="TBehavior"/> to handlers of this request and result.</summary>
    /// <typeparam name="TBehavior">The behavior closed over <typeparamref name="TRequest"/> and <typeparamref name="TResult"/>.</typeparam>
    /// <typeparam name="TRequest">The command or query type.</typeparam>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <returns>This map, for chaining.</returns>
    public GeneratedBehaviorMap Add<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TBehavior,
        TRequest,
        TResult>()
        where TBehavior : class, IPipelineBehavior<TRequest, TResult>
        where TRequest : notnull
        where TResult : notnull
    {
        Binders[(typeof(TRequest), typeof(TResult))] = new GeneratedBehaviorBinder<TBehavior, TRequest, TResult>();
        return this;
    }

    /// <summary>
    /// Records that the behavior's generic constraints exclude this request and result, so the
    /// behavior is skipped for its handler.
    /// </summary>
    /// <typeparam name="TRequest">The command or query type.</typeparam>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <returns>This map, for chaining.</returns>
    public GeneratedBehaviorMap Skip<TRequest, TResult>()
        where TRequest : notnull
        where TResult : notnull
    {
        Binders[(typeof(TRequest), typeof(TResult))] = null;
        return this;
    }
}

/// <summary>Registers one closed form of a generated behavior.</summary>
internal abstract class GeneratedBehaviorBinder;

/// <summary>Registers one closed form of a generated behavior for a known request and result.</summary>
internal abstract class GeneratedBehaviorBinder<TRequest, TResult> : GeneratedBehaviorBinder
    where TRequest : notnull
    where TResult : notnull
{
    public abstract Func<IServiceProvider, IPipelineBehavior<TRequest, TResult>> Bind(IServiceCollection services);
}

/// <summary>Registers <typeparamref name="TBehavior"/> without reflection.</summary>
internal sealed class GeneratedBehaviorBinder<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TBehavior,
    TRequest,
    TResult> : GeneratedBehaviorBinder<TRequest, TResult>
    where TBehavior : class, IPipelineBehavior<TRequest, TResult>
    where TRequest : notnull
    where TResult : notnull
{
    public override Func<IServiceProvider, IPipelineBehavior<TRequest, TResult>> Bind(IServiceCollection services) =>
        BehaviorDescriptor.RegisterBehavior<TBehavior, TRequest, TResult>(services);
}
