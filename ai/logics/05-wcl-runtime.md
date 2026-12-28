# 05 — WCL Avalonia runtime prototype

- **Status:** working vertical slice; target compatibility runtime is specified separately in note 06
- **Last reviewed:** 2026-12-29

## Context

The Designer's XAML model and editing state are Kotlin Multiplatform code, while the WinUI 3 shell is Windows-specific. A separate .NET runtime provides a Linux desktop preview without porting the WinUI renderer or introducing Avalonia dependencies into the Kotlin document model.

The first milestone deliberately validates the entire narrow path:

    XAML -> Wcl.Parser -> Wcl.IR -> Wcl.Compat -> Wcl.Avalonia -> Avalonia Window

It is a proof that a supported XAML subset can become a real interactive Avalonia window. It is not yet a general WinUI runtime.

## Current solution and dependencies

WCL is a side-by-side .NET solution under `wcl/`:

Project references in the current solution:

- `Wcl.PreviewHost` -> `Wcl.Parser`, `Wcl.Avalonia`, `Wcl.Theme`.
- `Wcl.Parser` -> `Wcl.IR`.
- `Wcl.Avalonia` -> `Wcl.IR`, `Wcl.Compat`, `Wcl.Controls`.
- `Wcl.Compat` -> `Wcl.IR`.
- `Wcl.Controls` -> Avalonia.
- `Wcl.Theme` -> Avalonia, `Wcl.Controls`.

- `Wcl.IR` owns the data-only document model and source coordinates.
- `Wcl.Parser` parses the supported XML/XAML subset into IR and rejects DTD/external entity processing.
- `Wcl.Compat` owns the explicit supported-type/property/event registry.
- `Wcl.Controls` currently provides narrow Avalonia-specific extension points for Button and TextBox.
- `Wcl.Avalonia` creates Avalonia controls using public APIs.
- `Wcl.Theme` sets light/dark theme variants and WCL resource tokens.
- `Wcl.PreviewHost` is a standalone executable; the Kotlin Designer is not yet connected.
- `Wcl.Tests` contains parser and headless Avalonia tests.

The solution targets `net10.0`; package versions are centrally managed. Avalonia packages are currently pinned to `12.2.2`.

## Current subset

The first type map is `Window`, `Grid`, `StackPanel`, `Border`, `TextBlock`, `Button`, and `TextBox`.

The builder maps common dimensions, alignments, margin, selected padding/background/foreground properties, text/content, `Window.Title`, and `StackPanel.Orientation` where supported by the corresponding Avalonia control. Unsupported values fail with a source-aware WCL exception rather than being silently ignored.

`Button.Click` is retained as event metadata in IR. The builder connects it only through an explicitly supplied `IWclEventHandlerResolver`. The sample PreviewHost resolver allowlists `OnDemoButtonClick`, which changes the button content to `Clicked!`; XAML does not dynamically invoke arbitrary code-behind methods.

## Styling and interaction findings

`WclButton` and `WclTextBox` reuse Avalonia's base style keys via `StyleKeyOverride`. This allows the Avalonia Fluent theme to find the native Avalonia templates for those derived controls. The current screenshot confirms the controls render and receive input on a Linux desktop, including an editable TextBox and a click that updates the button label.

This is **not WinUI visual parity**. The controls currently inherit Avalonia styling and Avalonia behavior. Their visual appearance, spacing, state transitions, metrics, and interaction semantics are not claimed to match WinUI. WinUI-specific templates and behavior belong to the larger runtime work described in note 06.

## Designer integration

No IPC or Designer changes are part of this milestone. The WCL document retains its original source text and element/property locations. The Kotlin `xaml-core` remains the authoritative editable document model until a versioned request/response contract and change-application semantics are designed.

## Security boundary

The parser is data-only. Event execution is opt-in through an injected resolver; the sample resolver uses an explicit allowlist. Do not replace this with unrestricted reflection or arbitrary XAML type activation. A broader preview runtime must define an explicit policy for markup extensions, resources, assembly/type resolution, event handlers, and external data access.

## Verification

For the initial vertical slice (`411482b`) and Runtime foundation validation (`2409137`) on 2026-12-29:

- GitHub Actions WCL run [#52383732781](https://github.com/KlukvaLab/winui-kt/actions/runs/52383732781) passed restore, PreviewHost Release build, and tests.
- The initial WCL suite contained 10 tests. After adding the first `Wcl.Runtime` slice, the suite contains 14 passing tests, including property default/local/clear behavior, validation, callbacks, attached properties, event resolver invocation, and style-key selection.
- The project owner manually launched PreviewHost on Linux and demonstrated the sample's button and text input.

Useful commands:

    dotnet restore wcl/Wcl.sln
    dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj
    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj
    dotnet run --project wcl/Wcl.PreviewHost

These checks validate the prototype only. They do not prove broad WinUI API compatibility, pixel-identical rendering, arbitrary application/code-behind support, or integrated Designer preview.
