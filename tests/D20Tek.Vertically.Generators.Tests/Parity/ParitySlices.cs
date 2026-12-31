namespace D20Tek.Vertically.Generators.Tests.Parity;

/// <summary>
/// Generated registration methods for the slices in this namespace. This test assembly holds no
/// other slice types, so scanning it and calling these methods must register the same services.
/// </summary>
public static partial class ParitySlices
{
    public const string AreaNamespace = "D20Tek.Vertically.Generators.Tests.Parity.Widgets";

    [RegisterSlices]
    public static partial IVerticallyBuilder AddParitySlices(this IVerticallyBuilder builder);

    [RegisterSlices(Namespace = AreaNamespace)]
    public static partial IVerticallyBuilder AddWidgetSlices(this IVerticallyBuilder builder);
}
