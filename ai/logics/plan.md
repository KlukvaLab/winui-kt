# WCL implementation plan

- **Status:** active roadmap; Phase 3 framework/runtime semantics in progress, with template and visual-state foundations implemented
- **Last reviewed:** 2026-12-30
- **Scope:** WCL sidecar under `wcl/`; Kotlin Designer modules remain independent unless a later integration milestone explicitly changes that boundary.

## Product direction

WCL is a data-safe, WinUI-XAML-compatible runtime whose first rendering backend is Avalonia. The goal is to reproduce a useful subset of WinUI's XAML, object, property, layout, control, resource, binding, input, and visual semantics—not to reimplement DirectX/Windows composition or claim binary compatibility with arbitrary WinUI applications.

The runtime model must not depend on Avalonia. Avalonia-specific objects belong behind `Wcl.Avalonia`. The parser must not instantiate CLR types or execute markup extensions, event handlers, or arbitrary application code.

## Milestones

### Phase 0 — Stabilize the vertical slice

- [x] Keep parser, IR, compatibility registry, Avalonia builder, preview host, and headless tests in separate projects.
- [x] Verify Linux build and headless tests on B85M.
- [x] Verify an actual Preview Host launch and basic button interaction on a Linux desktop (user-confirmed).
- [x] Correct stale prototype notes and keep this plan linked from `ai/logics/`.

**Exit criteria:** documented current state; reproducible build/test commands; no claim of full WinUI compatibility.

### Phase 1 — Runtime foundation

- [x] Add `Wcl.Runtime`, with no Avalonia package or project reference.
- [x] Implement `DependencyObject`, `DependencyProperty`, metadata, validation, change callbacks, local values, defaults, and clear-value behavior.
- [x] Add owner/attached-property registration semantics and tests for them.
- [x] Document full property precedence and inheritance as deferred; retain a narrow local/visual-state overlay as a separate template prerequisite.
- [x] Document public API and invariants in `wcl/Wcl.Runtime/README.md`.

**Exit criteria:** Runtime builds independently; tests prove default/local/clear/validation/callback and attached-property behavior; dependency graph confirms no Avalonia reference.

### Phase 2 — XAML document semantics and layout

- [x] Extend IR to preserve property-element nodes and attached-property attributes without losing source locations.
- [x] Parse `Grid.RowDefinitions` / `Grid.ColumnDefinitions` and `RowDefinition` / `ColumnDefinition`.
- [x] Implement the initial Grid sizing (`Auto`, pixel, star), row/column placement and spans in the preview model/backend.
- [x] Map Grid definitions and attached placement to Avalonia Grid only in the backend.
- [x] Add parser, layout translation, and headless tests for multiple rows/columns, attached properties, and invalid definitions.

**Implementation criteria:** parser/backend tests cover the documented two-row layout and no attached property is silently ignored. **Manual check completed:** user confirmed the header and button appear in the intended two rows and the button receives clicks.

### Phase 3 — Framework element and visual tree

- [x] Define initial WCL `UIElement`, `FrameworkElement`, panel/content abstractions, parent ownership, cycle prevention, and namescope independent of Avalonia.
- [x] Add an initial backend-neutral `Measure` / `Arrange` contract and geometry types.
- [x] Define direct/tunnel/bubble routed-event dispatch, class-handler ordering, handled state, and handled-events-too semantics independent of Avalonia.
- [x] Implement initial vertical/horizontal StackPanel measure/arrange algorithms, spacing, collapsed-child exclusion, margin consumption, and alignment geometry.
- [x] Add TextBlock `NoWrap` / `Wrap` semantics and verify width-sensitive remeasurement in the Avalonia host.
- [x] Support Window `MinWidth` / `MinHeight` constraints and verify they reach the native Avalonia window.
- [ ] Complete resize-focused layout validation across Grid track types, nested panels, min/max constraints, and small-window overflow/clipping behavior. Regression coverage now includes zero/infinite constraints, Pixel/Auto/Star combinations, empty axes, spans, collapsed children, row/column spacing and repeated host-size Measure/Arrange passes. Nested Grid/StackPanel remeasurement, narrow-window MinWidth overflow and Avalonia presenter resize are also covered; the root presenter clips overflow at the Window content viewport; per-element clipping parity remains open.
- [x] Implement Grid measure/arrange algorithms and connect WCL runtime geometry to the Avalonia backend.
- [ ] Define focus, enabled-state inheritance, padding, clipping, and transforms behavior.

### Phase 4 — Resources, styles, and templates

- [x] Preserve element-level resource dictionary entries and `x:Key` in the parser IR.
- [x] Add backend-neutral runtime resource dictionaries, merged dictionaries, and visual-ancestor scoped lookup.
- [x] Parse the narrow `{StaticResource Key}` syntax into a typed, data-only IR reference without executing markup extensions.
- [x] Resolve a safe `StaticResource` subset for `Background` / `Foreground` in the Avalonia runtime builder, including local and parent scopes.
- [x] Add `Thickness` resource materialization and resolve `Padding` / `Margin` references.
- [x] Add finite non-negative `x:Double` resource materialization and resolve `Width`, `Height` and `Opacity` references.
- [x] Add backend-neutral theme dictionaries (Default/Light/Dark/HighContrast), inherited RequestedTheme / ActualTheme, visual-scope theme-aware lookup, and disposable typed DynamicResource expressions that refresh on dictionary, theme, and reparenting changes.
- [x] Parse typed XAML DynamicResource references and materialize the supported property subset as live Avalonia runtime bindings.
- [x] Inject application resources as the lowest-precedence scope and allow BuildRuntimeWindow to select the initial application theme for the runtime tree; changing the root RequestedTheme refreshes live theme resources.
- [x] Add an initial Style/Setter subset with implicit TargetType styles, explicit StaticResource style references, target/property validation, typed common setters, and dependency-property style-source precedence. Selectors, BasedOn, triggers, dynamic replacement and broad property coverage remain deferred.
- [x] Materialize typed DataTemplate IR for Button and ContentPresenter in the Avalonia runtime path, including inherited content DataContext and parent resource scopes.
- [x] Add an initial Button ControlTemplate path with one visual root, template replacement, and recursive binding cleanup.
- [x] Extend TemplateBinding to Content, Padding, Width, Height, Margin, alignments, Visibility, IsEnabled, Opacity, Focusable, TabIndex, and AutomationProperties.Name / HelpText / AutomationId, with live updates and target-property validation. The parser accepts simple dotted attached-property paths only.
- [x] Add per-instance ControlTemplate namescopes, runtime element names, duplicate-name validation, and scope replacement when a template is replaced.
- [x] Add protected template-part lookup and an `OnApplyTemplate` lifecycle hook invoked after replacement or clearing.
- [x] Add declarative `[WclTemplatePart]` contracts with required/optional part validation and structured diagnostics.
- [x] Add dependency-property value-source precedence for local and visual-state values.
- [x] Add backend-neutral visual-state groups, states, and manual/group-scoped `GoToState` against the current template root.
- [x] Implement typed setter target resolution, safe XAML materialization, and local-value restoration.
- [x] Define deterministic cross-group overlay precedence as a WCL policy; roll back individual value-source mutations when property-changed callbacks throw.
- [x] Drive Button CommonStates / FocusStates from Avalonia pointer, capture, focus and effective inherited enabled-state changes.
- [x] Enforce one-root ownership for visual-state groups, unique state names across each template collection, and group state-change notifications.
- [x] Retain values in both public typed Setter factories, validate values during template materialization, and support nullable dependency-property values.
- [x] Make multi-property state transitions transactional across callback failures, with reverse-order rollback and conflict tests.
- [x] Add structured runtime diagnostics for programmatic templates: stable codes/severity, immutable snapshots and change notifications for template-part warnings, plus typed validation exceptions for duplicate names and missing roots.
- [x] Add a bounded `VisualTransition` subset: one `GeneratedDuration` per group, applied to supported Avalonia opacity/layout setters; defer Storyboard/keyframe animation and automatic StateTriggers.
- [ ] Expand template support to additional owners, template resources, selectors, and full WinUI lifecycle semantics.
- [x] Add the first WCL-owned Button template with template-bound content/surface properties and WCL pointer-over, pressed, and disabled palette states. Add a WCL TextBox visual layer (surface, pointer-over surface/border, focus border, caret and selection palette) by styling Fluent template parts while retaining Avalonia's required TextPresenter/ScrollViewer editing pipeline; support TextWrapping and AcceptsReturn for multiline editing. A fully independent TextBox template remains deferred until parity can be demonstrated.

**Exit criteria:** a sample can define and resolve local resources/styles predictably; unsupported template features produce source-aware diagnostics.

### Phase 5 — Controls and input

- [x] Add CheckBox with a WCL-owned indicator template, nullable `IsChecked`, `IsThreeState`, and Click/Checked/Unchecked event paths. Three-state interaction and indeterminate visuals are supported; TwoWay `IsChecked` accepts writable Boolean or nullable-Boolean source properties. Complete focus/accessibility semantics remain deferred.
- [x] Add an initial ScrollViewer wrapper with single content, scrollbar visibility and bring-into-view settings, delegating viewport/offset/scrollbar mechanics to Avalonia.
- [x] Add an initial ComboBox subset with static ComboBoxItem strings, backend-neutral SelectedIndex, OneWay/TwoWay Binding and Style setters, and routed SelectionChanged; Avalonia supplies popup and keyboard interaction. Add WCL ComboBox and ComboBoxItem visual layers for palette, sizing, surface shape and pointer/focus/selected/disabled states without replacing the native popup template. Centralize light/dark semantic colors in WclPalette and publish them as application resources.
- [x] Add initial ItemsControl support and live `ItemsSource` OneWay binding to `IEnumerable`; sources implementing `INotifyCollectionChanged` refresh on collection changes and source replacement. Add inline `ItemTemplate`/`DataTemplate` support with one or more visual roots (multiple roots are wrapped in a vertical StackPanel) and data-context bindings against each original source object. `DisplayMemberPath` is also supported as a fallback text template when `ItemTemplate` is absent. Typed containers, selection, grouping, virtualization and cross-thread collection dispatch remain deferred.
- [x] Add an initial ListView subset with static ListViewItem strings, backend-neutral single SelectedIndex, OneWay Binding/Style setters, routed SelectionChanged, and native Avalonia ListBox interaction. ItemsSource, templates, multi-selection and WinUI-specific accessibility semantics remain deferred.
- [x] Add a bounded Button.Flyout subset with static MenuFlyoutItem, ToggleMenuFlyoutItem, RadioMenuFlyoutItem, MenuFlyoutSubItem and MenuFlyoutSeparator entries. Literal Text, optional glyph Icon and IsEnabled, literal Boolean IsChecked, radio GroupName exclusivity, displayed key gesture metadata, actual `KeyboardAccelerator` dispatch, and explicit Click handler resolution are supported. Literal `KeyboardAccelerators` property elements accept `Key` and `Modifiers`; the Window routes matching key-down events to enabled menu items, and duplicate gestures within one Window are rejected. Avalonia native Flyout/MenuItem provide popup and checkable menu interaction; recursive submenus are limited to eight levels and dynamic collections remain deferred. Runtime builder only.
- [ ] Expand controls incrementally: NavigationView based on demand.
- [x] Add a keyboard/accessibility bridge: WCL dependency properties for Focusable, TabIndex and AutomationProperties Name/HelpText/AutomationId, supporting literals, OneWay/OneTime Binding and Style setters with local-over-style precedence. Native Avalonia controls retain keyboard/focus behavior; these properties are not TwoWay targets. Keep visible WCL focus indicators for Button and CheckBox.
- [ ] Verify assistive-technology exposure on supported desktop platforms and implement the remaining WinUI-specific focus/accessibility semantics. Native Tab / Shift+Tab traversal order is now covered by a shown-window headless integration test, including non-sequential TabIndex values.
- [ ] Keep control semantics in WCL and rendering details in the backend.

### Phase 6 — Binding and application integration

- [x] Add inherited runtime DataContext with local override/clear behavior and change notifications.
- [x] Parse a data-only single-property Binding path and resolve it for TextBlock.Text / TextBox.Text in the Avalonia runtime builder.
- [x] Add `Binding Mode=OneTime` as a deferred snapshot after initial tree/namescope/DataContext assembly, without source, DataContext, namescope or visual-tree subscriptions; preserve FallbackValue and TargetNullValue. It is materialized across the currently supported runtime binding targets.
- [x] Add binding disposal/error lifecycle guarantees: Dispose is idempotent, recursive subtree cleanup detaches every observable binding path and DynamicResource expression, ListView/ItemsControl/ComboBox dispose their ItemsSource collection and per-item property observers, successful generated-content replacement cleans its old subtree only after visual ownership validation; rejected reparent/cycle attempts preserve the previous subtree and bindings; a template that returns the same visual instance does not dispose that still-present subtree. Window close cleans the runtime root, and failed initial Binding/TemplateBinding path or target-apply operations roll back any subscriptions; later live TemplateBinding apply failures are contained and can recover on a subsequent source update. OneTime adds no source subscriptions.
- [x] Extend TwoWay Binding to `CheckBox.IsChecked`, `ComboBox.SelectedIndex`, and `ListView.SelectedIndex` through explicit platform-origin target changes, without binding-application echo loops. Regression coverage includes DataContext, ElementName and RelativeSource sources plus intermediate-object replacement. `TextBox.Text` retains scalar and nullable write-back behavior; all TwoWay paths require a public source setter.
- [ ] Extend Binding validation and target coverage further. Explicit/default OneWay, OneTime, scalar FallbackValue/TargetNullValue, and the current constrained TwoWay targets are materialized. OneWay targets include common FrameworkElement properties (Width, Height, Margin, alignments, IsEnabled, Opacity, Visibility), including panel and Border paths with native alignment synchronization. Added live OneWay bindings for TextBlock/TextBox.TextWrapping, TextBox.AcceptsReturn, CheckBox.IsThreeState, Button/TextBox.Padding, and ScrollViewer scrollbar visibility / BringIntoViewOnFocusChange; remaining control-specific properties and conversion/error-policy parity are open.
- [x] Add one-way `ElementName` bindings through active namescopes and `RelativeSource FindAncestor` with `AncestorType` / `AncestorLevel`; re-resolve on name registration and visual-tree reparenting. The current Avalonia builder materializes these sources for `TextBlock.Text`, `TextBox.Text`, and `Content` on Button, Border, and ContentPresenter.
- [ ] Research `x:Bind` separately; it requires compile-time code generation and is not part of the initial runtime subset.
- [ ] Define a versioned Designer ↔ WCL request/response contract and preview update lifecycle before IPC work.
- [ ] Keep Kotlin `xaml-core` authoritative for editing and round-trip preservation.

### Phase 7 — Composition, animation, and compatibility hardening

- [ ] Add a practical subset of transforms, opacity, clipping, transitions, and animations using Avalonia facilities.
- [ ] Evaluate effects and advanced composition features individually; do not promise full Microsoft.UI.Composition compatibility.
- [ ] Maintain a compatibility matrix for supported, partial, unsupported, and intentionally unsafe features.
- [ ] Add support compiling for lib [compose-fluent/kotlin-winrt](https://github.com/compose-fluent/kotlin-winrt) on Linux.
- [ ] Add cross-platform CI and real desktop smoke tests where runners permit.

**Exit criteria:** documented feature matrix, reproducible CI, and clear compatibility claims.

## Deferred issue: lower content clipped in responsive layout

- **Status:** open; investigate after the current unrelated runtime/control work. Do not mark the responsive-layout milestone complete yet.
- **Observed:** in the desktop `ResponsiveLayout.xaml` preview, narrowing the window now allows the upper paragraph to wrap correctly, but the lower content is still visibly cut off to a thin horizontal strip. The issue is therefore not resolved by the nested-presenter measure ownership fix in `11813d6`.
- **Current evidence:** earlier headless geometry assertions passed while the user's screenshot still showed clipping. A subsequent Skia-enabled diagnostic run found a lower `TextBlock` with zero native `Bounds.Height` / `DesiredSize` at a short viewport even though its containing lower `Border` and WCL Grid row had positive geometry. This is a lead, not yet a proven root cause.
- **Required investigation:** capture deterministic Skia frames at the original and narrow sizes; inspect lower `Border`, child `TextBlock`, WCL `LayoutSlot` / `ArrangedRect`, native `Bounds`, coordinate transforms and effective clip regions. Determine whether the lost content comes from measure, arrange, child ownership, clipping, or render invalidation.
- **Acceptance criteria:** a regression test must demonstrate visible lower-content pixels in the rendered frame at the reproducing size and verify that clipping occurs only where the intended viewport / element clip requires it. Also retain geometry assertions and manually recheck the Preview Host on desktop.
- **Product impact:** severity is not yet established. The current sample proves a visible defect, but it does not yet show whether common application layouts will encounter it. Keep this item separate from general Grid support and do not infer broad usability from headless geometry tests alone.

## Engineering rules

1. `Wcl.IR` and `Wcl.Runtime` must not reference Avalonia or WinUI assemblies.
2. `Wcl.Parser` parses data only. It never performs type activation or executes XAML code.
3. Unsupported syntax/properties must fail with source-aware diagnostics; never silently drop semantics.
4. Add tests with each behavior. A project compiling is not proof of compatibility.
5. Keep each milestone small enough to review and revert independently.
6. Update this plan and the relevant `ai/logics` note in the same change that materially changes implementation status.
7. Do not modify existing Kotlin modules as part of WCL runtime work unless a separately reviewed integration milestone requires it.

## Current execution queue

1. Continue general responsive layout hardening, but defer the specific lower-content clipping defect to the investigation recorded above. Preserve it as an open release blocker for responsive-layout confidence; do not let unrelated Grid tests close it.
2. Extend WCL-owned templates beyond Button. CheckBox now accepts the same bounded one-root ControlTemplate path and TemplateBinding subset, and its CommonStates / FocusStates / three-value CheckStates update from native input and runtime state. TemplateBinding now also carries focus order and UI Automation metadata to template visuals. Template resources, selectors, and full WinUI lifecycle semantics remain deferred. TextBox now has WCL base, pointer-over, focus and disabled visual styling over Avalonia's native editing template; a fully independent template remains deferred until the complete editing interaction contract can be preserved and tested.
3. Validate assistive-technology exposure in real desktop sessions. Basic Focusable, TabIndex and AutomationProperties mapping exists, and native Tab / Shift+Tab traversal order is covered by a shown-window integration test; full WinUI focus and accessibility parity remains open.
4. Extend Binding validation and target coverage beyond the current OneWay/OneTime/TwoWay subset. The untrusted-document path now requires `[WclBindingAccessible]` on each source property, including intermediate path segments; trusted builder behavior remains unchanged. Live OneWay bindings now also cover TextBlock/TextBox.TextWrapping, TextBox.AcceptsReturn, CheckBox.IsThreeState, Button/TextBox.Padding and ScrollViewer settings. OneTime snapshots, transactional initialization and subscription/disposal cleanup are already regression-tested.

## Verification commands

From `wcl/`:

```bash
dotnet restore Wcl.sln
dotnet build Wcl.sln
dotnet test Wcl.Tests/Wcl.Tests.csproj
```

On systems with a newer runtime but no .NET 10 runtime, use `DOTNET_ROLL_FORWARD=Major` for test execution if needed. Run the Preview Host from a graphical session:

```bash
dotnet run --project Wcl.PreviewHost
```

- [x] Add basic `MenuFlyoutSeparator` support to `Button.Flyout` with WCL theme styling.

- [x] Add literal glyph icons to `MenuFlyoutItem` without coupling WCL Runtime to Avalonia icon types.

- [x] Add `ToggleMenuFlyoutItem` with literal `IsChecked` initialization and Avalonia native checkbox toggle semantics; dynamic bindings remain deferred.

- [x] Add recursive `MenuFlyoutSubItem` materialization with nested items, separators and toggle entries; cap nesting at eight levels.

- [x] Add `RadioMenuFlyoutItem` with literal `IsChecked` and `GroupName`, enforcing exclusive selection among same-scope sibling items (including nested submenus).

- [x] Support literal `KeyboardAcceleratorTextOverride` as display metadata, separately from executable shortcuts.

- [x] Parse `MenuFlyoutItem.KeyboardAccelerators` property elements with literal `KeyboardAccelerator Key` / `Modifiers`, register them on the owning Window, dispatch to enabled menu items (including nested entries), and reject duplicate gestures in one Window.

- [x] Extend `ListView` with live OneWay `ItemsSource`, observable collection updates, `DisplayMemberPath` and inline `ItemTemplate` data bindings. Avalonia preserves original source objects in its item collection; the backend-neutral runtime exposes `SelectedSourceItem` for retrieving the original object by selected index while retaining `SelectedItem` as a display snapshot. SelectedIndex synchronizes from native selection. Multi-selection, grouping, virtualization and cross-thread dispatch remain deferred.

- [x] Extend `ComboBox` with live OneWay `ItemsSource`, observable collection refresh, `DisplayMemberPath`, inline `ItemTemplate`/`DataTemplate`, original source-item access through `SelectedSourceItem`, and bidirectional native `SelectedIndex` synchronization. Multi-selection and cross-thread collection dispatch remain deferred.


### Shared list-source model (implemented)

`Wcl.Runtime.WclItemsSourceView` now centralizes `ItemsSource` snapshots, `INotifyCollectionChanged` subscription lifecycle, source replacement, static-item snapshots, and dotted `DisplayMemberPath` projection. `ItemsControl`, `ListView`, and `ComboBox` consume this model while keeping control-specific item records, templates, and selection behavior. Selection in `ListView` and `ComboBox` is reconciled against previous/current source snapshots: reference-type items retain selection through insertion and move operations, while removal of the selected object clears selection. native UI-thread dispatch for collection and item-property notifications exists in the Avalonia adapter; Runtime snapshots and notifications remain thread-affine and are not synchronized.


### ListView GridView

- [x] Add backend-neutral GridView column definitions to Wcl.IR.
- [x] Parse and validate the restricted `ListView.View` / `GridView.Columns` structure, including Header, simple DisplayMemberBinding paths, and positive Width.
- [x] Add parser regression tests for valid columns and missing bindings.
- [ ] Connect GridView columns to Wcl.Runtime and render actual column headers/rows in Avalonia.
- [ ] Verify sizing, clipping, horizontal scrolling, and dynamic ItemsSource updates in headless and desktop rendering.

- [x] Marshal native `ListView`, `ComboBox`, and `ItemsControl` synchronization through Avalonia's UI dispatcher when item-source or item-property notifications arrive from a worker thread. Runtime collection mutation/snapshot creation is still not generally thread-safe; callers must serialize source writes on the owning UI thread. A dedicated worker-thread dispatcher regression test remains open.


## Security and robustness audit

- [ ] Enforce the single-thread ownership contract across `Wcl.Runtime` (currently documented, not runtime-checked). Audit collection snapshots, subscriptions, dependency-property stores, visual-tree links, routed events, and binding lifecycle; Avalonia dispatcher marshaling protects native controls only. The ComboBox, ItemsControl, and ListView adapters now coalesce pending worker-thread UI sync callbacks, suppress native synchronization while detached, and resync on reattachment; real Avalonia.Headless worker-thread regressions cover attached dispatch, queued-update suppression while detached, latest-state synchronization on reattach, and Window.Close cleanup of collection/per-item observers for ItemsControl, ComboBox, and ListView. This does not make concurrent Runtime mutation supported; decide whether Runtime should gain an explicit backend-neutral dispatcher/affinity guard.
- [x] Add XAML XML nesting-depth (128) and node-count (100,000) limits in a secure preflight pass; retain DTD/entity prohibition and document/file size caps. Continue auditing file loading and recursive conversion paths.
- [x] Add an opt-in `[WclBindingAccessible]` property allowlist for bindings created by `BuildUntrustedRuntimeWindow`; denied getters are not invoked and denied TwoWay setters are not called. Trusted builders retain existing public-property behavior. This is a capability filter, not an OS sandbox.
- [ ] Finish binding/property reflection audit. Binding paths are capped at 32 segments / 2,048 characters; `DisplayMemberPath` rejects indexers, invalid depth, and contains throwing getters as empty display values. Untrusted documents cannot install `DisplayMemberPath`, because its native Avalonia template would bypass the binding allowlist. Access-policy exceptions fail closed, and binding segments are checked before property-change subscriptions are attached. TwoWay binding setter/getter failure semantics still need a deliberate diagnostic policy.
- [x] Replace recursive resource-dictionary graph traversal and lookup with iterative, cycle-aware traversal; guard ControlTemplate/DataTemplate factory re-entry and cap nested template construction at 128 levels.
- [x] Iteratively validate the full IR graph before either Avalonia builder materializes controls: include visual children, property-element items and inline template roots; cap depth at 128 and materialized element occurrences at 100,000; reject cyclic IR graphs. Add deep-tree, large-tree and template-root regression tests.
- [x] Bound `ParseFile` while reading, not only through a pre-read `FileInfo.Length` check; enforce both 64 MiB raw bytes and 16 MiB decoded characters and preserve BOM-based encoding detection.
- [ ] Add remaining security-focused regression tests for reflection failures and concurrent notifications. The restricted binding allowlist has getter, TwoWay-write, throwing-policy, denied-subscription, and untrusted `DisplayMemberPath` regressions. Binding disposal now continues across path segments when a custom event remove accessor throws; the throwing source may still retain its handler. File growth is bounded during streaming reads; deterministic file-race regression coverage remains platform-dependent. Resource/template recursion regressions are covered. Parser depth/node and binding-path/display-reflection regressions are covered.
- [ ] Establish a clean `dotnet format` baseline and enable relevant .NET analyzers without introducing unrelated formatting churn.
