# 02 — XAML document model

- **Status:** implemented, with known platform-parity work remaining
- **Last reviewed:** 2026-12-28

## Context

A visual designer must edit existing XAML without dropping information it does not understand. The core therefore represents XML structure instead of reducing every node to a small list of designer-specific controls.

## Representation and round-trip expectations

XamlDocument contains a root XamlElement and optional XML declaration metadata. Names retain their local name, namespace URI, and original prefix. Elements retain ordered attributes and child nodes.

The node model represents:

- nested elements;
- text;
- comments;
- processing instructions;
- CDATA as XamlText(isCData = true).

The serializer uses deterministic attribute ordering. Element-only content can be indented, while significant mixed content is emitted inline so that meaningful text whitespace is not rewritten.

Do not silently remove unknown namespaces, attributes, or nodes just because the current inspector cannot edit them. A future property editor should change only the property it owns.

## Editing and selection

XamlTreeEditor performs immutable document transformations. The original document value remains unchanged after each operation.

XamlElementPath stores positional indices through element children only; text and comments do not count toward the path. This makes the path compact and convenient for the current Visual Tree, but it is not a permanent node identity. Structural edits can make previously stored paths point at a different element. Revisit stable node IDs if selection must survive arbitrary edits, undo/redo, or concurrent operations.

## Parser split

XamlParser is declared in commonMain as an expect API:

- jvmMain uses the namespace-aware JVM XML DOM parser with secure processing enabled and external entity/DTD/schema access disabled.
- mingwX64Main uses a dependency-free Kotlin parser, because the JVM DOM APIs are unavailable to Kotlin/Native.

Both implementations must reject DTDs and must not resolve external resources. The Native implementation supports built-in XML entities and numeric character references; custom DTD-defined entities are intentionally unsupported.

The Native implementation currently has explicit input-size and nesting-depth limits (16 MiB and 512 nested elements). The JVM parser does not currently enforce the same limits. Treat this as a known parity gap to review before accepting large or untrusted documents at scale.

## Security boundary

Safe parsing is not equivalent to safe XAML execution. Parsing must remain a data-only operation. A future preview that instantiates XAML objects must separately address markup extensions, type activation, event handlers, and isolation.

## Code pointers

- xaml-core/src/commonMain/.../XamlModel.kt
- xaml-core/src/commonMain/.../XamlParser.kt
- xaml-core/src/commonMain/.../XamlSerializer.kt
- xaml-core/src/commonMain/.../XamlTreeEditor.kt
- xaml-core/src/jvmMain/.../XamlParser.kt
- xaml-core/src/mingwX64Main/.../XamlParser.kt
- designer-core/src/commonMain/.../DesignerSession.kt

## Verification

- gradle clean test
- gradle :xaml-core:compileKotlinMingwX64
- gradle :xaml-core:compileTestKotlinMingwX64
- Windows CI runs :xaml-core:mingwX64Test.
