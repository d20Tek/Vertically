using D20Tek.Vertically;
using D20Tek.Vertically.Registration;

namespace AotCli;

/// <summary>Registers every slice in this project, and the project's custom behavior.</summary>
public static partial class AotCliSlices
{
    /// <summary>
    /// Implemented by the source generator that ships in D20Tek.Vertically, with one typed
    /// <c>AddFeature&lt;TFeature&gt;()</c> call per feature, so it is trim- and native AOT-compatible.
    /// <see cref="PrintMessage"/> keeps its hand-written <c>Register</c> because it adds a
    /// per-handler behavior; <see cref="CountWords"/> gets a generated one.
    /// </summary>
    [RegisterSlices]
    public static partial IVerticallyBuilder AddAotCliSlices(this IVerticallyBuilder builder);

    /// <summary>
    /// Adds <see cref="AuditBehavior{TRequest, TResult}"/> as a global behavior. The generator closes
    /// it over each request in this project at build time, so no <c>MakeGenericType</c> runs.
    /// </summary>
    [RegisterBehavior(typeof(AuditBehavior<,>))]
    public static partial IBehaviorRegistrationBuilder AddAudit(this IBehaviorRegistrationBuilder behaviors);
}
