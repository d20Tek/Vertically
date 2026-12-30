using D20Tek.Vertically.Generators.Models;

namespace D20Tek.Vertically.Generators.Emit;

/// <summary>Writes the body of a <c>[RegisterSlices]</c> method.</summary>
internal static class SlicesMethodEmitter
{
    private const string RunMethod = "global::D20Tek.Vertically.Registration.GeneratedRegistrations.Run";

    /// <summary>
    /// Emits the method. Features come first, then the handlers and validators no feature owns;
    /// <paramref name="sliceTypes"/> is already sorted, so the output is the same on every machine.
    /// </summary>
    public static string Emit(SlicesMethod method, EquatableArray<SliceType> sliceTypes)
    {
        var selected = sliceTypes.Where(t => IsInScope(t, method.NamespaceFilter)).ToList();
        var lines = selected
            .Where(static t => t.IsFeature)
            .Select(static t => $"AddFeature<{t.TypeName}>()")
            .Concat(selected.Where(static t => !t.IsFeature && !t.IsOwnedByFeature).SelectMany(GeneratedFile.GetRegistrations))
            .ToList();

        return GeneratedFile.Write(method.Namespace, method.ContainingTypes, writer =>
        {
            writer.WriteLine(method.Signature);
            GeneratedFile.OpenBlock(writer);
            if (lines.Count > 0)
            {
                writer.WriteLine($"{RunMethod}({method.ParameterName}.Handlers, static {method.LambdaParameterName} =>");
                GeneratedFile.OpenBlock(writer);
                foreach (var line in lines)
                {
                    writer.WriteLine($"{method.LambdaParameterName}.{line};");
                }

                writer.Indent--;
                writer.WriteLine("});");
            }

            writer.WriteLine($"return {method.ParameterName};");
            GeneratedFile.CloseBlock(writer);
        });
    }

    private static bool IsInScope(SliceType type, string? namespaceFilter) =>
        namespaceFilter is null ||
        type.Namespace == namespaceFilter ||
        type.Namespace.StartsWith(namespaceFilter + ".", StringComparison.Ordinal);
}
