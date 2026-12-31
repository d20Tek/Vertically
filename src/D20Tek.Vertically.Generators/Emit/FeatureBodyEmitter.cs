using D20Tek.Vertically.Generators.Models;

namespace D20Tek.Vertically.Generators.Emit;

/// <summary>Writes the <c>Register</c> method of a partial feature.</summary>
internal static class FeatureBodyEmitter
{
    public static string Emit(FeatureBody body) =>
        GeneratedFile.Write(body.Namespace, body.Declarations, writer =>
        {
            writer.WriteLine("public void Register(global::D20Tek.Vertically.Registration.IVerticallyBuilder builder)");
            GeneratedFile.OpenBlock(writer);
            foreach (var line in body.Members.SelectMany(GeneratedFile.GetRegistrations))
            {
                writer.WriteLine($"builder.Handlers.{line};");
            }

            GeneratedFile.CloseBlock(writer);
        });
}
