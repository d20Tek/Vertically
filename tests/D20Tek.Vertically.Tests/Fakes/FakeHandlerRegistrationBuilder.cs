namespace D20Tek.Vertically.Tests.Fakes;

/// <summary>
/// <see cref="IHandlerRegistrationBuilder"/> stand-in that is not the internal
/// <c>HandlerRegistrationBuilder</c>, used to verify that generated registration falls back to
/// running the callback directly against other implementations.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class FakeHandlerRegistrationBuilder : IHandlerRegistrationBuilder
{
    public IHandlerRegistrationBuilder AddCommandHandler<THandler>() where THandler : class =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder AddCommandHandler<THandler, TCommand, TResult>()
        where THandler : class, ICommandHandler<TCommand, TResult>
        where TCommand : ICommand<TResult>
        where TResult : notnull =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder AddQueryHandler<THandler>() where THandler : class =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder AddQueryHandler<THandler, TQuery, TResult>()
        where THandler : class, IQueryHandler<TQuery, TResult>
        where TQuery : IQuery<TResult>
        where TResult : notnull =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder AddValidator<TValidator>() where TValidator : class =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder AddFeature<TFeature>() where TFeature : IFeature, new() =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder RegisterFromAssembly(Assembly assembly) =>
        throw new NotSupportedException();

    public IHandlerRegistrationBuilder RegisterFromAssemblies(params Assembly[] assemblies) =>
        throw new NotSupportedException();
}
