namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>
/// Why generated code can't name a type, ordered from mildest to worst so several problems can be
/// combined by taking the largest.
/// </summary>
internal enum ReferenceProblem
{
    /// <summary>The type can be named without errors or warnings.</summary>
    None,

    /// <summary>The type, or a type it names, is <see cref="ObsoleteAttribute"/> (VERT011).</summary>
    Obsolete,

    /// <summary>The type, or a type it names, is private, protected, or file-local (VERT002, VERT005).</summary>
    Inaccessible,

    /// <summary>The type can't be named at all, for example an unresolved type. The compiler reports it.</summary>
    Unnameable,
}
