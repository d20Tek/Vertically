namespace D20Tek.Vertically;

/// <summary>
/// Keeps a feature, handler, or validator out of discovery. Assembly scanning and generated
/// registration both skip the marked class and every type nested inside it. Explicit
/// registration, such as <see cref="Registration.IHandlerRegistrationBuilder.AddFeature{TFeature}"/>
/// or a call inside a feature's <see cref="IFeature.Register"/> method, still registers it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExcludeFromRegistrationAttribute : Attribute;
