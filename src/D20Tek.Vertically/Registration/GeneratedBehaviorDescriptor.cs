namespace D20Tek.Vertically.Registration;

/// <summary>
/// Descriptor for an open generic behavior added by a generated <c>[RegisterBehavior]</c> method.
/// Its <see cref="Identity"/> is the open generic definition, so placement anchors work as they do
/// for <c>Add(Type)</c>, but each closed form comes from a map built at compile time instead of
/// <see cref="Type.MakeGenericType(Type[])"/>. Maps from several projects merge into one descriptor.
/// </summary>
/// <param name="openGenericBehaviorType">The open generic behavior definition.</param>
internal sealed class GeneratedBehaviorDescriptor(Type openGenericBehaviorType) : BehaviorDescriptor
{
    private readonly Dictionary<(Type Request, Type Result), GeneratedBehaviorBinder?> _binders = [];

    public override Type Identity { get; } = openGenericBehaviorType;

    public void Merge(GeneratedBehaviorMap map)
    {
        foreach (var (key, binder) in map.Binders)
        {
            _binders[key] = binder;
        }
    }

    /// <summary>
    /// Returns the generated form for the pair, or <see langword="null"/> when the behavior's
    /// constraints exclude it. A pair with no entry throws rather than skipping the behavior quietly,
    /// because the missing behavior could be one the application depends on, such as authorization.
    /// </summary>
    public override Func<IServiceProvider, IPipelineBehavior<TRequest, TResult>>? Bind<TRequest, TResult>(
        IServiceCollection services)
    {
        if (!_binders.TryGetValue((typeof(TRequest), typeof(TResult)), out var binder))
        {
            throw new InvalidOperationException(
                $"Behavior '{Identity}' has no generated form for request '{typeof(TRequest)}' with result " +
                $"'{typeof(TResult)}'. Declare a [RegisterBehavior] method for this behavior in the project " +
                "that declares the request's handler, and call it when adding behaviors.");
        }

        return binder is null ? null : ((GeneratedBehaviorBinder<TRequest, TResult>)binder).Bind(services);
    }
}
