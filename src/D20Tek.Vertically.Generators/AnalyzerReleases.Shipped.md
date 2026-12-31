; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.10.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VERT001 | Vertically | Warning | Request has more than one handler
VERT002 | Vertically | Warning | Slice type is too private for generated registration
VERT003 | Vertically | Warning | Slice contract is only inherited
VERT004 | Vertically | Error | Feature has no public parameterless constructor
VERT005 | Vertically | Warning | Nested handler or validator is never registered
VERT006 | Vertically | Info | Request has no handler
VERT007 | Vertically | Error | Registration method has the wrong shape
VERT008 | Vertically | Warning | Generated Register has nothing to register
VERT009 | Vertically | Warning | Namespace filter matches nothing
VERT010 | Vertically | Info | Reflection-based registration has a generated alternative
VERT011 | Vertically | Warning | Obsolete slice type is not registered
VERT012 | Vertically | Warning | Feature's containing type is not partial
