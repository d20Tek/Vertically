using D20Tek.Vertically.Generators.Models;

namespace D20Tek.Vertically.Generators.Emit;

/// <summary>Writes the body of a <c>[RegisterBehavior]</c> method.</summary>
internal static class BehaviorMethodEmitter
{
    private const string AddBehaviorMethod = "global::D20Tek.Vertically.Registration.GeneratedRegistrations.AddBehavior";

    /// <summary>
    /// Emits the method. The behavior is added even with no entries, so its position is fixed and a
    /// handler from another project fails at startup with a message naming the fix.
    /// </summary>
    public static string Emit(BehaviorMethod method) =>
        GeneratedFile.Write(method.Namespace, method.ContainingTypes, writer =>
        {
            writer.WriteLine(method.Signature);
            GeneratedFile.OpenBlock(writer);

            var call = $"{AddBehaviorMethod}({method.ParameterName}, typeof({method.BehaviorType}), static {method.LambdaParameterName} =>";
            if (method.Entries.Count == 0)
            {
                writer.WriteLine($"{call} {{ }});");
            }
            else
            {
                writer.WriteLine($"{call} {method.LambdaParameterName}");
                writer.Indent++;
                for (var i = 0; i < method.Entries.Count; i++)
                {
                    var entry = method.Entries.Items[i];
                    var line = entry.ClosedBehaviorType is null
                        ? $".Skip<{entry.RequestType}, {entry.ResultType}>()"
                        : $".Add<{entry.ClosedBehaviorType}, {entry.RequestType}, {entry.ResultType}>()";
                    writer.WriteLine(i == method.Entries.Count - 1 ? line + ");" : line);
                }

                writer.Indent--;
            }

            writer.WriteLine($"return {method.ParameterName};");
            GeneratedFile.CloseBlock(writer);
        });
}
