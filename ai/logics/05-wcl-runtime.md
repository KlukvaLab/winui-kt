# 05 — WCL Avalonia runtime prototype

- **Status:** working Avalonia preview prototype; runtime, templates, theme-aware resources and a bounded visual-state subset are implemented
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
- `Wcl.PreviewHost` is a standalone executable; the Kotlin Designer is not yet connected.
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

## Runtime template foundation

The backend-neutral runtime provides per-instance ControlTemplate namescopes, protected `GetTemplateChild` lookup, and an `OnApplyTemplate` hook invoked after the template visual tree and namescope are refreshed. Derived controls may declare `[WclTemplatePart]` metadata describing expected names and `UIElement` types. Required missing parts and type mismatches are exposed as immutable diagnostics with stable codes, warning severity, and change notifications; optional parts may be absent. Duplicate names and templates returning no root throw `WclTemplateValidationException` with error-severity diagnostics. The contract is WCL-owned and does not assume WinUI's built-in part names or types.

Visual-state support includes backend-neutral groups/states, manual and group-scoped `GoToState`, typed Setter application with local-value restoration, safe XAML materialization of `VisualStateManager.VisualStateGroups`, and automatic Button CommonStates / FocusStates transitions through Avalonia pointer and focus events. A bounded `VisualTransition` subset accepts one `VisualTransition GeneratedDuration` per group (0–60 seconds) and applies Avalonia transitions to named targets using `Opacity`, `Width`, `Height`, `Margin`, or supported native `Padding` setters. WCL framework-property updates are mirrored to native controls so those transitions observe state changes; when groups share a target/property, each group selects its own duration before applying setters. `From`, `To`, Storyboard, keyframes, StateTriggers and a complete WinUI template lifecycle are not implemented. The sample is `wcl/Wcl.PreviewHost/Samples/VisualStates.xaml`.

## Styling and interaction findings

`WclButton` and `WclTextBox` reuse Avalonia's base style keys via `StyleKeyOverride`. This allows the Avalonia Fluent theme to find the native Avalonia templates for those derived controls. The current screenshot confirms the controls render and receive input on a Linux desktop, including an editable TextBox and a click that updates the button label.

This is **not WinUI visual parity**. The controls currently inherit Avalonia styling and Avalonia behavior. Their visual appearance, spacing, state transitions, metrics, and interaction semantics are not claimed to match WinUI. WinUI-specific templates and behavior belong to the larger runtime work described in note 06.

## Designer integration

No IPC or Designer changes are part of this milestone. The WCL document retains its original source text and element/property locations. The Kotlin `xaml-core` remains the authoritative editable document model until a versioned request/response contract and change-application semantics are designed.

## Security boundary

The parser is data-only. Event execution is opt-in through an injected resolver; the sample resolver uses an explicit allowlist. Do not replace this with unrestricted reflection or arbitrary XAML type activation. A broader preview runtime must define an explicit policy for markup extensions, resources, assembly/type resolution, event handlers, and external data access.

## Verification

The runtime template-part contract, stable diagnostic codes/severities, diagnostic snapshot notifications, invalid template-root handling, and visual-state model are covered by backend-neutral tests. Binding is one-way by default and accepts explicit `Mode=OneWay`. Explicit `Mode=TwoWay` is currently materialized only for `TextBox.Text`: platform edits write to the final public source property, and source `INotifyPropertyChanged` changes refresh the TextBox. Non-string scalar write-back uses invariant conversion; invalid intermediate scalar text is ignored, nullable scalar properties accept empty text as null, and the final source property must be publicly writable. Unsupported TwoWay targets are rejected. OneTime remains unsupported. Scalar `FallbackValue` and `TargetNullValue` (including `{x:Null}`) are supported: fallback is used for unavailable sources/paths, target-null for a successfully resolved null terminal property. It supports dot-separated public property paths with DataContext, namescope-backed `ElementName`, and visual-ancestor `RelativeSource FindAncestor` sources. ElementName references may point forward to a later name registration; ancestor bindings re-resolve when any ancestor relationship in the target subtree changes. The native Window root is not in the WCL runtime visual tree, so ElementName references to its name are rejected explicitly. FrameworkElement sources also observe DataContextChanged when a path traverses DataContext. Runtime FrameworkElement sources notify through `StateChanged`, while application data sources use `INotifyPropertyChanged`. The current Avalonia builder binds these sources to TextBlock.Text, TextBox.Text, and Content on Button, Border, and ContentPresenter, plus common FrameworkElement properties Width, Height, Margin, HorizontalAlignment, VerticalAlignment, IsEnabled, Opacity, and Visibility (OneWay only); content values flow through the existing WCL content-presentation path. Theme-aware lookup is backend-neutral: RequestedTheme inherits through the visual tree, a root defaults to Light, and dictionaries resolve local entries before matching theme, Default fallback, and reverse-ordered merged dictionaries. Typed DynamicResource expressions refresh on dictionary mutations, effective-theme changes, and visual reparenting; The Avalonia builder now accepts an application-level `WclResourceDictionary` as a fallback scope below Window and element resources; it participates in StaticResource resolution and live programmatic DynamicResource lookup. XAML DynamicResource parsing and runtime materialization are implemented for the documented property subset. `BuildRuntimeWindow` accepts an initial `applicationTheme` (Light by default) and applies it to the runtime root, so descendants inherit the selected theme. Changing the runtime root's `RequestedTheme` later refreshes live DynamicResource values from theme dictionaries. The Avalonia native theme itself is not switched by this option; it controls WCL theme-aware resource resolution. Avalonia builder tests cover XAML state materialization and supported setters; PreviewHost provides a manual desktop sample. Automatic pointer/focus transitions are implemented for the WCL Button proxy only. CI results must be checked against the exact head SHA before any PR is merged.

### Preserved historical verification baseline

The following record is retained from the original Runtime/Grid implementation milestone; it is historical evidence, not a claim about the current expanded test suite:

- Linux `dotnet build wcl/Wcl.sln --no-restore` succeeded with 0 warnings and 0 errors on the clean rebuild.
- `DOTNET_ROLL_FORWARD=Major dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj --no-build --no-restore` passed 32/32 tests.
- Tests covered parser property-element preservation, Grid row/column definitions, Auto/fixed/star sizing, nested grids, spans, invalid definitions, DependencyProperty behavior, visual-tree ownership, measure/arrange contracts, namescopes, and direct/tunnel/bubble routed events.
- The earlier PreviewHost had been manually launched by the project owner on Linux; the then-new two-row Grid sample still needed a fresh visual smoke test.

Useful commands:

    dotnet restore wcl/Wcl.sln
    dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj
    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj
    dotnet run --project wcl/Wcl.PreviewHost

These checks validate the prototype only. They do not prove broad WinUI API compatibility, pixel-identical rendering, arbitrary application/code-behind support, or integrated Designer preview.


Runtime binding lifecycle: `FrameworkElement.DisposeBindings()` recursively detaches registered binding expressions. The Avalonia runtime builder calls it when its Window closes so long-lived application resource dictionaries do not retain closed runtime trees through DynamicResource subscriptions.
