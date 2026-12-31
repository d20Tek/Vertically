using System.ComponentModel;

namespace D20Tek.Vertically.Registration;

/// <summary>
/// Support for code emitted by the D20Tek.Vertically.Generators source generator. Not intended
/// to be called directly.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedRegistrations
{
    /// <summary>
    /// Runs generated handler and validator registrations, tagging them with
    /// <see cref="RegistrationSource.Generated"/>. Registrations made while a feature is
    /// registering keep <see cref="RegistrationSource.Feature"/>, and features added inside the
    /// callback tag their own registrations as <see cref="RegistrationSource.Feature"/>.
    /// </summary>
    /// <param name="handlers">The handler registration builder to register into.</param>
    /// <param name="register">The generated registrations.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="handlers"/> or <paramref name="register"/> is <see langword="null"/>.
    /// </exception>
    public static void Run(IHandlerRegistrationBuilder handlers, Action<IHandlerRegistrationBuilder> register)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(register);

        if (handlers is HandlerRegistrationBuilder builder)
        {
            builder.RunGenerated(register);
        }
        else
        {
            register(handlers);
        }
    }

    /// <summary>
    /// Adds an open generic behavior as a global behavior, using the closed forms in a map the
    /// generator built at compile time instead of <see cref="Type.MakeGenericType(Type[])"/>. Calls
    /// for the same behavior merge their maps, and the first call fixes the behavior's position.
    /// </summary>
    /// <param name="behaviors">The behavior registration builder supplied by <c>AddVertically</c>.</param>
    /// <param name="openGenericBehaviorType">The open generic behavior definition.</param>
    /// <param name="configure">Fills the map with one entry per request and result pair.</param>
    /// <exception cref="ArgumentNullException">Thrown when any argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="behaviors"/> is not the builder <c>AddVertically</c> supplies.
    /// </exception>
    public static void AddBehavior(
        IBehaviorRegistrationBuilder behaviors,
        Type openGenericBehaviorType,
        Action<GeneratedBehaviorMap> configure)
    {
        ArgumentNullException.ThrowIfNull(behaviors);
        ArgumentNullException.ThrowIfNull(openGenericBehaviorType);
        ArgumentNullException.ThrowIfNull(configure);

        if (behaviors is not BehaviorRegistrationBuilder builder)
        {
            throw new ArgumentException(
                "Generated behaviors can only be added to the builder that AddVertically supplies.",
                nameof(behaviors));
        }

        var map = new GeneratedBehaviorMap();
        configure(map);
        builder.AddGenerated(openGenericBehaviorType, map);
    }
}
