# WCL — WinUI XAML Compatibility Layer

WCL is a separate .NET runtime prototype that interprets a deliberately limited,
WinUI-shaped XAML subset and creates Avalonia controls. It is **not** WinUI 3,
does not load Microsoft.UI.Xaml, and does not provide binary or API compatibility
with the full WinUI runtime.

## Licensing and attribution

WCL is a compatibility implementation, not a Microsoft WinUI distribution. It currently uses Avalonia UI as its rendering backend. Avalonia is licensed under MIT; its copyright and license notice, along with the WinUI compatibility-reference attribution and the current scope of that reference, are recorded in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Preserve the notices when redistributing builds that include Avalonia. This notice file is not yet a complete inventory of every transitive dependency; review package metadata and include all required notices when producing a distributable application.

## Architecture

    WinUI-shaped XAML
          |
          v
      Wcl.Parser  ----> Wcl.IR
          |                |
          +----------------+
                           v
                     Wcl.Compat
                           |
                           v
                    Wcl.Avalonia
                     /       \
                    v         v
              Wcl.Runtime   Avalonia Controls
                    |         ^
                    +---> WclAvaloniaPresenter

- **Wcl.IR** — Avalonia-independent document, element, property, event and source-location records.
- **Wcl.Parser** — secure XML parsing into the IR. DTDs and external entity resolution are prohibited.
- **Wcl.Compat** — explicit element/property/event allow-list and WinUI-shaped type mapping.
- **Wcl.Avalonia** — adapts IR to WCL Runtime layout trees and renders them through Avalonia; it also retains a direct Avalonia builder path.
- **Wcl.Controls** — WCL Button, TextBox and ComboBox customization points backed by Avalonia controls.
- **Wcl.Theme** — light/dark theme selection, WCL resource tokens and baseline control sizing.
- **Wcl.PreviewHost** — standalone desktop preview executable.
- **Wcl.Tests** — parser and headless Avalonia backend tests.

The Kotlin xaml-core, designer-core and designer-app modules are not referenced by WCL.
No Designer IPC is introduced in this first vertical slice.

## Supported subset

Presentation namespace:

    http://schemas.microsoft.com/winfx/2006/xaml/presentation

XAML language namespace:

    http://schemas.microsoft.com/winfx/2006/xaml

Elements: Window, Grid, StackPanel, Border, ContentPresenter, TextBlock, Button, TextBox.

Common properties where appropriate: Width, Height, Margin, Padding, Background,
Foreground, HorizontalAlignment, VerticalAlignment, Text, TextWrapping, Content; Window.Title,
StackPanel.Orientation and StackPanel.Spacing are also supported. Grid supports
RowDefinitions, ColumnDefinitions, RowDefinition.Height / MinHeight / MaxHeight,
ColumnDefinition.Width / MinWidth / MaxWidth, RowSpacing, ColumnSpacing, and attached
Grid.Row, Grid.Column, Grid.RowSpan, and Grid.ColumnSpan on direct children.
Grid lengths support Auto, fixed pixel values, and weighted Star sizing. x:Name and the
unqualified Name alias are retained as the element name.

Button.Click is represented in the IR. Executing code-behind is deliberately
not automatic: the Avalonia builder requires an explicit IWclEventHandlerResolver
before it can connect a handler. WCL Button, CheckBox and TextBox are backed by Avalonia
controls. Button pointer, pressed, capture-loss, focus and enabled-state changes
drive the supported CommonStates / FocusStates visual-state groups. CheckBox state
and Click / Checked / Unchecked events synchronize through the WCL runtime model.
CheckBox templates also update `CommonStates`, `FocusStates`, and `CheckStates`
(`Unchecked`, `Checked`, `Indeterminate`) from pointer, focus, enabled and nullable
checked-state changes.

ControlTemplate supports a single visual root on Button and CheckBox, per-instance
namescopes, template-part validation, and a bounded VisualStateManager subset.
TemplateBinding supports common layout/surface properties, Focusable, TabIndex,
and `AutomationProperties.Name`, `HelpText`, and `AutomationId`; attached-property
paths are accepted as simple dotted identifiers. Values update live without
rebuilding the template. A visual child cannot be combined with an explicit
ControlTemplate. XAML visual states support literal Setter targets from
an explicit property allow-list. Button interaction automatically updates
CommonStates and FocusStates. A bounded `VisualTransition` supports one
`VisualTransition` per group with `GeneratedDuration` from zero to one minute;
its Avalonia backend animates supported `Opacity`, `Width`, `Height`, `Margin`,
and `Padding` setters (where the native target exposes the corresponding property). `From`, `To`,
`Storyboard`, keyframes and `StateTriggers` are not implemented.

Unknown elements, properties, event names, namespaces and invalid property values
produce diagnostics with source line/column information when available. They are
not silently dropped. The parser recognizes the narrow `{StaticResource Key}`
attribute syntax as a typed, data-only IR reference; it does not resolve the key,
execute the extension, or activate CLR types.

## Build and run

Requirements: .NET 10 SDK and a desktop session supported by Avalonia.

From the repository root:

    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj
    dotnet run --project wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj

The Preview Host defaults to its bundled Samples/Hello.xaml file and the light theme. A visual-state sample demonstrates independent `CommonStates` and `FocusStates` on a templated Button and automatic three-state CheckBox transitions; run `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/VisualStates.xaml` from the repository root. A second sample demonstrates scoped `StaticResource` values: run `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/Resources.xaml` to preview it. The sample uses SolidColorBrush, Thickness and x:Double resources for brushes, layout spacing, button dimensions and opacity. It uses `BuildRuntimeWindow`, so Grid and StackPanel geometry is calculated by WCL Runtime. Button, CheckBox, TextBox and TextBlock have WCL-owned state models; Border uses a WCL content-control model with single-child ownership and Padding-aware layout; ContentPresenter owns and lays out one visual child without padding. Avalonia adapters synchronize those properties, propagate Button Click through WCL routed events, and synchronize TextBox edits back into the runtime model. Framework properties including IsEnabled, Opacity and Visibility are mirrored to native controls. Native Avalonia controls provide leaf rendering and intrinsic measurement.
A custom document and theme can be selected with:

    dotnet run --project wcl/Wcl.PreviewHost -- --xaml ./path/to/view.xaml --theme dark

You can also pass the XAML path as the first positional argument.

## Explicit limitations

This prototype does not implement full Microsoft.UI.Xaml, WinUI binary compatibility,
COM/WinRT, full DependencyProperty precedence/inheritance, a full binding engine, general markup-extension
execution, arbitrary resource instantiation/resolution, styles from XAML, attached properties beyond Grid placement and the initial AutomationProperties
name/help-text/automation-id subset, the full WinUI template lifecycle,
Composition, VisualTransition, StateTriggers, Storyboard/keyframe animation,
code-behind compilation, navigation or arbitrary CLR
type activation. It does not execute markup extensions or instantiate types named by
untrusted XAML.

For documents received from users or remote peers, prefer
`BuildUntrustedRuntimeWindow(document)`. It creates a restricted builder that does
not resolve document event names, does not expose application resources, and does
not attach an application DataContext. The lower-level `allowDocumentEvents: false`
option is also available when constructing a builder manually. The default remains
enabled for trusted application XAML to preserve code-behind compatibility.

This restricted mode is a capability-reduction boundary, not an operating-system
sandbox: document-local resources and supported controls still render. Binding paths
created from the document can access only public properties explicitly marked with
`[WclBindingAccessible]`; every segment of a dotted path must be marked, and the rule
also applies to OneTime and TwoWay bindings (including write-back). Denied getters
are not invoked, and WCL checks access before attaching property-change subscriptions.
Trusted `BuildRuntimeWindow` bindings retain the normal public-property
behavior. If data must be shown, use a dedicated data-only projection with side-effect-free
getters and mark only the intended properties; never pass service containers,
filesystem/network clients, or other capability-bearing objects as DataContext.
The WCL Runtime object graph is thread-affine, not thread-safe: dependency-property
stores, visual-tree links, routed-event registrations, binding subscriptions, resource
scopes, and item-source snapshots are mutable without cross-thread synchronization.
Create and mutate a runtime tree, its DataContext objects, and observable source
collections on one owning UI thread. Avalonia adapters post native-control synchronization
to `Dispatcher.UIThread`, but this protects only native Avalonia controls; it does not
serialize Runtime mutations or make concurrent source writes safe. If background work
produces data, marshal the completed update to the owning UI thread before changing a
bound model or collection. XML escaping is not a security boundary and does not replace
these capability restrictions.

`BuildRuntimeWindow` accepts an optional `applicationTheme` argument (Light by default) to select the initial WCL theme inherited by the runtime visual tree. The runtime root's `RequestedTheme` can be changed later; theme-aware DynamicResource expressions refresh from the matching theme dictionaries. This selects WCL resource variants and does not change Avalonia's native application theme. The parser preserves keyed entries inside element-level `Resources` property elements as IR data and represents the narrow `StaticResource` and `DynamicResource` reference syntaxes as typed IR values. The runtime builder resolves StaticResource values at build time and materializes DynamicResource as live typed expressions for Background, Foreground, Padding, Margin, Width, Height and Opacity; expressions are attached after the complete visual/resource scope is assembled and are disposed when the Window closes. The runtime Avalonia builder currently materializes only `SolidColorBrush`, `Thickness` and `x:Double` resources and resolves references for `Background`, `Foreground`, `Padding`, `Margin`, `Width`, `Height` and `Opacity` within element and parent scopes. `WclAvaloniaBuilder` can also receive an application-level `WclResourceDictionary`; it is a fallback scope below Window resources and remains observable by programmatic DynamicResource expressions. The parser keeps the original source text and source coordinates, but it is not yet a lossless editing syntax tree. The Designer should continue to edit its authoritative
xaml-core model; a future bridge can exchange document text/diagnostics and explicit
IR edits over a versioned IPC protocol.


`TextBlock.TextWrapping` supports the `NoWrap` and `Wrap` values and defaults to
`NoWrap`, matching the WinUI default. A responsive text layout should set
`TextWrapping="Wrap"` and place the TextBlock in a parent that measures it with a
finite width (for example, a Star-sized Grid column or a vertical StackPanel).


The `Window` subset supports `MinWidth` and `MinHeight`, which are forwarded to
Avalonia's native window constraints. Use these to define a practical lower bound
for a layout that cannot yet adapt below a certain size; they do not replace
responsive layout or text wrapping.


The runtime XAML path supports a restricted Style/Setter subset. Styles can be implicit
by `TargetType` or referenced explicitly with `Style="{StaticResource Key}"`. Literal
setters cover common FrameworkElement properties, TextBlock text/wrapping and Padding
on Button, Border and TextBox. Target types and setter compatibility are validated;
local property values override style values, and visual-state overlays override both.
Selectors, BasedOn, triggers, dynamic style replacement and general object-valued setters
remain unsupported. Preview it with `wcl/Wcl.PreviewHost/Samples/Styles.xaml`.


`Wcl.Theme` supplies a WCL-owned Button template and WCL visual layers for TextBox and ComboBox. `WclPalette` centralizes semantic light/dark color tokens (window/surface/foreground/accent, border, hover/pressed/disabled surfaces, accent interaction colors and text selection), while `WclMetrics` centralizes shared control geometry (minimum sizes, padding, corner radii and normal/focus border thickness); `WclTheme.Apply` publishes both sets as typed application resources. `WclButton` has a WCL `Border`/`ContentPresenter` template, template-bound content and surface properties, and WCL palette states for pointer-over, pressed and disabled. `WclTextBox` deliberately retains Avalonia's native Fluent editing template and its required `TextPresenter` / `ScrollViewer` parts; WCL styles its surface, focus border, caret and selection palette through template-part selectors. `TextWrapping="Wrap"` is supported on both TextBlock and TextBox and is synchronized through the backend-neutral runtime property. For an editable multiline TextBox, set `AcceptsReturn="True"` as well; TextWrapping does not itself enable multiline editing. This preserves Avalonia's editing pipeline rather than replacing it with an incomplete template. Preview the Button and TextBox visuals with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ButtonTemplate.xaml` and `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/TextBox.xaml`. The ComboBox visual layer sets its WCL palette, sizing, padding, corner radius and pointer/focus/disabled states while retaining Avalonia's native ComboBox template and popup. WCL also styles its ComboBoxItem containers with hover, selected and disabled states; Avalonia continues to own popup placement and keyboard navigation. Preview it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ComboBox.xaml`. This is an initial WCL visual baseline, not full WinUI visual or accessibility parity.


`CheckBox` supports two-state and three-state operation. `IsChecked` is a nullable Boolean dependency property (`null` is indeterminate); `IsThreeState` enables native user interaction to cycle through the indeterminate state. Both properties accept literals and Style setters, and `IsChecked` supports OneWay/OneTime plus TwoWay Binding to writable Boolean or nullable-Boolean source properties. Platform and runtime values synchronize in both directions. `Click`, `Checked`, and `Unchecked` are routed through WCL; transitions to `true` raise `Checked`, transitions to `false` raise `Unchecked`, and transitions to or from `null` raise neither state event. WCL's indicator template renders a horizontal mark for indeterminate state. Command support and full WinUI focus/accessibility parity remain unsupported. Preview it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/CheckBox.xaml`.


`ScrollViewer` accepts a single content element and supports `HorizontalScrollBarVisibility`, `VerticalScrollBarVisibility` (`Disabled`, `Auto`, `Hidden`, `Visible`) and `BringIntoViewOnFocusChange`. WCL stores these values in its backend-neutral runtime model and applies them to the native Avalonia ScrollViewer; viewport measurement, extent/offset calculations, pointer/wheel scrolling and scrollbar interaction are delegated to Avalonia. This first wrapper intentionally reuses Avalonia's ScrollViewer template rather than claiming a WCL-owned WinUI template. `Offset`, `Extent`, `Viewport`, `ViewChanged`, zoom, snap points and nested scroll chaining policies are not exposed by the current WCL API. Preview it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ScrollViewer.xaml`.


`ComboBox` supports statically declared `ComboBoxItem` children and live OneWay `ItemsSource` bindings to `IEnumerable`, including observable collection updates and source replacement. `DisplayMemberPath` and inline `ItemTemplate`/`DataTemplate` bindings are supported; native Avalonia items retain original source objects for data templates. The WCL runtime owns the display snapshot and selected-index state, exposes `SelectedSourceItem`, preserves selection by source-object identity when observable entries are inserted or moved, clears selection when the selected source object is removed, synchronizes selection with the native ComboBox, and raises the WCL routed `SelectionChanged` event. `SelectedIndex` supports OneWay Binding, Style setters and TwoWay Binding when the source property has a public setter. Editable text, `SelectedValue`, grouping and virtualization are not supported. Preview it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ComboBox.xaml`.


`ItemsControl` supports static `TextBlock` children and a live OneWay `ItemsSource` binding to `IEnumerable`; observable collections refresh the native item list on collection changes and source replacement. `ItemsControl.ItemTemplate` accepts one inline `DataTemplate` with one or more visual roots; multiple roots are hosted in a vertical WCL `StackPanel`. Bindings inside that template resolve against each source object as its data context, and object instances are preserved in Avalonia's native item collection rather than flattened through `ToString()`. When no `ItemTemplate` is supplied, `DisplayMemberPath` creates a native text template for the specified property path. The template is recreated for each item and uses the existing restricted WCL binding engine. Typed item-container customization, selection, grouping, virtualization and cross-thread collection dispatch are not implemented. Preview the static subset with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ItemsControl.xaml`.


`ListView` supports static `ListViewItem` children and live OneWay `ItemsSource` bindings to `IEnumerable`, including observable collection updates and source replacement. `DisplayMemberPath` and inline `ItemTemplate`/`DataTemplate` bindings resolve against original source objects. WCL Runtime owns an immutable display snapshot, exposes `SelectedSourceItem`, preserves selection by source-object identity across observable insertions and moves (and clears it when the selected object is removed), and provides a single-selection `SelectedIndex` (`-1` means no selection), OneWay Binding/Style setters, TwoWay Binding when the source property has a public setter, and a routed `SelectionChanged` event with old/new item data. The Avalonia backend projects items into a native ListBox and synchronizes selection in both directions; Avalonia supplies item visuals and keyboard interaction. Multi-selection, grouping, virtualization and WinUI-specific selection/focus/accessibility semantics remain unsupported. Preview it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/ListView.xaml`.


`Binding Mode="OneTime"` resolves a public property path once after the runtime visual tree, namescopes and initial DataContext have been assembled. The captured value is applied with the existing `FallbackValue` / `TargetNullValue` rules; it does not subscribe to source `PropertyChanged`, `DataContextChanged`, namescope changes or visual-tree reparenting. This mode is available on the current runtime binding targets, including text/content, common FrameworkElement properties, `CheckBox.IsChecked`, and list selection indices where those targets are already supported. Default and explicit `OneWay` remain live. In addition to text/content and common FrameworkElement properties, OneWay bindings cover `TextBlock.TextWrapping`, `TextBox.TextWrapping`, `TextBox.AcceptsReturn`, `CheckBox.IsThreeState`, `Button`/`TextBox.Padding`, and `ScrollViewer` scrollbar visibility / `BringIntoViewOnFocusChange`, with changes synchronized to the native Avalonia controls. `TwoWay` is supported for `TextBox.Text`, `CheckBox.IsChecked`, `ComboBox.SelectedIndex`, and `ListView.SelectedIndex`, with platform-origin changes written back to a public source setter. The same source resolution modes (`DataContext`, `ElementName`, and `RelativeSource FindAncestor`) are supported for those targets; when an intermediate path object is replaced, subsequent writes use the new object.


### Keyboard focus and automation metadata

The initial input metadata subset accepts literal `Focusable` and `TabIndex` on supported controls and forwards them to Avalonia's native `InputElement`. A shown-window headless integration test exercises native Tab and Shift+Tab traversal across controls with non-sequential TabIndex values; this verifies the Avalonia backend's traversal behavior, not full WinUI focus-scope parity. It also accepts `AutomationProperties.Name`, `AutomationProperties.HelpText`, and `AutomationProperties.AutomationId`, which are attached to the corresponding native control. WCL's Button template renders a focus border; its CheckBox template highlights the indicator while focused; and WclTextBox applies a WCL focus border over Avalonia's native editing template. ComboBox and ListView retain Avalonia's native focus visuals and keyboard handling. `Focusable`, `TabIndex`, and `AutomationProperties.Name`/`HelpText`/`AutomationId` are WCL runtime dependency properties. They accept literal values, OneWay/OneTime Binding paths, and Style setters, so local values override style values and `ClearValue` reveals the style again. They are not TwoWay targets. This does not yet establish full WinUI focus-navigation parity or screen-reader behavior; those require platform-specific desktop and assistive-technology testing. Preview the sample with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/FocusAccessibility.xaml`.


Grid's weighted Star tracks account for `RowSpacing` and `ColumnSpacing` during both Measure and Arrange; child measure constraints now match the corresponding final cell sizes. Regression cases cover zero and infinite available sizes, Pixel/Auto/Star mixtures, zero-weight and min/max-bounded Star tracks, empty axes, row and column spans, collapsed children, narrow host sizes and repeated resizes. Avalonia headless integration tests also exercise `Window.Show()`, window resize, automatic layout passes, nested presenter bounds, wrapped-text remeasurement, and Margin ownership using `ResponsiveLayout.xaml`. A nested presenter does not independently measure the WCL runtime root; the ancestor WCL panel owns that pass. WCL applies Margin during its own layout and clears it on native hosted controls to avoid a second inset. Headless tests do not establish platform-windowing, DPI, or pixel-rendering correctness. Per-element clipping and exact WinUI span/min-max prioritization are still outside the current compatibility claim.


Binding and source-observer lifecycle is explicitly disposable: `DisposeBindings()` walks a FrameworkElement subtree, detaches Binding and DynamicResource expressions plus `ItemsSource` collection/item-property observers, generated DataTemplate visuals are cleaned up after a replacement is successfully installed (a rejected visual-parent replacement keeps the old visual's bindings, and returning the same visual instance does not dispose it), and `BuildRuntimeWindow` disposes the runtime root when the native Window closes. A failed initial path read or target apply rolls back any subscriptions established while constructing the binding; TwoWay target-value subscriptions are added only after the initial source value succeeds; only explicit platform-origin changes write back to the source.

### Menu flyouts

The runtime builder supports a bounded `Button.Flyout` subset with static
`MenuFlyoutItem`, `ToggleMenuFlyoutItem`, `RadioMenuFlyoutItem`,
`MenuFlyoutSubItem` and `MenuFlyoutSeparator` entries. Menu entries accept
literal `KeyboardAcceleratorTextOverride` as display metadata. Executable
shortcuts use the separate `KeyboardAccelerators` property element with one or
more `KeyboardAccelerator` children, each declaring literal `Key` and optional
`Modifiers` (`Control`, `Shift`, `Menu`, `Windows`). The owning Window dispatches
matching key-down events to enabled menu entries, including nested submenu
entries. Duplicate key/modifier combinations in one Window are rejected with a
source-aware error. `KeyboardAcceleratorTextOverride` does not register a
shortcut by itself.
Items require literal `Text`, optionally accept a literal glyph through `Icon`
and `IsEnabled`, and may declare a `Click` handler resolved by the host.
`ToggleMenuFlyoutItem` additionally supports the literal Boolean `IsChecked`;
the Avalonia backend uses its native checkable `MenuItem` mode so the checked
state can be toggled through normal menu interaction. `RadioMenuFlyoutItem`
supports literal Boolean `IsChecked` and optional literal `GroupName`; radio
items with the same group name are mutually exclusive. `MenuFlyoutSubItem`
supports recursively nested static menu entries (up to eight submenu levels),
including separators and toggle entries. Dynamic collections and standalone
flyouts are not supported. The feature is available
through `BuildRuntimeWindow`, not the legacy direct builder.

`ItemsControl.ItemsSource` supports a live OneWay binding to `IEnumerable`; when the source implements `INotifyCollectionChanged`, additions, removals, resets and source replacement refresh the presented item snapshot. `ItemsControl.ItemTemplate` supports an inline `DataTemplate` with one or more visual roots and item-level Binding paths; multiple roots are hosted in a vertical `StackPanel`. Typed item-container generation, selection, grouping, virtualization and cross-thread collection dispatch remain unsupported.


`ItemsControl`, `ListView`, and `ComboBox` share the backend-neutral `WclItemsSourceView` for source snapshots, observable collection and item-property subscriptions, and dotted `DisplayMemberPath` projection; each control retains its own item wrappers and selection semantics. The controls support live OneWay `ItemsSource` bindings to `IEnumerable`, observable collection refresh, `DisplayMemberPath` where applicable, and inline `ItemTemplate`/`DataTemplate` with item-level bindings. The Avalonia item collection retains original source objects when `ItemTemplate` or `DisplayMemberPath` is active. Both controls expose a text-oriented `SelectedItem` snapshot and `SelectedSourceItem` for the original object at the selected index; `SelectedIndex` synchronizes with native Avalonia selection in both directions. Existing static `ListViewItem` content and single-index selection remain supported. Multi-selection, grouping, virtualization and cross-thread collection dispatch are not implemented.


### ListView GridView parsing

The parser and backend-neutral IR recognize a restricted `ListView.View` / `GridView.Columns` declaration. Each `GridViewColumn` currently supports a literal `Header`, a simple `{Binding Path}` `DisplayMemberBinding`, and an optional positive numeric `Width`. Column declarations are retained as `WclGridViewDefinition` and `WclGridViewColumnDefinition` in the IR. This is parser/IR support only: the Avalonia backend does not yet render column headers or tabular item rows.

### UI-thread synchronization for dynamic item controls

`ListView`, `ComboBox`, and `ItemsControl` marshal native Avalonia synchronization to `Dispatcher.UIThread` when their runtime state changes off the UI thread, coalescing bursts into a pending UI callback per control. The callback reads the latest state instead of capturing an older snapshot. While detached, both direct UI-thread synchronization and queued callbacks are skipped; reattaching the control requests a fresh synchronization. Headless integration regression cases cover worker-thread notifications while attached, queued-update suppression during detach, and latest-state synchronization on reattach for `ItemsControl`, `ComboBox`, and `ListView`. They also verify that `Window.Close()` detaches the collection observer and every per-item `INotifyPropertyChanged` observer. The tests use dedicated worker threads and explicitly pump the Avalonia UI dispatcher. This protects native Avalonia control mutation, but the notification has already reached the backend-neutral Runtime model: its snapshot, selection, and binding state are not protected by a dispatcher or locks. The supported contract is single-thread ownership of the complete Runtime object graph. Do not mutate a source collection or a bound model from a worker thread merely because the Avalonia adapter posts its native update; marshal the mutation itself to the owning UI thread.


### IR materialization limits

Before either Avalonia builder starts recursive control creation, it iteratively validates the complete reachable IR graph, including ordinary children, property-element items, and inline DataTemplate/ControlTemplate visual roots. Materialization is limited to 128 nested visual/template levels and 100,000 element occurrences. Cyclic IR graphs are rejected before materialization. This protects the backend from manually constructed or otherwise non-parser-produced IR that bypasses the parser's XML limits. Repeated references are counted for each materialization occurrence; normal parsed XAML is a tree and does not share nodes.


`WclXamlParser.ParseFile` checks the opened file length and also enforces byte and decoded-character limits while reading. The bounded read prevents a file that grows or is replaced after an initial metadata check from bypassing the 64 MiB byte cap; BOM-based UTF encodings remain supported.
