namespace D20Tek.Vertically;

/// <summary>
/// Marks a static partial extension method on <see cref="Registration.IVerticallyBuilder"/> whose
/// body the D20Tek.Vertically.Generators package writes at compile time. The generated body
/// registers the features, handlers, and validators declared in the project with the typed,
/// trim- and AOT-compatible registration methods.
/// </summary>
/// <remarks>
/// The method must return the builder it receives. Without the generator package installed, the
/// compiler reports the partial method as having no implementation instead of silently dropping
/// the registrations.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegisterSlicesAttribute : Attribute
{
    /// <summary>
    /// Limits the method to slices declared in this namespace and the namespaces below it.
    /// When <see langword="null"/>, the method registers every slice in the project.
    /// </summary>
    public string? Namespace { get; init; }
}
