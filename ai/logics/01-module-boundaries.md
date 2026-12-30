# 01 — Module boundaries

- **Status:** implemented architecture with a proposed WCL runtime expansion
- **Last reviewed:** 2026-12-30

## Context

The Designer needs a reusable XAML editing model, editing operations that can be tested without a UI, and a Windows-native application surface. WCL adds a separate Linux-capable preview/runtime track. Keeping these responsibilities separate allows the document core to remain portable while WinUI remains the native Windows frontend and Avalonia supplies a cross-platform rendering backend for WCL.

## Current Kotlin structure

### xaml-core

Owns the XAML document representation and structural operations:

- qualified element and attribute names, including namespace URI and original prefix;
- attributes and child nodes (elements, text, comments, and processing instructions; CDATA is represented as text with a flag);
- XML declaration metadata;
- platform-specific parser behind a common API;
- deterministic serializer;
- immutable element lookup, insertion, removal, and attribute editing.

This module must not depend on WinUI, Avalonia, or Designer UI state.

### designer-core

Owns DesignerSession and the platform-independent editing workflow:

- current XamlDocument;
- current selection (XamlElementPath);
- component palette metadata;
- adding/removing elements;
- reading and applying the currently supported properties;
- loading and serializing XAML.

It depends on xaml-core and must remain usable without WinUI. UI controls should call this API instead of duplicating document-editing logic.

### winui-windows

Owns the existing WinUI 3 application shell, moved from the former `designer-app` module:

- application startup and Window;
- WinUI controls and layout;
- binding user actions to DesignerSession;
- rendering the Visual Tree and property inspector;
- Windows SDK and Windows App SDK integration.

The first shell is programmatically composed. Its XAML source view displays the serialized document model; it is not yet a live XAML compiler or an integrated WCL visual preview.

### winui-linux

Owns the Linux frontend entry point. It is currently a plain Kotlin/JVM placeholder with no graphical UI and no rendering API. It is kept separate from WinUI/WinRT and will be connected to the appropriate WCL host boundary in a later milestone. Do not add a speculative UI abstraction here before that boundary is established.

## Current WCL structure

WCL is a side-by-side .NET solution under `wcl/`; it does not currently replace `winui-windows` and is not yet connected to the Kotlin Designer.

- `Wcl.IR` — data-only parsed element/property/event model and source coordinates.
- `Wcl.Parser` — XML/XAML subset parser that produces the WCL IR.
- `Wcl.Compat` — explicit supported-type and compatibility metadata registry.
- `Wcl.Controls` — current Avalonia-backed control extension points (`WclButton`, `WclTextBox`).
- `Wcl.Avalonia` — maps the current WCL IR subset into Avalonia controls.
- `Wcl.Theme` — WCL light/dark resource tokens and theme setup.
- `Wcl.PreviewHost` — standalone desktop preview executable.
- `Wcl.Tests` — parser and Avalonia headless tests.

Current project references:

- `Wcl.PreviewHost` -> `Wcl.Parser`, `Wcl.Avalonia`, `Wcl.Theme`.
- `Wcl.Parser` -> `Wcl.IR`.
- `Wcl.Avalonia` -> `Wcl.IR`, `Wcl.Compat`, `Wcl.Controls`.
- `Wcl.Compat` -> `Wcl.IR`.
- `Wcl.Controls` -> Avalonia.
- `Wcl.Theme` -> Avalonia, `Wcl.Controls`.

`Wcl.Tests` references the parser and Avalonia backend. Keep the parser and IR free of Avalonia types. `Wcl.Controls` is currently Avalonia-specific; it is not yet the platform-independent WinUI control API envisioned by the target architecture in note 06.

## Dependency direction and integration boundary

The two current tracks remain separate:

    winui-windows -> designer-core -> xaml-core
    winui-linux   -> designer-core -> xaml-core (placeholder)

    Wcl.PreviewHost -> WCL parser / IR -> WCL compatibility builder -> Avalonia

Do not add Avalonia dependencies to `xaml-core` or `designer-core`. Do not make the Kotlin document model depend on WCL runtime objects. The Kotlin `XamlDocument` remains the authoritative editable document representation; the current `WclDocument` is a preview-oriented projection for the supported subset.

A future Designer-to-WCL connection needs an explicit, versioned request/response contract and a defined way to report source locations, unsupported constructs, preview diagnostics, and document changes. No IPC contract has been accepted yet.

## Planned, not implemented

The longer-term WCL architecture is to implement WinUI-facing framework semantics above an Avalonia backend. A clean split between platform-independent WCL runtime contracts and Avalonia-specific controls/backend may require new projects or moving types out of the current `Wcl.Controls` project. Do not create those projects merely to match the architecture note; first establish concrete APIs and tests for a milestone.

The README mentions `designer-ui` and `preview-engine` as possible future responsibilities. They are not included Gradle modules today.
