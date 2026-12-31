# WCL `x:Bind` compiler design

Status: architecture proposal / implementation not started (2026-12-31).

## Why this is a separate pipeline

The existing WCL binding path is deliberately runtime-oriented:

1. `WclXamlParser` parses XAML into `WclDocument` / `WclElement` / `WclProperty` and records markup-extension references in `Wcl.IR`.
2. `WclBuildTreeValidator` checks the supported runtime subset.
3. `WclAvaloniaBuilder` resolves paths and materializes `INotifyPropertyChanged` subscriptions at runtime.

`x:Bind` has different semantics: its path is compiled against a known type, generated code references members directly, and errors should be reported by the host language compiler. Treating `{x:Bind ...}` as another `WclBindingReference` and evaluating it through reflection would erase the main compile-time guarantees and would not implement the feature correctly.

The repository currently has two independent build worlds:

- `xaml-core` is Kotlin Multiplatform (JVM and MinGW), with a namespace-aware XML model that preserves attributes as strings.
- WCL's IR/parser/runtime are .NET projects, with the Avalonia builder consuming the .NET IR.
- There is no existing XAML code-generation project, source-generator integration, or shared build invocation between Gradle and MSBuild.

Therefore the first compiler implementation should live on the .NET side, next to `Wcl.IR` and `Wcl.Parser`, rather than introducing an implicit Kotlin-to-C# build dependency. The Kotlin editor model can preserve and edit the syntax independently; an explicit compiler contract can be added later if cross-language diagnostics or preview are needed.

## Proposed pipeline

```text
XAML source
   |
   v
Wcl.Parser -> Wcl.IR (source locations + raw markup extension)
   |
   v
Wcl.Compiler front-end
   |  - resolve x:Class / partial class identity
   |  - resolve x:DataType (required initially)
   |  - parse x:Bind path and mode
   |  - validate names, members, and target compatibility
   v
Typed binding IR
   |
   v
C# code emitter
   |  - generated InitializeComponent hookup
   |  - typed getters/setters and notification subscriptions
   |  - deterministic detach/dispose code
   v
Generated .g.cs -> normal C# compiler -> application assembly
```

The compiler front-end must not instantiate application types or load arbitrary assemblies in the designer process. Type/member resolution should use Roslyn symbols supplied by the consuming compilation. This also makes diagnostics line-aware and avoids reflection-based probing.

## First supported slice

Keep the first slice intentionally small:

- `x:Class` identifies the generated partial class.
- `x:DataType` provides the compile-time source type for root-context bindings.
- `x:Bind Path` supports public property/field chains only; no indexers, method calls, casts, or static members initially.
- `Mode=OneTime` and `Mode=OneWay` initially. Add `TwoWay` only after a typed write-back contract and target event model are specified.
- `OneWay` subscribes to `INotifyPropertyChanged` along each chain segment, refreshing downstream subscriptions when an intermediate object is replaced. Generated code should be typed and should not call the runtime reflection path.
- Targets are limited to properties already supported by WCL's runtime binding subset. Unsupported target/mode combinations are compile-time diagnostics.
- Generated code must dispose subscriptions when the owning view is detached/closed. It must not retain the view through static caches.

`x:Bind`'s default mode differs from `{Binding}`; the compiler must encode the documented `x:Bind` default explicitly rather than inheriting WCL runtime Binding defaults. Explicit mode should be required in the initial preview until defaults are covered by tests.

## MSBuild integration

A .NET compiler project should first expose a deterministic API that accepts source text plus Roslyn `Compilation` and returns generated source and diagnostics. After that API is testable:

1. Add an incremental Roslyn source-generator project targeting the analyzer-compatible framework.
2. Register it as an analyzer through `ProjectReference` / package metadata, not as a runtime assembly dependency.
3. Add a minimal sample app with `x:Class`, `x:DataType`, and one typed `x:Bind` target.
4. Verify generated source is deterministic and that normal C# compiler errors identify inaccessible/missing members.
5. Add negative tests for unknown path segments, unsupported methods/indexers, invalid modes, and incompatible target types.

Do not wire generation into `Wcl.Avalonia` runtime builds: that project must continue to consume already-compiled runtime IR and should not depend on application-specific Roslyn compilation.

## Required design decisions before implementation

- Whether `x:DataType` is mandatory on every binding root or can be inherited through templates/resources.
- How `x:Bind` resolves named elements, template parts, and generated fields.
- Exact default mode and nullability semantics.
- Event binding and function-call syntax (defer from the first slice).
- How generated lifecycle hooks map to Avalonia control lifetime and WCL Runtime disposal.
- How the Kotlin editor surfaces compiler diagnostics while preserving round-trip XAML text.

## Acceptance criteria

The first usable implementation is not complete until a consuming application builds without runtime reflection for `x:Bind`, missing/inaccessible path members fail at compile time with source locations, OneWay subscriptions update through intermediate-object replacement, and closing/detaching the view releases subscriptions. Parser acceptance alone is not feature completion.

## Adjacent runtime Binding audit

The current runtime subset already includes common `FrameworkElement` scalar/geometry targets, including `RenderTransform` and `RenderTransformOrigin`, and focused tests exist for `Focusable` / `TabIndex`. Remaining transform gaps should be tracked separately: component values inside `TranslateTransform`, `ScaleTransform`, and `RotateTransform` property elements are currently literal-only. Supporting those requires a mutable/observable transform-component model or replacement of immutable transform snapshots when a source changes; it should not be implemented by mutating the existing immutable records.
