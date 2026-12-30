using D20Tek.Vertically.Generators.Discovery;

namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class VerticallySymbolsTests
{
    [TestMethod]
    public void IsCoreType_NullType_ReturnsFalse() =>
        Assert.IsFalse(VerticallySymbols.IsCoreType(null, "IFeature"));

    [TestMethod]
    public void IsCoreType_ArrayType_ReturnsFalse()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([]);
        var feature = compilation.GetTypeByMetadataName("D20Tek.Vertically.IFeature")!;

        // Act
        var result = VerticallySymbols.IsCoreType(compilation.CreateArrayTypeSymbol(feature), "IFeature");

        // Assert
        Assert.IsTrue(VerticallySymbols.IsCoreType(feature, "IFeature"));
        Assert.IsFalse(result);
    }

    [TestMethod]
    public void IsReferenceable_TypeParameter_ReturnsFalse()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([]);
        var typeParameter = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1")!.TypeParameters[0];

        // Act - Assert
        Assert.IsFalse(VerticallySymbols.IsReferenceable(typeParameter));
    }
}
