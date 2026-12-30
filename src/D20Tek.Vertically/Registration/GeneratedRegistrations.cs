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
}
