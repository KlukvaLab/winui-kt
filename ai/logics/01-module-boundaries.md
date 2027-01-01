# 01 — Module boundaries

- **Status:** current module boundaries; WCL is a Linux-only runtime and remains separate from the Kotlin Designer
- **Last reviewed:** 2027-01-01

## Context

The Designer needs a reusable XAML editing model, editing operations that can be tested without a UI, and a Windows-native application surface. WCL adds a separate Linux-only preview/runtime track. Keeping these responsibilities separate allows the document core to remain portable, WinUI to remain the Designer's Windows frontend, and WCL to remain a Linux-only runtime. WCL uses the third-party Avalonia toolkit for Linux windowing and rendering; it does not target Windows or macOS.

## Current Kotlin structure

### xaml-core

Owns the XAML document representation and structural operations:

- qualified element and attribute names, including namespace URI and original prefix;
- attributes and child nodes (elements, text, comments, and processing instructions; CDATA is represented as text with a flag);
- XML declaration metadata;
- platform-specific parser behind a common API;
- deterministic serializer;
- immutable element lookup, insertion, removal, movement, replacement, and attribute editing with identity validation.

This module must not depend on WinUI, Avalonia, or Designer UI state.

### designer-core

Owns DesignerSession and the platform-independent editing workflow:

- current XamlDocument;
- current selection by stable `XamlElementId` with a derived positional path;
- component palette metadata;
- adding, deleting, moving, and replacing elements;
- bounded (100-step) undo/redo history with selection restoration;
- reading and applying the currently supported properties;
- loading and serializing XAML.

It depends on xaml-core and must remain usable without WinUI. It owns selected `XamlElementId` state; positional `XamlElementPath` values are derived for current Visual Tree operations. UI controls should call this API instead of duplicating document-editing logic.

### designer-app

Owns the WinUI 3 application shell:

- application startup and Window;
- WinUI controls and layout;
- binding user actions to DesignerSession;
- rendering the Visual Tree and property inspector;
- Windows SDK and Windows App SDK integration.

The first shell is programmatically composed. Its XAML source view displays the serialized document model; it is not yet a live XAML compiler or an integrated WCL visual preview.

## Current WCL structure

WCL is a side-by-side .NET solution under `wcl/`; it does not currently replace `designer-app` and is not yet connected to the Kotlin Designer.

- `Wcl.IR` — data-only parsed element/property/event model and source coordinates.
- `Wcl.Parser` — XML/XAML subset parser that produces the WCL IR.
- `Wcl.Compat` — explicit supported-type and compatibility metadata registry.
- `Wcl.Runtime` — backend-neutral dependency properties, visual tree, layout, resources, binding, routed events, templates and visual states.
- `Wcl.Controls` — Avalonia-backed controls and extension points (`WclButton`, `WclTextBox`, menu flyout item variants).
- `Wcl.Render` — integrates the current WCL IR and Runtime with the Linux rendering stack; its current implementation uses the third-party Avalonia toolkit.
- `Wcl.Theme` — WCL light/dark resource tokens and theme setup.
- `Wcl.PreviewHost` — standalone Linux desktop preview executable.
- `Wcl.Tests` — parser, Runtime, renderer and Preview Host headless tests.

Current project references:

- `Wcl.PreviewHost` -> `Wcl.Parser`, `Wcl.Render`, `Wcl.Theme`.
- `Wcl.Parser` -> `Wcl.IR`.
- `Wcl.Render` -> `Wcl.IR`, `Wcl.Compat`, `Wcl.Controls`, `Wcl.Runtime`.
- `Wcl.Compat` -> `Wcl.IR`.
- `Wcl.Controls` -> Avalonia.
- `Wcl.Theme` -> Avalonia, `Wcl.Controls`.

`Wcl.Tests` references the parser and Linux renderer integration. Keep the parser and IR free of Avalonia types. `Wcl.Controls` currently wraps Avalonia controls; this is intentional for the Linux renderer and is not a platform-independent WinUI control API.

## Dependency direction and integration boundary

The two current tracks remain separate:

    designer-app -> designer-core -> xaml-core

    Wcl.PreviewHost -> WCL parser / IR -> WCL compatibility builder -> Avalonia

Do not add Avalonia dependencies to `xaml-core` or `designer-core`. Do not make the Kotlin document model depend on WCL runtime objects. The Kotlin `XamlDocument` remains the authoritative editable document representation; the current `WclDocument` is a preview-oriented projection for the supported subset.

A future Designer-to-WCL connection needs an explicit, versioned request/response contract and a defined way to report source locations, unsupported constructs, preview diagnostics, and document changes. No IPC contract has been accepted yet.

## Planned, not implemented

WCL is a Linux-only WinUI-shaped XAML runtime. `Wcl.Runtime`, `Wcl.IR`, and `Wcl.Parser` remain toolkit-independent where practical, while `Wcl.Render`, `Wcl.Controls`, and `Wcl.Theme` currently use Avalonia. This dependency is acknowledged rather than hidden: the `Wcl.Render` name denotes WCL's rendering integration, not ownership of Avalonia. Windows and macOS are not planned targets.

The README mentions `designer-ui` and `preview-engine` as possible future responsibilities. They are not included Gradle modules today.
