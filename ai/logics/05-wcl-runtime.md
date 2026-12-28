# 05 — WCL Avalonia runtime prototype

- **Status:** prototype added; CI/runtime verification pending
- **Last reviewed:** 2026-12-28

## Context

The Designer's XAML model and editing state are Kotlin Multiplatform code, while the
WinUI 3 shell is Windows-specific. A separate .NET runtime can provide a Linux preview
without attempting to port WinUI 3 or introducing Avalonia dependencies into the Kotlin
model.

## Decision

WCL is a side-by-side .NET solution under wcl/. Its dependency direction is:

    Wcl.PreviewHost -> Wcl.Avalonia -> Wcl.Compat -> Wcl.IR
                              \-> Wcl.Controls
    Wcl.Parser ----------------> Wcl.IR
    Wcl.Theme -----------------> Wcl.Controls + Avalonia

- Wcl.IR owns the data-only document model and source coordinates.
- Wcl.Parser parses XML into IR and prohibits DTD/external entity processing.
- Wcl.Compat owns the explicit supported-type/property/event registry.
- Wcl.Avalonia creates Avalonia controls using public APIs.
- Wcl.Controls provides narrow WCL extension points over Avalonia Button and TextBox.
- Wcl.Theme sets light/dark theme variants and WCL resource tokens.
- Wcl.PreviewHost is a standalone executable; the Kotlin Designer is not yet connected.
- Wcl.Tests contains parser and headless rendering tests.

The prototype targets .NET 10 LTS and pins Avalonia packages centrally. This is a
new sidecar toolchain; the existing Gradle/Kotlin versions remain unchanged.

## Current subset

The first type map is Window, Grid, StackPanel, Border, TextBlock, Button and TextBox.
Common dimensions, alignments, margin, selected padding/background/foreground properties,
text/content, Window.Title and StackPanel.Orientation are mapped where the corresponding
Avalonia control exposes them. Unsupported values fail with a source-aware WCL exception.

Button.Click is captured as IR metadata. The builder only connects it when the caller
supplies an explicit event resolver; XAML never triggers arbitrary code by itself.

## Designer integration

No IPC or Designer changes are part of this milestone. The WCL document retains its
original source text and element/property locations. The Kotlin xaml-core remains the
authoritative editable document model until a versioned request/response contract and
change-application semantics are designed.

## Verification notes

The repository work environment used for this prototype had no dotnet executable and
could not resolve github.com from the local shell, so no local .NET build or desktop
launch could be performed. A dedicated GitHub Actions workflow is added to restore,
build, and run tests on Ubuntu. Treat runtime behavior as unverified until that workflow
and an actual Linux desktop launch have completed successfully.
