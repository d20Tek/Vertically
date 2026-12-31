namespace D20Tek.Vertically.Generators.Tests.Infrastructure;

/// <summary>Builds service collections through Vertically and describes them for comparison.</summary>
internal static class Registrations
{
    public static (string[] Services, string[] Handlers, string[] Validators) Build(Action<IVerticallyBuilder> configure)
    {
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;
        services.AddVertically(builder =>
        {
            configure(builder);
            captured = builder;
        });

        return (
            [.. services.Select(DescribeService).Order(StringComparer.Ordinal)],
            [.. captured!.HandlerRegistrations
                .Select(r => $"{r.ServiceType} -> {r.ImplementationType} ({r.RequestType}, {r.ResultType}, command: {r.IsCommand}) [{r.Source}]")
                .Order(StringComparer.Ordinal)],
            [.. captured.ValidatorRegistrations
                .Select(r => $"{r.ServiceType} -> {r.ImplementationType} [{r.Source}]")
                .Order(StringComparer.Ordinal)]);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Tests compare against reflection scanning on purpose.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Tests compare against reflection scanning on purpose.")]
    public static void Scan(IVerticallyBuilder builder, Assembly assembly) =>
        builder.Handlers.RegisterFromAssembly(assembly);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Tests compare against the reflection form on purpose.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Tests compare against the reflection form on purpose.")]
    [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "Tests compare against the reflection form on purpose.")]
    public static void AddOpenGeneric(IVerticallyBuilder builder, Type openGenericBehaviorType) =>
        builder.Behaviors.Add(openGenericBehaviorType);

    /// <summary>Scan reports <c>Scan</c> for loose types where the generator reports <c>Generated</c>.</summary>
    public static string[] AsGenerated(string[] scanned) =>
        [.. scanned.Select(r => r.Replace($"[{RegistrationSource.Scan}]", $"[{RegistrationSource.Generated}]")).Order(StringComparer.Ordinal)];

    /// <summary>Calls a generated registration method loaded from an in-memory assembly.</summary>
    public static void Invoke(Assembly assembly, string typeName, string methodName, object builder)
    {
        var method = assembly.GetType(typeName, throwOnError: true)!
            .GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        try
        {
            method.Invoke(null, [builder]);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

    [ExcludeFromCodeCoverage]
    private static string DescribeService(ServiceDescriptor descriptor)
    {
        var implementation = descriptor.ImplementationType?.ToString()
            ?? (descriptor.ImplementationFactory is not null ? "factory" : descriptor.ImplementationInstance?.GetType().ToString());
        return $"{descriptor.ServiceType} -> {implementation} ({descriptor.Lifetime})";
    }
}
