namespace D20Tek.Vertically;

/// <summary>
/// Marks a static partial extension method on <see cref="Registration.IBehaviorRegistrationBuilder"/>
/// whose body the D20Tek.Vertically.Generators package writes at compile time. The generated body
/// adds the open generic behavior as a global behavior, closed at build time for every command and
/// query handler declared in the project, so it needs no <see cref="Type.MakeGenericType(Type[])"/>
/// and is trim- and AOT-compatible.
/// </summary>
/// <remarks>
/// The method must return the builder it receives. Requests the behavior's generic constraints
/// exclude are skipped, so a behavior constrained to commands can be added globally. A request with
/// no generated form, such as one handled in a project that doesn't declare the method, throws when
/// the handlers are built.
/// </remarks>
/// <param name="openGenericBehaviorType">
/// The open generic behavior, such as <c>typeof(RetryBehavior&lt;,&gt;)</c>. It must be a non-abstract
/// class that implements <see cref="Pipeline.IPipelineBehavior{TRequest, TResult}"/> with its own two
/// type parameters, in that order.
/// </param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegisterBehaviorAttribute(Type openGenericBehaviorType) : Attribute
{
    /// <summary>The open generic behavior the generated method adds.</summary>
    public Type OpenGenericBehaviorType { get; } = openGenericBehaviorType;
}
