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

The solution targets `net10.0`; package versions are centrally managed. Avalonia packages are currently pinned to `12.2.2`. Third-party copyright and license notices for Avalonia and the WinUI compatibility reference are in `wcl/THIRD-PARTY-NOTICES.md`; this is not yet a complete transitive dependency inventory.

## Current subset

The first type map is `Window`, `Grid`, `StackPanel`, `Border`, `TextBlock`, `Button`, and `TextBox`.

The builder maps common dimensions, alignments, margin, selected padding/background/foreground properties, text/content, `Window.Title`, and `StackPanel.Orientation` where supported by the corresponding Avalonia control. Grid now parses row/column definitions (`Auto`, fixed pixels, star weights) and applies `Grid.Row`, `Grid.Column`, `Grid.RowSpan`, and `Grid.ColumnSpan` to direct children. Unsupported values fail with a source-aware WCL exception rather than being silently ignored.

`Button.Click` is retained as event metadata in IR. The builder connects it only through an explicitly supplied `IWclEventHandlerResolver`. The sample PreviewHost resolver allowlists `OnDemoButtonClick`, which changes the button content to `Clicked!`; XAML does not dynamically invoke arbitrary code-behind methods.

## Styling and interaction findings

`WclButton` and `WclTextBox` reuse Avalonia's base style keys via `StyleKeyOverride`. This allows the Avalonia Fluent theme to find the native Avalonia templates for those derived controls. The current screenshot confirms the controls render and receive input on a Linux desktop, including an editable TextBox and a click that updates the button label.

This is **not WinUI visual parity**. The controls currently inherit Avalonia styling and Avalonia behavior. Their visual appearance, spacing, state transitions, metrics, and interaction semantics are not claimed to match WinUI. WinUI-specific templates and behavior belong to the larger runtime work described in note 06.

## Designer integration

No IPC or Designer changes are part of this milestone. The WCL document retains its original source text and element/property locations. The Kotlin `xaml-core` remains the authoritative editable document model until a versioned request/response contract and change-application semantics are designed.

## Security boundary

The parser is data-only. Event execution is opt-in through an injected resolver; the sample resolver uses an explicit allowlist. Do not replace this with unrestricted reflection or arbitrary XAML type activation. A broader preview runtime must define an explicit policy for markup extensions, resources, assembly/type resolution, event handlers, and external data access.

## Verification

Verification on 2026-12-29, after the Runtime and first Grid implementation slices:

- Linux `dotnet build wcl/Wcl.sln --no-restore` succeeded with 0 warnings and 0 errors on the clean rebuild.
- `DOTNET_ROLL_FORWARD=Major dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj --no-build --no-restore` passed 32/32 tests.
- Tests cover parser property-element preservation, Grid row/column definitions, Auto/fixed/star sizing, nested grids, spans, invalid definitions, DependencyProperty behavior, visual-tree ownership, measure/arrange contracts, namescopes, and direct/tunnel/bubble routed events.
- The earlier PreviewHost was manually launched by the project owner on Linux; the newly updated two-row Grid sample still needs a fresh visual smoke test.

Useful commands:

    dotnet restore wcl/Wcl.sln
    dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj
    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj
    dotnet run --project wcl/Wcl.PreviewHost

These checks validate the prototype only. They do not prove broad WinUI API compatibility, pixel-identical rendering, arbitrary application/code-behind support, or integrated Designer preview.
