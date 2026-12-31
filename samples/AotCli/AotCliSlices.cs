using D20Tek.Vertically;
using D20Tek.Vertically.Registration;

namespace AotCli;

/// <summary>Registers every slice in this project.</summary>
public static partial class AotCliSlices
{
    /// <summary>
    /// Implemented by the D20Tek.Vertically.Generators source generator with one typed
    /// <c>AddFeature&lt;TFeature&gt;()</c> call per feature, so it is trim- and native AOT-compatible.
    /// <see cref="PrintMessage"/> keeps its hand-written <c>Register</c> because it adds a
    /// per-handler behavior; <see cref="CountWords"/> gets a generated one.
    /// </summary>
    [RegisterSlices]
    public static partial IVerticallyBuilder AddAotCliSlices(this IVerticallyBuilder builder);
}
