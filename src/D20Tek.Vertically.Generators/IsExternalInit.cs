namespace System.Runtime.CompilerServices;

/// <summary>
/// Lets records and <c>init</c> accessors compile for <c>netstandard2.0</c>, which doesn't define
/// this type. Internal, so the generator carries no extra runtime dependency.
/// </summary>
internal static class IsExternalInit;
