# winui-kt

A Kotlin-based visual designer for WinUI 3 XAML.

> **Status: early development.** This repository currently starts with the platform-independent XAML foundation. The visual editor and WinUI preview host are planned follow-up milestones.

## Project goals

- Parse and serialize WinUI XAML without discarding namespaces, attributes or mixed content.
- Represent XAML as a tree suitable for a Visual Tree panel.
- Expose editable properties independently of the UI framework.
- Generate deterministic XAML from the document model.
- Host the visual designer and real WinUI 3 preview on Windows using Kotlin/WinRT.

## Current structure

| Module | Responsibility | Status |
| --- | --- | --- |
| `:xaml-core` | XAML model, secure parser, canonical serializer and immutable tree editor | Implemented foundation |
| `:designer-app` | WinUI 3 designer shell | Planned |
| `:designer-ui` | Visual Tree, property inspector and canvas | Planned |
| `:preview-engine` | WinUI preview and XAML diagnostics | Planned |

The core is intentionally kept independent of WinUI so it can be built and tested on Linux as well as Windows.

The first core slice includes:
- A namespace-aware XAML/XML model that retains element names, prefixes, attributes, text, comments and processing instructions.
- A secure parser that rejects DOCTYPE declarations and disables external entity access.
- A deterministic serializer with stable attribute ordering and mixed-content whitespace handling.
- Immutable tree operations for reading elements, setting/removing properties, and inserting/removing visual children. Paths count element children only and are positional (not yet persistent node IDs).

The current test suite covers parser behavior, serialization, XML security and tree editing.

## Build

Requirements:

- JDK 25
- Gradle 9.4.0

Run the tests:

```bash
gradle test
```

On Windows, GitHub Actions will also be used to validate the Windows-specific integration as it is introduced.

## Development principles

- Keep the XAML model independent from the editor UI.
- Preserve unknown attributes and namespaces instead of silently dropping them.
- Parse untrusted XML with external entity processing disabled.
- Prefer small milestones that can be built and tested continuously.

## License

Not selected yet.
