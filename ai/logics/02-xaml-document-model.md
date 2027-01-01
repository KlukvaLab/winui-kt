# 02 — XAML document model

- **Status:** implemented; JVM/Native parser size/depth limits are aligned and Designer selection uses in-memory element identity
- **Last reviewed:** 2027-01-01

## Context

A visual designer must edit existing XAML without dropping information it does not understand. The core therefore represents XML structure instead of reducing every node to a small list of designer-specific controls.

## Representation and round-trip expectations

`XamlDocument` contains a root `XamlElement` and optional XML declaration metadata. Names retain their local name, namespace URI, and original prefix. Elements retain ordered attributes and child nodes. Every `XamlElement` also receives a runtime-only `XamlElementId`; it is not an XML attribute and is never serialized. A newly parsed document receives fresh IDs.

The node model represents:

- nested elements;
- text;
- comments;
- processing instructions;
- CDATA as `XamlText(isCData = true)`.

The serializer uses deterministic attribute ordering. Element-only content can be indented, while significant mixed content is emitted inline so that meaningful text whitespace is not rewritten.

Do not silently remove unknown namespaces, attributes, or nodes just because the current inspector cannot edit them. A future property editor should change only the property it owns.

## Editing and selection

`XamlTreeEditor` performs immutable document transformations. The original document value remains unchanged after each operation.

`XamlElementPath` remains a positional coordinate through element children only; text and comments do not count toward it. It is suitable for the current location of a node, but it changes when preceding siblings are inserted or removed. `XamlElementId` is the stable in-memory identity used for selection: `XamlTreeEditor.elementById` resolves the current node and `pathOf` resolves its current path. Immutable `copy`-based edits preserve the ID. `insertElement` rejects a subtree whose IDs collide with existing document nodes or with another node in that subtree. `DesignerSession` stores the selected ID (exposed as `selectedNodeId`) and derives `selectedPath` on demand; Visual Tree entries expose both the ID and current path. Removing the selected node moves selection to its parent. IDs intentionally do not survive serialization/reparse; stable serialized identity and undo/redo history are separate future concerns.

## Parser split

`XamlParser` is declared in commonMain as an expect API:

- `jvmMain` uses the namespace-aware JVM XML DOM parser with secure processing enabled and external entity/DTD/schema access disabled.
- `mingwX64Main` uses a dependency-free Kotlin parser, because the JVM DOM APIs are unavailable to Kotlin/Native.

Both implementations must reject DTDs and must not resolve external resources. The Native implementation supports built-in XML entities and numeric character references; custom DTD-defined entities are intentionally unsupported.

Both implementations enforce a 16 MiB source-character limit and a maximum element nesting depth of 512. The JVM DOM parser applies the JAXP maximum-depth setting before allocating the DOM; the Native parser checks depth while reading. The 512-element boundary is tested, and the next level is rejected. This aligns resource limits, not every XML implementation detail: maintain shared parser contract tests for namespace resolution, entities, malformed input, comments/CDATA, and declaration metadata.

## WCL preview projection

The Linux WCL sidecar currently has its own `Wcl.Parser` and `Wcl.IR` model. That model is intentionally smaller than the Kotlin `XamlDocument`: it retains the element tree, supported attributes/events, source text, and source coordinates needed by the first preview backend. It is not a replacement for `xaml-core`, and it is not yet a lossless editor representation for arbitrary XAML.

The intended flow is:

    authoritative XamlDocument (Kotlin Designer)
        -> future versioned preview contract
        -> WclDocument / WCL runtime projection
        -> Wcl.Render (third-party Avalonia) on Linux

Until that contract exists, the standalone PreviewHost parses its own XAML input. Keep the editable document model separate from runtime object creation.

## Security boundary

Safe XML parsing is not equivalent to safe XAML execution. Parsing must remain a data-only operation. A preview runtime that instantiates controls must separately constrain markup extensions, type activation, event handlers, resource loading, and other features that can execute application code or access external resources.

The current builder does not compile arbitrary code-behind. `Click` metadata is connected only through an explicitly supplied `IWclEventHandlerResolver`. The PreviewHost's sample resolver has a fixed allowlist containing `OnDemoButtonClick`; arbitrary method names in XAML are not dynamically invoked.

As the runtime grows, add a capability/allowlist policy rather than making type activation or markup extension execution unrestricted by default.

## Code pointers

- `xaml-core/src/commonMain/.../XamlModel.kt`
- `xaml-core/src/commonMain/.../XamlParser.kt`
- `xaml-core/src/commonMain/.../XamlSerializer.kt`
- `xaml-core/src/commonMain/.../XamlTreeEditor.kt`
- `xaml-core/src/jvmMain/.../XamlParser.kt`
- `xaml-core/src/mingwX64Main/.../XamlParser.kt`
- `designer-core/src/commonMain/.../DesignerSession.kt`
- `wcl/Wcl.IR/WclModel.cs`
- `wcl/Wcl.Parser/WclXamlParser.cs`

## Verification

Kotlin:

- `gradle clean test`
- `gradle :xaml-core:compileKotlinMingwX64`
- `gradle :xaml-core:compileTestKotlinMingwX64`
- Windows CI runs `:xaml-core:mingwX64Test`.

WCL:

- `dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj`
- `dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj`
