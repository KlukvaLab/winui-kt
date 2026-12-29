# Wcl.Runtime

`Wcl.Runtime` is the platform-independent home for WCL framework semantics. It must not reference Avalonia, WinUI, or Windows App SDK assemblies.

## Current DependencyProperty subset

- Typed descriptors are registered against an owner type and property name.
- Non-attached properties can be read/written only on instances of the registered owner type (including derived types).
- Attached properties can be stored on any `DependencyObject`.
- Effective values currently resolve in this order: visual-state overlays, local values, then the metadata default.
- `SetValue` updates the local value without replacing an active visual-state overlay. Change callbacks run only when the effective value changes.
- `ClearValue` removes the local value and reveals the active visual-state value or metadata default.
- `SetValueFromVisualState` / `ClearValueFromVisualState` manage temporary values keyed by a stable source token. Visual-state values override local values; multiple sources use most-recently-applied order as the current deterministic WCL policy.
- Clearing a visual-state source reveals the latest local value, including local changes made while the overlay was active.
- All sources use the registered property's validation predicate before mutating state. A descriptor instance is the identity key for the value stored on an object.

## Initial visual-state model

- `WclVisualStateGroup` owns uniquely named states and tracks one optional current state.
- A template root receives an ordered group collection through `WclVisualStateManager.GetVisualStateGroups(root)`; group names are unique within that collection.
- `WclVisualStateManager.GoToState(control, stateName)` searches the currently instantiated template root by state name and changes only the containing group. Different groups remain independently active.
- Unknown states return `false` without changing current states. State changes do not rebuild template visuals or invoke `OnApplyTemplate`.
- `WclVisualStateManager.Setter<TTarget, TValue>` creates a typed, allow-listed setter targeting a named template element and a registered dependency property. `GoToState` preflights target lookup, target type, and property validation before switching the group; the group's prior overlay is then cleared and the new state's setters are applied. Switching away reveals the latest local value. Different groups retain independent source tokens. Setter application is programmatic only; XAML parsing/materialization, transitions, triggers, and storyboards are not implemented yet.

## Explicitly deferred

This is not yet full WinUI `DependencyProperty` compatibility. Style values, inherited values, metadata overrides, coercion, read-only keys, property change reentrancy rules, animation and binding expressions are deferred. The visual-state overlay is a narrow prerequisite for VisualStateManager setters; the current most-recently-applied conflict rule across multiple overlays is a WCL policy and is not claimed to match WinUI.

## Initial visual-tree and layout primitives

`UIElement` maintains one visual parent and an ordered read-only child list. `WclPanel` and `WclContentPresenter` provide visual-child ownership helpers; adding an existing child to a second parent or creating a cycle is rejected. `WclContentPresenter.Content` accepts arbitrary data or a direct visual element; `PresentedContent` exposes the visual generated from that value. A programmatic `WclDataTemplate` factory can turn any data item into a visual element and is re-run when content or template changes. Without a template, visual content is used directly and non-null data is presented as text. `WclContentControl` builds on the same behavior with Padding-aware measurement and arrangement. `WclBorder` is the backend-neutral Border model; its Avalonia proxy renders the native Border while retaining WCL content ownership and layout. `FrameworkElement.Name` stores the backend-neutral XAML name. `WclNameScope` provides explicit, ordinal name registration and duplicate detection, and can be created from a visual subtree. Each `WclControl` owns an isolated `TemplateNameScope` for its current ControlTemplate instance; `FindTemplateName` resolves only within that instance. Replacing or clearing the template replaces the scope, so names from detached template visuals are no longer reachable through the control. `WclControl.GetTemplateChild` gives derived controls protected part lookup, and `OnApplyTemplate` runs after each template replacement or clear, once the new namescope is ready. Derived controls can declare `[WclTemplatePart]` metadata describing expected names and `UIElement` types. Required missing parts and type mismatches are exposed as structured, non-fatal validation issues; optional missing parts are accepted. These contracts are metadata and validation aids, not proof of WinUI template compatibility. `WclRoutedEvent` supports direct, tunnel, and bubble routes, class handlers, instance handlers, and the `Handled` / `handledEventsToo` behavior.

`FrameworkElement` exposes platform-neutral dependency properties for dimensions, margin, alignments, visibility, enabled state, and opacity. `Measure` / `Arrange` use `WclSize` and `WclRect`; the contract accounts for margins, collapsed visibility, and alignment, and exposes both the parent-assigned `LayoutSlot` and the resulting `ArrangedRect`. `WclStackPanel` implements vertical and horizontal stack measurement/arrangement, spacing, and collapsed-child exclusion. `UIElement.InvalidateMeasure` and `InvalidateArrange` invalidate the element and propagate to ancestors; framework layout properties and child-tree mutations trigger invalidation.

`WclButton` is a padded content control with arbitrary `Content`, `ContentTemplate`, visual-child ownership and a bubbling Click event. `WclTextBox` and `WclTextBlock` remain backend-neutral text models. `FrameworkElement.StateChanged` notifies adapters when framework properties such as enabled state, opacity, visibility, alignment or dimensions change; layout-affecting changes also invalidate measure or arrange. `WclButton.ClickEvent` is a bubbling WCL routed event. A backend reports native activation through `RaiseClick`, while text adapters can feed edits back through `UpdateTextFromPlatform`. Routed-event instance handlers may be attached to any `UIElement` in the route, not only to the event's owner type.

`WclGrid` owns its layout semantics independently of Avalonia. It supports mutable single-owner row/column definition collections, Pixel/Auto/weighted Star tracks, implicit definitions for an empty axis, the no-definitions overlay path, placement and span clamping, four cell measurement groups, the bounded Auto/Star cycle workaround, span-range coalescing by maximum desired size, per-definition Min/Max constraints, bounded weighted Star allocation, Star minimum retention, RowSpacing / ColumnSpacing, child margin/alignment delegation, and read-only `ActualWidth` / `ActualHeight`. Definition, spacing and placement changes invalidate layout. Definition mutations during an active Measure / Arrange pass are rejected before state changes. This is a compatibility-oriented first algorithm, not a claim of complete WinUI parity: layout rounding, exact native overflow redistribution, full Min/Max-aware span prioritization and target-version oracle coverage remain outstanding. Layout invalidation is surfaced through `UIElement.LayoutInvalidated`; the Avalonia presenter translates it into Avalonia measure/arrange invalidation so the host layout system schedules the next pass. Standalone Runtime consumers still own their layout scheduling. Routed-event dispatch is currently synchronous and follows the WCL visual-parent chain; dispatcher/thread-affinity and WinUI-specific input event semantics are not implemented yet.

The runtime remains independent of Avalonia and the XAML IR. `Wcl.Avalonia` adapts Grid and StackPanel IR nodes into WCL Runtime layout trees and maps Button / TextBox / TextBlock / Border / ContentPresenter state through backend proxies. Button activation is translated into a WCL routed Click event; Button, Border and ContentPresenter host generated visual content in Avalonia; TextBox text is synchronized in both directions, and TextBlock text is synchronized from WCL to Avalonia. `WclDataTemplate` is currently a programmatic runtime API; XAML `DataTemplate` parsing, resource lookup and template bindings are deferred. `WclAvaloniaPresenter` delegates layout to those WCL panels while native Avalonia controls provide intrinsic measurement and rendering. The legacy `BuildWindow` path remains available for direct Avalonia construction; the Preview Host uses `BuildRuntimeWindow`.

## Verification

```bash
dotnet build Wcl.Runtime/Wcl.Runtime.csproj
dotnet test Wcl.Tests/Wcl.Tests.csproj
```

## Resource dictionaries and scoped lookup

WclResourceDictionary stores non-null objects under ordinal string keys. Duplicate keys are rejected by Add; Set explicitly replaces a local value. AddMergedDictionary composes dictionaries without copying entries, rejects cycles, and notifies listeners when a merged dictionary changes. Lookup checks local entries first, then merged dictionaries in reverse declaration order, so later merged dictionaries take precedence.

Every FrameworkElement owns a Resources dictionary. TryFindResource / FindResource search the element's local dictionary and then walk its visual ancestors. This is the initial runtime scope contract; application-level resources and theme dictionaries are not implemented yet. The Avalonia runtime builder materializes only keyed SolidColorBrush, Thickness and finite non-negative Double resources into backend-neutral WclSolidColorBrush / WclThickness values or finite non-negative System.Double values. StaticResource is resolved for Background, Foreground, Padding, Margin, Width, Height and Opacity through the current element and parent scopes. Resource expressions remain static at build time: later dictionary mutations do not reapply already-resolved properties. XAML parsing and resource materialization never activate arbitrary CLR types.
