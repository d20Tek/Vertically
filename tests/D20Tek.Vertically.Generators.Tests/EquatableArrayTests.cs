using System.Collections;
using D20Tek.Vertically.Generators.Models;

namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class EquatableArrayTests
{
    [TestMethod]
    public void Default_BehavesAsEmpty()
    {
        // Arrange
        var defaultArray = default(EquatableArray<string>);
        var empty = new EquatableArray<string>([]);

        // Act - Assert
        Assert.AreEqual(0, defaultArray.Count);
        Assert.IsTrue(defaultArray.Equals(empty));
        Assert.AreEqual(empty.GetHashCode(), defaultArray.GetHashCode());
    }

    [TestMethod]
    public void SameItems_AreEqualWithSameHashCode()
    {
        // Arrange
        var first = new EquatableArray<string>(["a", "b"]);
        var second = new EquatableArray<string>(["a", "b"]);

        // Act - Assert
        Assert.IsTrue(first.Equals(second));
        Assert.IsTrue(first.Equals((object)second));
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
    }

    [TestMethod]
    public void DifferentItemsOrLength_AreNotEqual()
    {
        // Arrange
        var items = new EquatableArray<string>(["a", "b"]);

        // Act - Assert
        Assert.IsFalse(items.Equals(new EquatableArray<string>(["a", "c"])));
        Assert.IsFalse(items.Equals(new EquatableArray<string>(["a"])));
        Assert.IsFalse(items.Equals((object)"a"));
    }

    [TestMethod]
    public void Enumerators_YieldItemsInOrder()
    {
        // Arrange
        var items = new EquatableArray<string>(["a", "b"]);

        // Act
        var generic = items.ToArray();
        var nonGeneric = new List<string>();
        var enumerator = ((IEnumerable)items).GetEnumerator();
        while (enumerator.MoveNext())
        {
            nonGeneric.Add((string)enumerator.Current);
        }

        // Assert
        Assert.AreSequenceEqual(["a", "b"], generic);
        Assert.AreSequenceEqual(["a", "b"], nonGeneric);
    }
}
