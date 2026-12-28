# 01 — Module boundaries

- **Status:** implemented architecture
- **Last reviewed:** 2026-12-28

## Context

The designer needs a reusable XAML editing model, editing operations that can be tested without a UI, and a Windows-native application surface. Keeping those responsibilities separate allows the core to build on Linux while the WinUI application remains Windows-specific.

## Current structure

### xaml-core

Owns the XAML document representation and structural operations:

- qualified element and attribute names, including namespace URI and original prefix;
- attributes and child nodes (elements, text, comments, and processing instructions; CDATA is represented as text with a flag);
- XML declaration metadata;
- platform-specific parser behind a common API;
- deterministic serializer;
- immutable element lookup, insertion, removal, and attribute editing.

This module must not depend on WinUI or designer UI state.

### designer-core

Owns DesignerSession and the platform-independent editing workflow:

- current XamlDocument;
- current selection (XamlElementPath);
- component palette metadata;
- adding/removing elements;
- reading and applying the currently supported properties;
- loading and serializing XAML.

It depends on xaml-core and must remain usable without WinUI. UI controls should call this API instead of duplicating document-editing logic.

### designer-app

Owns the WinUI 3 application shell:

- application startup and Window;
- WinUI controls and layout;
- binding user actions to DesignerSession;
- rendering the Visual Tree and property inspector;
- Windows SDK and Windows App SDK integration.

The first shell is programmatically composed. Its XAML source view displays the serialized document model; it is not yet a live XAML compiler or visual preview.

## Dependency direction

    designer-app
        |
        v
    designer-core
        |
        v
    xaml-core

Keep dependencies flowing downward. xaml-core must not know about the designer session; designer-core must not know about WinUI controls.

## Planned, not implemented

The README mentions designer-ui and preview-engine as possible future responsibilities. They are not included Gradle modules today. Do not create them simply to match the roadmap; first identify a concrete API boundary and a milestone that needs them.
