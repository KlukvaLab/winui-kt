# 05 — WCL Linux runtime

- **Status:** working Linux desktop XAML runtime prototype; renderer integration, runtime, templates, theme-aware resources and a bounded visual-state subset are implemented
- **Last reviewed:** 2027-01-01

## Context

The Designer's XAML model and editing state are Kotlin Multiplatform code, while the WinUI 3 shell is Windows-specific. A separate .NET runtime provides a Linux desktop preview without porting the WinUI renderer or introducing Avalonia dependencies into the Kotlin document model. Linux desktop is WCL's only supported platform; Windows and macOS are outside its scope.

The first milestone deliberately validates the entire narrow path:

    XAML -> Wcl.Parser -> Wcl.IR -> Wcl.Compat -> Wcl.Render -> Linux desktop window (through Avalonia)

It is a proof that a supported XAML subset can become a real interactive Avalonia window. It is not yet a general WinUI runtime.

## Current solution and dependencies

WCL is a side-by-side .NET solution under `wcl/`:

Project references in the current solution:

- `Wcl.PreviewHost` -> `Wcl.Parser`, `Wcl.Render`, `Wcl.Theme`.
- `Wcl.Parser` -> `Wcl.IR`.
- `Wcl.Render` -> `Wcl.IR`, `Wcl.Compat`, `Wcl.Controls`, `Wcl.Runtime`.
- `Wcl.Compat` -> `Wcl.IR`.
- `Wcl.Controls` -> Avalonia.
- `Wcl.Theme` -> Avalonia, `Wcl.Controls`.
- `Wcl.PreviewHost` is a standalone Linux desktop executable; the Kotlin Designer is not yet connected.
- `Wcl.IR` owns the data-only document model and source coordinates.
- `Wcl.Parser` parses the supported XML/XAML subset into IR and rejects DTD/external entity processing.
- `Wcl.Compat` owns the explicit supported-type/property/event registry.
- `Wcl.Runtime` provides backend-neutral dependency properties, visual-tree/layout contracts, resources, bindings, routed events, templates and visual states.
- `Wcl.Controls` provides Avalonia-backed control types and extension points, including Button, TextBox and menu flyout item variants.
- `Wcl.Render` creates Avalonia controls using public APIs.
- `Wcl.Theme` sets light/dark theme variants and WCL resource tokens.
- `Wcl.PreviewHost` is a standalone Linux desktop executable; the Kotlin Designer is not yet connected.
- `Wcl.Tests` contains parser, Runtime and headless Linux renderer tests.

The solution targets `net10.0`; the supported runtime target is Linux desktop, with CI pinned to Ubuntu 24.04. Package versions are centrally managed. Avalonia packages are currently pinned to `12.2.2`. Third-party copyright and license notices for Avalonia and the WinUI compatibility reference are in `wcl/THIRD-PARTY-NOTICES.md`; this is not yet a complete transitive dependency inventory.

## Current subset

The first type map is `Window`, `Grid`, `StackPanel`, `Border`, `TextBlock`, `Button`, and `TextBox`.

The builder maps common dimensions, alignments, margin, selected padding/background/foreground properties, text/content, `Window.Title`, and `StackPanel.Orientation` where supported by the corresponding Avalonia control. Grid now parses row/column definitions (`Auto`, fixed pixels, star weights) and applies `Grid.Row`, `Grid.Column`, `Grid.RowSpan`, and `Grid.ColumnSpan` to direct children. Unsupported values fail with a source-aware WCL exception rather than being silently ignored.

`Button.Click` is retained as event metadata in IR. The builder connects it only through an explicitly supplied `IWclEventHandlerResolver`. The sample PreviewHost resolver allowlists `OnDemoButtonClick`, which changes the button content to `Clicked!`; XAML does not dynamically invoke arbitrary code-behind methods.

## Runtime template foundation

The backend-neutral runtime provides per-instance ControlTemplate namescopes, protected `GetTemplateChild` lookup, and an `OnApplyTemplate` hook invoked after the template visual tree and namescope are refreshed. The Avalonia runtime builder currently accepts one-root ControlTemplates on Button and CheckBox. The TemplateBinding subset includes common layout/surface properties, nullable `Focusable`, `TabIndex`, and `AutomationProperties.Name` / `HelpText` / `AutomationId`; attached-property paths are validated as simple dotted identifiers. These values update live without rebuilding the template. A template cannot be combined with a direct visual child. Derived controls may declare `[WclTemplatePart]` metadata describing expected names and `UIElement` types. Required missing parts and type mismatches are exposed as immutable diagnostics with stable codes, warning severity, and change notifications; optional parts may be absent. Duplicate names and templates returning no root throw `WclTemplateValidationException` with error-severity diagnostics. The contract is WCL-owned and does not assume WinUI's built-in part names or types.

Visual-state support includes backend-neutral groups/states, manual and group-scoped `GoToState`, typed Setter application with local-value restoration, safe XAML materialization of `VisualStateManager.VisualStateGroups`, and automatic Button and CheckBox input-state transitions through Avalonia pointer, enabled and focus events. CheckBox additionally selects `CheckStates` (`Unchecked`, `Checked`, `Indeterminate`) from its nullable `IsChecked` value. A bounded `VisualTransition` subset accepts one `VisualTransition GeneratedDuration` per group (0–60 seconds) and applies Avalonia transitions to named targets using `Opacity`, `Width`, `Height`, `Margin`, or supported native `Padding` setters. WCL framework-property updates are mirrored to native controls so those transitions observe state changes; when groups share a target/property, each group selects its own duration before applying setters. `From`, `To`, Storyboard, keyframes, StateTriggers and a complete WinUI template lifecycle are not implemented. The sample is `wcl/Wcl.PreviewHost/Samples/VisualStates.xaml`.

## Styling and interaction findings

`WclButton` and `WclTextBox` reuse Avalonia's base style keys via `StyleKeyOverride`. This allows the Avalonia Fluent theme to find the native Avalonia templates for those derived controls. The current screenshot confirms the controls render and receive input on a Linux desktop, including an editable TextBox and a click that updates the button label.

This is **not WinUI visual parity**. The controls currently inherit Avalonia styling and Avalonia behavior. Their visual appearance, spacing, state transitions, metrics, and interaction semantics are not claimed to match WinUI. WinUI-specific templates and behavior belong to the larger runtime work described in note 06.

## Designer integration

No IPC or Designer changes are part of this milestone. The WCL document retains its original source text and element/property locations. The Kotlin `xaml-core` remains the authoritative editable document model until a versioned request/response contract and change-application semantics are designed.

## Security boundary

The parser is data-only. Event execution is opt-in through an injected resolver; the sample resolver uses an explicit allowlist. Do not replace this with unrestricted reflection or arbitrary XAML type activation. A broader preview runtime must define an explicit policy for markup extensions, resources, assembly/type resolution, event handlers, and external data access.

## Verification

The Avalonia runtime builder reports fatal `BuildRuntimeWindow` failures to the optional `IWclRuntimeDiagnosticSink` as `WCLBLD001` (error severity), preserving the original exception and available `WclException` source coordinates; sink failures are contained. The builder still rethrows, so callers cannot accidentally treat a partial tree as successful. Parsing occurs before this boundary and continues to return source-aware `WclException` failures directly. PreviewHost catches file-load, parse and build failures during startup and opens a fallback error window. It now creates a per-session UTF-8 log, trying `Logs` beside the application, then the platform user-state directory, then the system temp directory; Linux follows `$XDG_STATE_HOME` (when absolute) or `~/.local/state`. If all file locations fail, it falls back to stderr. Runtime diagnostics are routed into the log, and Avalonia UI-dispatcher, process-level unhandled and unobserved-task exceptions are recorded. An unhandled UI-dispatcher exception now atomically enters the fatal host state, logs the exception, replaces the preview with a fatal error window and closes the potentially inconsistent preview window. Process-level unhandled exceptions remain log-only because the process may already be terminating.

The current test suite covers parser diagnostics, runtime property/value-source behavior, layout, resources, bindings and cleanup, templates, visual states, control projections, and Avalonia headless interaction. CheckBox supports nullable `IsChecked`, three-state mode, indeterminate visuals, and nullable TwoWay binding. Binding is one-way by default and supports explicit `OneWay`, `OneTime`, and constrained `TwoWay` modes. TwoWay targets are `TextBox.Text`, `CheckBox.IsChecked`, `ComboBox.SelectedIndex`, and `ListView.SelectedIndex`; write-back requires a public source setter. TwoWay conversion to enum source properties accepts case-insensitive declared names and exact declared numeric values; typed numeric values must survive conversion to the enum underlying type and back unchanged, so fractional values that would round to a declared member are rejected. Undefined numeric enum values are also rejected without mutating the source. TextBox scalar write-back uses invariant numeric syntax without thousands separators; changing `CurrentCulture` does not change parsing. Empty/whitespace text maps to null for nullable value types, malformed, overflowing, or underflowing values that would turn non-zero input into zero leave the source unchanged, and non-finite float/double values are rejected. Typed numeric-to-numeric conversions are rejected when a round trip to the original type changes the value. OneTime snapshots after initial tree/namescope/DataContext assembly. Scalar `FallbackValue` and `TargetNullValue` (including `{x:Null}`) are supported. TextBlock/TextBox `Text` bindings also support `StringFormat` using .NET composite formatting and the current culture; formatting runs after fallback/null resolution and follows live source updates. `StringFormat` is rejected for TwoWay because arbitrary formatting has no inverse conversion. Invalid formats and non-textual target usage are rejected. Binding sources include DataContext, namescope-backed `ElementName`, and visual-ancestor `RelativeSource FindAncestor`; current target coverage is documented in `wcl/README.md` and `wcl/Wcl.Runtime/README.md`.

Theme-aware lookup, live DynamicResource expressions, application resource fallback, and runtime binding disposal are implemented. The Avalonia builder supports the documented WCL subset and a bounded Button `Flyout`; its menu items support nested entries and literal keyboard accelerators dispatched by the owning Window. The new accelerator path is covered by headless tests, including nested dispatch and duplicate rejection. `KeyboardAcceleratorTextOverride` remains display metadata and is not the command registration mechanism. Automatic pointer/focus visual-state transitions are implemented for WCL Button and CheckBox proxies; TextBox and ComboBox receive their documented visual styling through native template parts and styles.

Verification on 2026-12-30: `dotnet build wcl/Wcl.sln --no-restore` completed with 0 warnings and 0 errors; `dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj --no-restore` passed 347/347 tests. The suite includes an Avalonia Headless `Window.Show()` integration test that loads the original `ResponsiveLayout.xaml`, resizes the window, observes `LayoutUpdated`, checks nested presenter bounds and verifies native controls do not reapply WCL-owned Margin. WCL now arranges nested presenters in the shared viewport coordinate space, while nested presenter layout roots are measured and arranged only by their owning WCL panel. This prevents a nested Avalonia measure with a stale constraint from overwriting the width-sensitive WCL measurement after resize. The root presenter also substitutes the Window client size when Avalonia supplies an infinite initial measure constraint. Native hosted controls have zero Avalonia Margin because WCL already incorporates Margin into `ArrangedRect`. These tests exercise Avalonia's in-memory window/layout lifecycle, not desktop windowing, DPI, or rendered-pixel correctness. CI must still be checked against the exact head SHA before merging.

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


Kotlin/Native host direction: the Linux application is a shared library (`.so`), loaded by WCL as the process host. The architecture proposal now defines a negotiated Window management Host ABI capability: opaque WCL-owned window handles, title and PNG icon operations, show/hide/close, close lifecycle notifications, and explicit UI-thread dispatch rules. This is a proposal only; no ABI or loader implementation is claimed. See `wcl/docs/architecture/kotlin-application-host.md`.

Kotlin/Native ABI follow-up: `wcl/docs/abi/wcl-application-abi-v0.h` now records the proposed C table and callback structs, fixed-width status/handle types, length-delimited UTF-8/byte spans, struct-size negotiation, capability bits and window calls. `wcl/docs/abi/poc-linux` builds a Kotlin/Native 2.4.0 `.so`, resolves `wcl_app_start` from a C host with `dlopen`/`dlsym`, and validates struct exchange plus null/undersized/version-mismatch rejection on Linux x86-64. The POC deliberately does not `dlclose`; runtime unload safety and additional Linux architecture support remain unproven. Windows is outside the WCL product scope. No WCL loader or runtime ABI integration has been implemented.


### IsHitTestVisible initial support (2026-12-30)

Added the backend-neutral `FrameworkElement.IsHitTestVisible` dependency property (default `true`) and synchronized it to Avalonia controls. The compatibility registry accepts the property on the current FrameworkElement-derived XAML surface. Literal values, OneWay/OneTime binding application, and TemplateBinding are wired through the Runtime builder. The full 466-test Wcl.Tests suite passes. Style and DynamicResource support, untrusted-binding allowlist review, and explicit pointer hit-test behavior tests remain follow-up work; this is an initial feature slice, not a claim of full WinUI parity.


### ClipToBounds initial support (2026-12-30)

Added `FrameworkElement.ClipToBounds` as a Runtime dependency property (default `false`) and synchronized it to native Avalonia controls. XAML literals, OneWay/OneTime bindings, TemplateBinding, DynamicResource and Style setters are supported across the current FrameworkElement surface. The root `WclRenderPresenter` remains an always-clipping window viewport; this is intentionally independent from the root Runtime element's own clipping flag. Added a regression test; all 467 Wcl.Tests pass. Pixel-level clipping behavior still needs desktop/Skia verification.


### RenderTransform initial support (2026-12-30)

WCL Runtime now exposes a backend-neutral `FrameworkElement.RenderTransform` dependency property and immutable transform values. The first supported XAML property-element forms are `TranslateTransform` (`X`, `Y`), `ScaleTransform` (`ScaleX`, `ScaleY`), and `RotateTransform` (`Angle`); values are finite numeric literals and one transform object is allowed. The Avalonia adapter maps these values to native media transforms. `TransformGroup`, `RenderTransformOrigin`, resources, and transform-property bindings are not implemented. The new regression test verifies the three native transform types and their values; all 468 Wcl.Tests pass. This does not yet establish pixel-level rendering or hit-test parity. See `wcl/docs/architecture/runtime-render-transforms.md`.


### Transform composition and origin (2026-12-30)

Extended the initial render-transform subset with nested `TransformGroup` support (maximum nesting depth 32) and `RenderTransformOrigin`, represented in Runtime as a normalized `WclPoint` with default `(0.5, 0.5)`. Transform child order is preserved when constructing Avalonia's native `TransformGroup`; the origin is mapped to a relative Avalonia origin. The parser/Builder accepts finite literal `x,y` values. Transform bindings, resources, style setters, animation, and pixel-level/hit-test verification remain open. The expanded suite passes 469/469 tests. See `wcl/docs/architecture/runtime-render-transforms.md`.


### Runtime invariants and transform value safety (2026-12-30)

Added `wcl/docs/architecture/runtime-invariants.md` to define explicit subsystem contracts: ownership/thread affinity, value validity, derived-state invalidation, and failure behavior. This is a Rust-Borrow-Checker-inspired design goal, not a claim that C# statically proves Runtime lifetimes or aliasing. Transform values now reject non-finite numeric components at construction; `RenderTransformOrigin` is validated at the DependencyProperty boundary; `TransformGroup` takes a defensive immutable snapshot, rejects empty/null children, and centralizes its 32-level nesting limit. The XAML builder uses the same depth constant. Clarified that native pointer hit testing is currently delegated to Avalonia and that WCL does not yet have an independent transformed hit-test geometry engine. Verification: Wcl.Tests passes 472/472 and Wcl.SkiaTests passes 1/1. WCL commit: `27dbaaf` (`feat(runtime): enforce transform invariants`). Pixel-level transform composition and transformed pointer targeting remain open.


### Visual-tree ownership invariant enforcement (2026-12-30)

Strengthened visual-tree mutation boundaries. `ReplaceVisualChild` now verifies that a non-null old child is actually owned by the current parent before changing either side; this prevents a stale/foreign child reference from clearing another parent's ownership link. `RemoveVisualChild` now distinguishes an unrelated child (normal `false`) from inconsistent parent/collection state (explicit `InvalidOperationException`) and verifies the parent link before detaching. Added regression coverage for foreign-old-child replacement and documented the invariant. Verification: Wcl.Tests 473/473; Wcl.SkiaTests 1/1. WCL commit: `9c5c7c9` (`fix(runtime): enforce visual tree ownership invariants`).


### Dependency-property callback transaction safety (2026-12-30)

Added a per-object/property callback guard to WCL Runtime DependencyObject. Validation and PropertyChanged callbacks may read the property and may update other properties, but same-property mutation is rejected before changing local/style/visual-state storage. This prevents recursive same-property notifications and prevents an outer callback rollback from overwriting an inner mutation. Added regressions for rejected reentrancy and allowed cross-property callback updates. WCL Runtime README and `docs/architecture/runtime-invariants.md` describe the deliberate WCL policy; it is not claimed to match WinUI reentrancy semantics. Verification: focused DependencyProperty tests 12/12; full Wcl.Tests 475/475; Wcl.SkiaTests 1/1. Both test projects passed on 2026-12-30. `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings and 0 errors.


### Dependency-property source ordering and VisualState setter uniqueness (2026-12-30)

Style value sources now use explicit monotonically increasing sequence entries instead of relying on dictionary enumeration order. The most recently applied Style source wins; reapplying an existing source promotes it. Failed Set/Clear callbacks restore the exact previous entry and sequence, preserving precedence. VisualState setters now reject duplicate `(TargetName, DependencyProperty identity)` pairs before mutating the state's setter collection; different properties or different targets remain valid. Added regressions for reapplication, failed update/removal rollback, and duplicate setter rejection. Verification: DependencyProperty + VisualState focused tests 24/24; full Wcl.Tests 478/478; Wcl.SkiaTests 1/1; `dotnet build Wcl.sln --no-restore -m:1` 0 warnings / 0 errors. WCL implementation commit: `8fef014` (`fix(runtime): make dependency property source ordering explicit`).


### Runtime owner-thread contract and synchronized resources (2026-12-30)

Introduced an explicit construction-thread owner on `DependencyObject` with public `CheckAccess()` / `VerifyAccess()`. DependencyProperty reads and writes now reject wrong-thread access. Extended the contract across visual-tree ownership and guarded child collections, routed events, Runtime event subscriptions, DataContext/namescopes, layout entry points and result snapshots, StackPanel CLR layout properties, Grid definition collections/ownership metadata, ContentPresenter/template factories, VisualState collections/transitions, control item snapshots and Binding/DynamicResource lifecycles. Avalonia `BuildWindow` / `BuildRuntimeWindow` now require `Dispatcher.UIThread`, ensuring Runtime objects are created on the presentation thread. Cross-thread writes are not silently marshalled; `IWclDispatcher` is only an ingress mechanism for external notifications. `WclInlineDispatcher` executes on the calling thread, so an incorrectly configured worker notification is rejected by the target owner guard. `WclResourceDictionary` remains a separate synchronized store: entry access is locked, graph topology changes are serialized, and change events run outside internal locks. Added regression coverage for worker reads/writes, foreign-thread tree adoption, event subscriptions, layout and selection callbacks, binding and ItemsSource ingress, Avalonia builder entry, concurrent resource access, stable snapshots, and failed Grid definition insertion. Verification: full Wcl.Tests 496/496; Wcl.SkiaTests 1/1; `dotnet build Wcl.sln --no-restore -m:1` 0 warnings / 0 errors. WCL implementation commit: `8f548e2` (`feat(runtime): enforce owner thread invariants`).


### Layout invalidation generations and pass reentrancy (2026-12-30)

Reworked FrameworkElement's Measure/Arrange completion semantics. Each element now tracks independent Measure and Arrange invalidation generations; a pass marks itself valid only if its generation remains unchanged across the override callback. Measure always invalidates the prior Arrange result. Invalidations raised from inside MeasureOverride / ArrangeOverride, including child-to-parent propagation, can no longer be overwritten by the outer pass. Arrange performs a Measure when needed but stops before changing `LayoutSlot` or calling `ArrangeOverride` if that Measure is itself invalidated. Same-element layout reentrancy is rejected across both phases; pass guards are always released in `finally`, leaving failed passes retryable. Added tests for self-invalidation during Measure and Arrange, parent invalidation from child Measure/Arrange, invalid Measure preventing Arrange, and same-/cross-phase reentrancy. Verification: RuntimeVisualTree tests 30/30; full Wcl.Tests 502/502; Wcl.SkiaTests 1/1; `dotnet build Wcl.sln --no-restore -m:1` 0 warnings / 0 errors. WCL implementation commit: `2389b96` (`fix(layout): preserve invalidation across layout passes`).


## Render transforms

The initial backend-neutral transform model supports immutable translate, scale, rotate and nested group values (maximum nesting depth 32). `FrameworkElement.RenderTransform` and normalized finite `RenderTransformOrigin` are dependency properties; changing either raises Runtime state notifications and synchronizes the Avalonia control. XAML currently accepts one literal transform declaration and literal numeric transform members only. Bindings, resources, style setters and animation are not supported for transform values yet.

Skia headless pixel checks cover translated pixels and transformed coordinate conversion, scale plus translation in a `TransformGroup` with a non-default origin, and rotation around the normalized origin. These checks exposed and fixed two builder gaps: the dedicated Runtime Border construction path had omitted the shared render-transform parser, and a Runtime root Grid's `RenderTransformOrigin` was subsequently sent to the native presenter property switch instead of being left to Runtime-to-native synchronization.

Avalonia.Headless pointer-input checks simulate real mouse move/down/up sequences and verify that translated, scaled and rotated buttons receive clicks at their transformed positions (including points outside their original layout rectangles); they also verify that `IsHitTestVisible=false` suppresses clicks and that transformed children cannot receive clicks outside clipping ancestors. The clip test exposed another builder gap: the dedicated Runtime Border property switch omitted both `ClipToBounds` and `IsHitTestVisible`; both are now parsed there. Follow-up Skia/headless checks cover negative horizontal scale, zero horizontal scale (no visible pixels and no click target), composition of parent/child translations, and two nested `ClipToBounds` ancestors. Verification on 2026-12-30: Wcl.SkiaTests 20/20; Wcl.Tests 503/503. Avalonia owns native hit testing; WCL does not yet implement a separate backend-neutral hit-test geometry engine. Additional pointer-event coverage verifies that a PointerMoved handler on a button nested under two translated visuals receives local coordinates (5,5) while the same event queried relative to the presenter reports (55,25). A separate case verifies inverse coordinate mapping through a composed non-uniform scale, 30-degree rotation, and translation: the event handler receives the original local point within 0.01 units. A live-mutation test changes a Runtime button transform twice after the window is shown; after each change it verifies the synchronized Avalonia matrix, rendered pixel position, and hit testing at the new location while rejecting the previous location. Near-singular scale coverage verifies finite transformed coordinates and successful rendering plus pointer activation at `ScaleX=0.1`, `0.05`, and `0.01`. The initial failed click experiment omitted an explicit Button background, so it did not establish a transform or Headless precision defect; the corrected test supplies a hit-testable visual and passes at all three scales. Still unverified: singular transforms other than the tested zero-scale axis, non-finite native matrix behavior, deeper mixed transform/clip trees, routed pointer-coordinate semantics under rotation and non-uniform scale, and desktop/DPI behavior.


### RenderTransform worker-thread mutation boundary (2026-12-30)

Verified that Runtime transform properties obey the existing `DependencyObject` owner-thread contract. `RenderTransform` and `RenderTransformOrigin` mutations from a worker thread are rejected synchronously with `InvalidOperationException` before value storage or `StateChanged` notification changes; the Avalonia native control remains unchanged, including after queued UI dispatcher jobs are drained. This is intentional: Runtime objects are thread-affine, not concurrently mutable models, so the Avalonia dispatch/coalescing layer is not a permission to mutate Runtime state from arbitrary threads. External worker results must be posted to the Runtime owner's dispatcher and applied there. Added `RuntimeTransformMutationRejectsWorkerThreadBeforeNativeSynchronization`. Verification: Wcl.Tests 504/504; Wcl.SkiaTests 20/20. WCL commit: `d23f541` (`test(runtime): reject worker-thread transform mutation`).


### Worker notification ingress verification (2026-12-30)

Added an end-to-end Avalonia binding regression: a model raises `INotifyPropertyChanged` from a worker thread; the bound native TextBlock remains unchanged until `Dispatcher.UIThread` is pumped, then updates on the UI owner thread. This complements the Runtime-level coalescing/stale-callback tests for Binding, DynamicResource and ItemsSource, and the worker-thread rejection test for direct `RenderTransform` / `RenderTransformOrigin` mutation. The contract is selective dispatch for external notifications, not general thread safety: Runtime state mutations stay on the owning thread, and concurrent mutation of an enumerable during snapshot reads remains unsupported. Verification on 2026-12-30: `dotnet build Wcl.sln -m:1 --no-restore` 0 warnings / 0 errors; Wcl.Tests 505/505; Wcl.SkiaTests 20/20. WCL commit: `423d898` (`test(runtime): verify worker binding UI dispatch`).


### Runtime Window callback ownership and teardown (2026-12-30)

Completed the first full Avalonia callback/lifetime audit for `BuildRuntimeWindow`. Added a shared per-Runtime-element subscription owner in `WclAvaloniaRuntimeLifetime`; all current presenter/proxy native and Runtime event subscriptions now keep matching unsubscribe actions and dispose idempotently. Closing the Window disposes model bindings, cancels pending coalesced Avalonia Dispatcher callbacks, removes native-control registry entries, and tears down subscriptions from descendants to root. DataTemplate/ControlTemplate-generated roots are registered against their owning control so their subscriptions and deferred visual-tree callbacks are covered even when generated outside the main WCL visual tree. Runtime XAML routed-event handlers are removed, Window-level keyboard accelerator routing unhooks itself, and Button Flyout teardown clears the native Flyout plus menu-item/radio-group handlers. Failed cleanup actions are aggregated while later cleanup continues.

Added/extended headless regressions proving that a queued worker binding update is cancelled by close; post-close native TextBox edits do not mutate Runtime; post-close Runtime property changes do not synchronize native controls; native Button events and Runtime routed events no longer invoke application handlers; saved Flyout menu item references no longer invoke handlers; and keyboard accelerator dispatch stops after close. The existing finalization path also calls close idempotently.

Verification on 2026-12-30: Wcl.Tests 507/507; Wcl.SkiaTests 20/20; full solution build 0 warnings / 0 errors. WCL commit: `5f6ff9c` (`fix(runtime): dispose Avalonia callbacks with window`). Remaining external limitation: if a custom model's event remove accessor throws after retaining a delegate, WCL can invalidate its callback state but cannot force that source to release the delegate. This audit covers the current Runtime Window path, not a claim that arbitrary legacy native controls or application-retained native references become unusable after close.


### Item DataTemplate instance teardown (2026-12-31)

Added a per-control generated-visual registry to `WclAvaloniaRuntimeLifetime` for the inline XAML `ItemTemplate` paths of `ItemsControl`, `ListView`, and `ComboBox`. Each generated Runtime root is registered as soon as it has been built and mapped to its native control. When the Runtime item snapshot or effective template configuration changes, the corresponding proxy disposes all registered item-template roots before updating the native collection/template. The disposal path runs even while the native control is detached, and the registry is reusable after each cleanup pass. Window close also drains it through the existing owner lifetime registration.

The current adapter rebuilds the whole native `Items` collection (`Clear` + re-add) whenever the Runtime snapshot changes. The first implementation therefore retires the entire generated visual set for that control, including views for source items that remain in the collection; native Avalonia may request replacement views as needed. This aligns cleanup granularity with current native rebuild behavior. If the adapter later switches to incremental collection synchronization, disposal should become per-removed-container rather than whole-set.

Added a parameterized Avalonia Headless regression covering all three controls. It checks generated binding observers before/after removal, verifies that a surviving source item retains only its ItemsSource observer after its generated view is retired, verifies disposal on ItemTemplate clear/replacement, and verifies all observers are gone after Window close. Verification on 2026-12-31: Wcl.Tests 510/510; Wcl.SkiaTests 20/20; `dotnet build Wcl.sln -m:1` 0 warnings / 0 errors. WCL implementation commit: `d1c37d8` (`fix(runtime): dispose item template instances on rebuild`).


### Layout, legacy BuildWindow, Binding and backend conformance (2026-12-31)

Closed the resize-focused Layout verification item in `wcl/PLAN.md`. Existing Runtime and Avalonia regressions now jointly cover zero/infinite available sizes, Pixel/Auto/Star Grid tracks, spans, empty axes, collapsed children, row/column spacing, nested Grid/StackPanel remeasurement, min-width overflow, repeated host-size Measure/Arrange passes and presenter resizing. The new Skia GridView regression additionally measures shared Auto-column widths across header and multiple item rows, repeats after a narrower window resize, checks horizontal header/item offset synchronization, and renders the clipped list to verify that text pixels do not leak beyond the item viewport. Native desktop scrollbar appearance is still a manual graphical-session check.

Audited the separate legacy native `BuildWindow` path. Unlike `BuildRuntimeWindow`, this path constructs native Avalonia controls without a WCL Runtime tree and therefore cannot use `WclAvaloniaRuntimeLifetime`. Added a dedicated per-window `LegacyBuildLifetime`; resolved Button `Click`, CheckBox `Click` / `Checked` / `Unchecked`, and ListView / ComboBox `SelectionChanged` handlers now register reverse-order detach actions. Window close drains the owner idempotently; partial-build failure attempts cleanup before rethrowing the original build error, aggregating cleanup failures if necessary. WCL template materialization remains explicitly unsupported on this legacy builder path. Headless regression coverage verifies that all supported native event callbacks stop forwarding after close and exercises a failed build after an earlier handler has been attached.

Completed the current Binding/property reflection audit: public instance getter checks, indexer rejection, bounded path depth/length, fail-closed untrusted access policy and pre-subscription validation were already present. Added a TwoWay regression where a source getter begins throwing after successful initialization; the write-back reports `BindingWriteBackFailed`, does not invoke the setter or escape the target input callback, then recovers after the getter is restored. Existing tests cover setter and conversion failures, denied paths and policy exceptions.

Added PreviewHost tests for fallback log-directory selection, stderr fallback when no writable directory exists, and startup/fatal error-window contents. These are unit/headless tests, not a full end-to-end App startup or dispatcher fatal-transition test; that larger integration coverage remains open.

Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 518/518; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `acfa672` (`fix(runtime): close remaining lifecycle and conformance gaps`).


### Effective IsEnabled inheritance (2026-12-31)

Added the backend-neutral `FrameworkElement.IsEffectivelyEnabled` query. `IsEnabled` remains the local dependency-property value; the effective result is computed by walking the current visual-parent chain and requiring every FrameworkElement ancestor to be locally enabled. A disabled ancestor therefore disables descendants without overwriting their local values, and re-enabling the ancestor restores descendants whose own local value is still true.

Changing a local `IsEnabled` value sends `StateChanged` notifications through the affected Runtime subtree so native backend proxies can refresh. The traversal is iterative. Visual-tree Add/Remove/Replace operations also notify every FrameworkElement in the moved subtree, including when its root is a plain `UIElement` rather than a FrameworkElement; this ensures effective state is refreshed after reparenting and replacement. The Avalonia integration regression checks Runtime `IsEffectivelyEnabled` and native `IsEffectivelyEnabled` through nested WCL presenters, including ancestor changes and local overrides.

Added Runtime tests for nested ancestors, local disabled values, add/remove/reparent, replacement of old/new branches, and a non-FrameworkElement wrapper. Updated `Wcl.Runtime/README.md` and the outstanding Phase 3 focus/enabled/padding/clipping/transform note in `PLAN.md`. This is a focused enabled-state inheritance contract, not implementation of general inherited dependency-property value sources. Runtime-owned focus navigation, full focus/input parity, FrameworkElement-wide Padding semantics, transform bindings/resources/styles and animation remain open.

Verification on 2026-12-31: `dotnet restore Wcl.sln`; `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 522/522; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `9345043` (`feat(runtime): model effective enabled state inheritance`).


### IsHitTestVisible Style and DynamicResource integration (2026-12-31)

Completed the remaining Style/DynamicResource materialization for `FrameworkElement.IsHitTestVisible`. XAML Style setters now parse Boolean literals and apply them through the Runtime dependency-property Style value source, preserving local-value precedence and `ClearValue` behavior. `BuildRuntimeWindow` now binds `{DynamicResource ...}` to `IsHitTestVisible` using typed Boolean expressions, and the parser/resource builder narrowly allow-list `x:Boolean` primitives as keyed resources. The Boolean resource parser rejects non-XAML namespace elements, child/property content, unsupported attributes and malformed values; it does not activate arbitrary CLR types. The existing DynamicResource path for `ClipToBounds` can also consume the same Boolean resource primitive.

Added headless regressions proving Style values synchronize to native controls and are overridden/revealed by local values, and that an `x:Boolean` DynamicResource updates both Runtime and native `IsHitTestVisible` when its resource dictionary changes. Updated the WCL README and Phase 3 status in `wcl/PLAN.md`.

Verification on 2026-12-31: `dotnet restore Wcl.sln`; `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 524/524; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `76d6fe6` (`feat(runtime): support hit-test visibility styles and resources`).


### Runtime focus-state mirror (2026-12-31)

Added read-only `FrameworkElement.IsFocused` as a Runtime snapshot of the state reported by the presentation host. Host adapters update it through `SetFocusStateFromPlatform`; changes run on the Runtime owner thread and raise `StateChanged`. Avalonia `GotFocus` / `LostFocus` subscriptions now cover the Runtime root presenter and all native control proxies, including TextBlock, Border, ContentPresenter, TextBox, ScrollViewer, ComboBox, ItemsControl and ListView. Button and CheckBox visual-state logic now consumes the same Runtime `IsFocused` value rather than maintaining a second private copy.

Focus events are routed and bubble, so handlers compare `NewFocusedElement` / `OldFocusedElement` against the native control before updating the corresponding Runtime element. This prevents a parent panel from being marked focused when one of its descendants receives focus. All subscriptions use the existing Runtime lifetime registry and are removed during teardown. Headless regressions extend native Tab / Shift+Tab tests for Buttons, TextBox, ComboBox and ListView to assert Runtime focus state, prove that the root remains unfocused when a child is focused, verify only the newly focused element is marked, and check that focus is cleared on Window close.

This change mirrors platform focus state; Avalonia still owns focus traversal and tab navigation. A backend-neutral Runtime FocusManager and full WinUI focus/input parity remain open. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 524/524; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `54ea2de` (`feat(runtime): mirror native focus state into runtime`).


### Backend-neutral Runtime FocusManager (2026-12-31)

Added `WclFocusManager` to WCL Runtime as the owner of tab-stop discovery, eligibility, ordering, focus changes and wraparound traversal for one Runtime visual subtree. `GetTabStops()` sorts eligible elements by ascending `TabIndex` (null is treated as zero), using stable visual-tree order for ties. Negative tab indices, explicitly non-focusable elements, elements disabled through their effective ancestor state, and elements under Hidden / Collapsed ancestors are excluded. Button, CheckBox, TextBox, ComboBox and ListView are default tab stops; other FrameworkElements require `Focusable=true`. Runtime supports programmatic `TryFocus`, explicit focus reasons, Next / Previous navigation, clearing focus, mirroring platform focus reports, and a `FocusedElementChanged` event. All manager operations and event subscriptions are owner-thread-bound. A backend implements only `IWclFocusHost` for the native focus / clear operation; Runtime determines the candidate and order.

The Avalonia top-level WCL presenter owns one manager for the full Runtime subtree. Nested presenters share it and do not create competing focus managers. The host routes unmodified Tab / Shift+Tab at the TopLevel tunnel route through Runtime, including the initial Tab before any child has focus. It marks handled events only when Runtime successfully moves focus. Control-modified keys remain platform-owned. The handler also compares the actual native focused element with the native target mapped from Runtime focus so that native popup/template descendants outside the current Runtime focus target keep their own keyboard navigation. The adapter passes the matching Avalonia navigation reason for programmatic, Tab, directional or pointer focus requests. Manager detach/teardown removes the TopLevel key handler, clears native focus when applicable, clears the Runtime focus snapshot and releases subtree subscriptions.

Regression coverage includes stable `TabIndex` and visual ordering, both wrap directions, negative indices, Focusable overrides, enabled/visibility ancestor changes, dynamic TabIndex changes, add/remove tree mutation, focus leaving the managed subtree, host rejection, platform focus mirroring, host focus reasons, disposal and event lifetime. Avalonia Headless tests verify programmatic Runtime focus, `ClearFocus`, actual Tab / Shift+Tab routing through Runtime, continued native navigation for Control+Tab, and that Runtime order wins even when native TabIndex values are deliberately inverted after attach.

Still open: automatic focus-enter restoration, access-key navigation, transformed/clipped spatial focus geometry, focus restoration policies beyond explicit scope restore, and complete WinUI focus/input parity. Runtime directional navigation now selects among eligible arranged elements for Up / Down / Left / Right. Runtime's default focusable-control list is the current supported subset, not a claim of full framework parity.

Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 532/532; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `5ff5774` (`feat(runtime): add backend-neutral focus manager`).


### Shared FrameworkElement Padding contract (2026-12-31)

Moved `Padding` from the separate `WclContentControl` / `WclTextBox` dependency properties to one `FrameworkElement.PaddingProperty`. The base layout algorithm now consumes it consistently: Measure subtracts horizontal/vertical insets from the content constraint and adds them to desired size; Arrange preserves `ArrangedRect` as the element's outer bounds and exposes the inset child bounds through `ContentRect`. StackPanel, Grid, ContentPresenter and native proxy arrangement all use this content rectangle. `WclContentControl` no longer applies a second, control-specific padding calculation. `WclThickness.IsValid` also rejects finite per-side values whose horizontal or vertical sum would overflow to infinity.

The Avalonia runtime builder now resolves Padding uniformly for literal XAML, OneWay/OneTime Binding, TemplateBinding, StaticResource, live DynamicResource, Style setters and visual-state setters. The compatibility registry exposes Padding across the supported FrameworkElement-based XAML controls. Native templated controls (Button, CheckBox, TextBox, Border, ContentPresenter, ComboBox, ItemsControl, ListView and ScrollViewer) forward the shared Runtime value to the native control and opt out of a second WCL layout inset. TextBlock and generic element proxies instead position their native target inside the Runtime `ContentRect`. This is a shared property/layout contract, not implementation of general inherited dependency-property values.

Added regressions for shared dependency-property identity, padding validation including total overflow, StackPanel/Grid desired size and child placement, measure invalidation, XAML Binding/Style/DynamicResource, and native padding forwarding without double-inset behavior. Updated WCL README and Phase 3 roadmap.

Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 538/538; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `96d62b3` (`feat(runtime): generalize framework element padding`).

### Backend-neutral routed input bridge (2026-12-31)

Added `WclInputEvents.cs` with shared key modifiers, pointer buttons, and routed Key/Text/Pointer/Focus/TextChanged event argument types. `UIElement` now declares bubble events for KeyDown, KeyUp, TextInput, PointerPressed, PointerReleased, PointerMoved and PointerWheelChanged, plus direct PointerEntered, PointerExited and PointerCaptureLost, and bubble GotFocus/LostFocus. `WclTextBox.TextChangedEvent` reports the old and new text for both code changes and user edits. Host focus-state changes now also raise WCL routed focus notifications.

The XAML parser and compatibility registry retain the new event attributes. `IWclEventHandlerResolver.ResolveRoutedInputEvent` provides the bridge to application handlers, and the Runtime builder attaches these through the existing routed-event lifetime. The untrusted-document build does not resolve or wire them. The Avalonia TopLevel routes keyboard and committed text input in tunnel phase, then maps the currently focused native template child to its Runtime owner. Pointer press/release/move/wheel are observed at the TopLevel bubble phase (after native class handlers), converted to Runtime-local coordinates and bubbled from the mapped Runtime element. A reverse native-to-Runtime table handles template descendants; when Avalonia reports its shared Window content presenter as pointer Source, a Runtime-tree bounds/depth hit-test selects the target. Pointer enter/exit are synthesized as direct events for every Runtime element whose hover ancestry changes and are tracked per pointer id. Native pointer-capture loss is also surfaced.

WCL `Handled` stops further Runtime bubbling and is copied back to native keyboard/text/pointer args. Runtime KeyDown is dispatched before the existing Tab/Shift+Tab FocusManager traversal, so an application handler can consume Tab. Native popup/template keyboard traversal is retained when native focus does not map to the Runtime-focused element. Added regressions for keyboard modifiers/key names, text input, routed bubbling, focus and TextChanged notifications, Handled propagation, pointer local position/buttons/modifiers/wheel/hover, and untrusted-document behavior.

Known limits are explicit: pointer handlers run after native pointer class handlers, so Handled cannot always cancel a native action already executed; fallback pointer targeting uses bounds/depth rather than full z-order, transformed/clipped hit testing; top-level bridging is currently hosted by a Runtime panel presenter; and WinUI gesture/manipulation parity is not complete. Nested focus scopes and initial directional spatial navigation are implemented; access keys remain deferred. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 542/542; `Wcl.SkiaTests` 21/21; `git diff --check` passes.

Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 542/542; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `29a4d5f` (`feat(runtime): bridge routed keyboard and pointer input`).


### RenderTransform expressions, resources, styles and transitions (2026-12-31)

Extended the existing immutable Runtime transform model through the complete XAML expression path. `RenderTransform` and `RenderTransformOrigin` accept Binding and TemplateBinding, typed StaticResource and live DynamicResource. Resource dictionaries materialize TranslateTransform, ScaleTransform, RotateTransform, TransformGroup and Point values. The compatibility registry exposes RenderTransform on the supported FrameworkElement XAML controls.

Style Setter IR now retains StaticResource and DynamicResource references for `RenderTransform` and `RenderTransformOrigin`. Style setters resolve resource values by type, and live DynamicResource setters update the Runtime property and native Avalonia control through the existing style-value layer. Literal normalized origin pairs are supported; a whole transform Style setter uses a typed StaticResource or DynamicResource. VisualState Setter IR retains StaticResource for RenderTransform, while origin setters accept literal normalized pairs. Generated VSM transitions use Avalonia `TransformOperationsTransition` for the transform property and `RelativePointTransition` for the normalized origin.

Added integration tests covering Binding and TemplateBinding through control templates, StaticResource transform/Point, live DynamicResource transform/origin, resource-backed Style setters, native transform synchronization after resource mutation, and VSM state changes with native transition types and duration checks. Remaining limits: transform component values (X/Y/ScaleX/ScaleY/Angle) remain literals; VisualState RenderTransform setters currently use StaticResource only; Style Setter Binding/TemplateBinding is not added; complete WinUI Storyboard/keyframes/Composition animation parity remains open. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 546/546; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `0439019` (`feat(runtime): support transform resources and transitions`).

### Nested logical focus scopes (2026-12-31)

Added `WclFocusManager.IsFocusScopeProperty`, exposed in XAML as the attached `FocusManager.IsFocusScope` Boolean property. Literal values, OneWay/OneTime Binding and literal Style setters are supported. The existing top-level WCL focus manager remains the single manager for the full Runtime subtree, but independently remembers the last focused descendant for every explicit scope ancestor and for its implicit root scope. `ActiveFocusScope` returns the innermost scope containing the current focus; `GetFocusedElementForScope` reads the logical focus target saved by a scope; `TryFocusLastFocusedElement` restores that target, or falls back to the first eligible tab stop in the scope if the saved target is no longer eligible. Saved elements can be temporarily disabled/hidden; entries are pruned on visual-tree removal or when the scope flag is cleared.

This is logical focus memory, not separate native focus managers: Tab / Shift+Tab still follows the root manager's global tab order and does not become trapped within a scope. Automatic restoration when keyboard focus enters a scope and access-key navigation remain open; directional spatial navigation is implemented in the following section. Regression coverage includes nested and nested-nested scopes, independent memory, active-scope reporting, restoring from outside the scope, global Tab movement across scope boundaries, disabled-target fallback, invalid scope arguments, visual-tree removal and XAML attached-property materialization.

Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 550/550; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


### Directional spatial navigation (2026-12-31)

`WclFocusNavigationDirection` now includes Up, Down, Left and Right. `WclFocusManager.MoveFocus` searches eligible arranged tab stops in the requested direction, prioritizes perpendicular-axis beam overlap and then nearest center distance, and does not wrap. The Avalonia presenter routes unmodified arrow keys through Runtime after routed KeyDown handlers. If no candidate is found, it leaves the native event unhandled. Directional geometry now maps RenderTransform / RenderTransformOrigin through nested ancestors (including TransformGroups) and intersects candidate polygons with transformed ClipToBounds ancestor polygons. Occlusion/z-order ranking and WinUI XYFocus overrides remain open; the former needs an explicit Runtime visual stacking / ZIndex contract before implementation. Regression tests cover vertical movement, reverse movement, no-wrap and beam preference.


### Access-key navigation (2026-12-31)

Initial access-key support includes the attached `AccessKeyManager.AccessKey` property, routed `UIElement.AccessKeyInvoked` notification, and Avalonia Alt+key routing after Runtime KeyDown handlers. Lookup is scoped to the active logical focus scope and follows visual order. Buttons raise Click; check boxes toggle and raise Click; other matching tab stops receive programmatic focus. The current XAML subset accepts a literal single Unicode text element. Duplicate-key cycling, visible underline/display modes, configurable access-key scopes, localized key mapping and binding/style support remain open.

### Z-order-aware directional focus navigation (2026-12-31)

Added the Runtime attached integer `WclPanel.ZIndex`, exposed to XAML as `WclPanel.ZIndex`. Higher values are rendered in front; equal values preserve the later-sibling-on-top ordering. The Avalonia adapter maps the value to native `Visual.ZIndex` and observes Runtime state changes so programmatic updates are reflected without rebuilding controls. The property does not reorder Runtime `VisualChildren` or tab traversal.

Added `WclFocusManager.IsSpatialNavigationOccluderProperty`, exposed as `FocusManager.IsSpatialNavigationOccluder`. This is an explicit opt-in contract: the caller guarantees the element paints its complete arranged rectangle fully opaque. Directional navigation now ignores a candidate only when one such element is in front and its transformed, clipped polygon fully covers the candidate's transformed, clipped polygon. Partial coverage remains eligible, and an ancestor with opacity below 1 prevents its descendant from acting as an opaque occluder. WCL does not guess whether a Background or control template paints an opaque surface.

Remaining limitations: the union of multiple occluders is not combined, partial-visible-area scoring is not implemented, only rectangular arranged coverage is representable, and native shape/alpha coverage plus platform-specific XYFocus overrides remain open. Pointer hit testing still has its separately documented z-order / transform / clipping limitations; this work only completes the directional focus geometry slice.

Regression coverage verifies transformed complete occlusion, partial overlap, transparent ancestors, equal-Z sibling order, ZIndex precedence, XAML materialization, live Runtime-to-Avalonia updates and unchanged tab order. Verification on 2026-12-31: `dotnet build wcl/Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 566/566; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `f4ac1b5` (`feat(runtime): account for z-order occlusion in spatial focus`).

### Multi-occluder directional focus coverage (2026-12-31)

Extended occlusion-aware directional navigation from a single covering surface to the union of multiple front-most opaque surfaces. Each occluder polygon is intersected with the candidate's transformed/clipped polygon first. A vertical sweep then partitions the arrangement at polygon vertices and edge intersections; interval merging per slab calculates union area without double-counting overlaps. The candidate is skipped only when that union covers its complete visible polygon. A single individually complete occluder retains the fast path.

The sweep is bounded to 32 intersecting polygons for a candidate because its arrangement step is quadratic in the edge count. Beyond that bound, WCL conservatively does not apply union-based exclusion rather than spending unbounded time in a dense visual tree. The opt-in opaque-rectangle contract and transparent-ancestor handling are unchanged. Shape/alpha-aware coverage, partial-visible-area scoring and platform-specific XYFocus remain open.

Regressions cover two overlapping rectangles whose union fully covers a target, two partial rectangles leaving a visible gap, and two rotated surfaces whose intersection areas would be incorrectly double-counted by naive area summation. Verification on 2026-12-31: `dotnet build wcl/Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 569/569; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `61eaeac` (`feat(runtime): combine spatial focus occlusion coverage`).

### Duplicate access-key cycling (2026-12-31)

Extended `WclAccessKeyManager.TryInvokeAccessKey` to collect all currently eligible matches in the active focus scope rather than stopping at the first one. When several elements share a key, repeated `Alt+key` dispatch cycles through them in visual-tree order. The cycle state belongs to the per-window `WclFocusManager`, uses weak references for its previous scope/target, and restarts when the key or active scope changes, the previous target is no longer among the eligible matches, or there are no matches. Candidate discovery is refreshed on every invocation, so hidden/disabled/removed elements stop participating. Button and CheckBox activation semantics remain unchanged.

Added Runtime tests for visual-order cycling, key changes, nested focus scopes, live eligibility changes and scope changes, plus an Avalonia Headless integration test proving repeated native `Alt+O` events activate duplicate XAML Buttons in sequence. Remaining access-key work includes visible cues/display modes, configurable scope-owner behavior, keyboard-layout/localization handling, Binding/Style support and broader backend parity. Verification on 2026-12-31: `dotnet build wcl/Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 572/572; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `adfdc9a` (`feat(runtime): cycle duplicate access keys`).

### Automatic focus-scope restoration on navigation (2026-12-31)

Connected the existing per-scope focus memory to both Runtime navigation paths. When Tab / Shift+Tab or directional navigation is about to enter a focus scope from outside its subtree, `WclFocusManager` now attempts to restore the scope's last focused eligible descendant using the same navigation reason (`Tab` or `Directional`). If the remembered element is now hidden or disabled, the manager falls back to the first eligible tab stop in that scope; if the host rejects that remembered target, other eligible stops are tried. When the scope has no prior memory, the navigation-selected candidate is retained, preserving first-entry Tab order and XYFocus geometry.

The transition is directional: moving from a nested scope into one of its ancestor scopes does not restore an element back inside the nested scope, so the global Tab sequence remains continuous. Explicit `TryFocus` calls and pointer-originated focus are unchanged and continue to honor the requested target. Nested presenters keep using the existing root `WclFocusManager`; no second native focus manager was introduced.

Added Runtime regressions for Tab restore, disabled-target fallback, ancestor-scope exit, first-entry directional target preservation, and directional restore with the correct host reason. Added an Avalonia Headless integration test that sends native Tab events and verifies restoration plus continued navigation to the following element. Updated `PLAN.md` and the Runtime README.

Verification on 2026-12-31: `dotnet restore Wcl.sln -m:1`; `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 578/578; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `f65b38e` (`feat(runtime): restore focus when entering scopes`).

### Access-key mnemonic cues (2026-12-31)

Connected the existing Runtime `AccessKeyManager.AccessKey` metadata to visible Avalonia cues for WCL Button and CheckBox text. These native contents use `Avalonia.Controls.Primitives.AccessText` when an access key is assigned. The adapter finds the first case-insensitive matching Unicode text element and feeds it to AccessText's mnemonic syntax; literal underscores are doubled so ordinary text containing `_` remains intact. If the attached key is applied after the initial native proxy was created, the adapter upgrades the cached text presenter to AccessText; changing the key later also refreshes the already-created content through the dependency property's StateChanged notification. Controls without an assigned access key continue to use an ordinary TextBlock.

LeftAlt / RightAlt keydown shows the underline, and release or visual-tree detach hides it. Cues are limited to currently eligible Button/CheckBox targets inside the active logical focus scope, matching the scope used by Runtime access-key lookup. When a matching Alt+key activation changes the active scope, the visible cue set is refreshed. This is a mnemonic underline, not the floating WinUI keytip badge UI; keytip display modes, configurable scope-owner policies, keyboard-layout localization and Binding/Style support remain open.

Regression coverage verifies Button and CheckBox content, underscore escaping, live attached-key changes, Alt show/hide, duplicate-key activation order and active-scope filtering. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 579/579; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `b420917` (`feat(runtime): show access-key underlines`).

### Configurable access-key scopes and external scope owners (2026-12-31)

Added the Runtime attached properties `IsAccessKeyScope` and `AccessKeyScopeOwner`. `IsAccessKeyScope=True` declares an independent access-key scope; the nearest nested scope wins and excludes its candidates from the enclosing scope. `AccessKeyScopeOwner` lets an element (and its descendants unless a nearer scope is declared) share a different scope owner, even when the owner and target are in separate visual branches. The owner must have `IsAccessKeyScope=True`; clearing the flag makes an existing association inactive. Without these properties, the default remains the active logical `FocusManager.IsFocusScope` / root scope.

`WclAccessKeyManager.GetActiveAccessKeyScope` resolves the current effective scope from focused ancestry; `GetAccessKeyScopeForElement` computes candidate membership. Access-key activation now traverses the managed Runtime root and filters by effective scope, so multiple branches can participate in one duplicate-key cycle. The access-key cycle accepts an external scope identity outside the managed root. The Avalonia AccessText cue filter uses the same scope resolution.

XAML support: Boolean literal or OneWay/OneTime Binding for `IsAccessKeyScope`; OneWay/OneTime Binding to a WCL FrameworkElement or null for `AccessKeyScopeOwner`. Direct literal element references, StaticResource, DynamicResource and TemplateBinding are not implemented for the owner property. Tests cover two branches sharing one external owner, nested scope exclusion, invalid owner rejection, clearing owner scope state, live owner Binding, activation order and cue filtering. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 582/582; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `f864ae1` (`feat(runtime): support access-key scope owners`).

### Floating access-key KeyTips (2026-12-31)

Added the next WinUI-style access-key display layer on top of the existing mnemonic underline. Avalonia now creates a non-hit-testable overlay with floating badges for eligible access-key targets in the active effective access-key scope. Badges appear on Alt keydown, remain after Alt is released, and are dismissed by Escape or by an invocation whose selected target has `ExitDisplayModeOnAccessKeyInvoked=True` (default). The key sequence can therefore be completed after releasing Alt. Duplicate-key cycle selection is returned from `TryInvokeAccessKey` so display-mode behavior follows the exact activated target rather than another duplicate candidate.

Added routed `UIElement.AccessKeyDisplayRequested` and `AccessKeyDisplayDismissed` events, plus attached Runtime properties for `KeyTipPlacementMode` (`Auto`, `Bottom`, `Top`, `Left`, `Right`, `Center`, `Hidden`), `KeyTipTarget`, horizontal/vertical offsets and `ExitDisplayModeOnAccessKeyInvoked`. The builder accepts literals for placement/offset/exit behavior and OneWay/OneTime Binding to a WCL FrameworkElement or null for `KeyTipTarget`. Auto currently uses a bottom placement; collision-aware placement remains open. The keytip overlay is currently Avalonia-only; the existing mnemonic underline behavior remains unchanged.

Regression coverage verifies badge creation, right placement offsets, Hidden, Alt-release persistence, unmodified-key invocation, routed display events and Escape dismissal. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 583/583; `Wcl.SkiaTests` 21/21; `git diff --check` passes.

### Layout-aware and localizable access keys (2026-12-31)

Changed Avalonia access-key activation to consume the text produced by the active keyboard layout / IME (`TextInput`) instead of matching `KeyDown.Key.ToString()`. Alt opens the keytip display; the following typed text is matched against the mnemonic, so a Cyrillic access key can be activated even when the underlying virtual key is the Latin-position key. Matching and keytip badge uppercasing use `CultureInfo.CurrentCulture`; `WclAccessKeyManager.AreAccessKeysEqual` is shared with duplicate-cycle identity so culture-sensitive casing is consistent. The existing single-Unicode-text-element access-key contract remains unchanged.

`AccessKeyManager.AccessKey` now supports OneWay/OneTime Binding (null resolves to empty) and literal Style setters, in addition to literals. This allows a localization view-model to change the mnemonic at runtime; the keytip badge and AccessText cue update with the new value. Automatic `x:Uid` resource localization is not implemented for AccessKey. The Avalonia adapter routes unmatched TextInput normally to the focused Runtime element.

Regression coverage verifies Cyrillic `й` activation despite a mismatched virtual-key enum, no activation from that virtual key alone, Turkish `tr-TR` case-insensitive matching, duplicate cycling after Alt release, live localized Binding updating the visible keytip and activation, and Style-provided defaults. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 585/585; `Wcl.SkiaTests` 21/21; `git diff --check` passes.

### Access-key resource localization (2026-12-31)

Extended the XAML resource subset with `x:String` dictionary entries. `AccessKeyManager.AccessKey` now resolves `StaticResource` values of type String and observes live `DynamicResource` values. Both forms work on the attached property and on Style setters, so applications can keep language-specific mnemonics in resource dictionaries and replace them at runtime without rebuilding the visual tree. Non-string StaticResource values are rejected with a use-site diagnostic; every applied value still passes the single-Unicode-text-element validation.

Regression coverage verifies direct StaticResource lookup, rejection of a Boolean resource, live direct DynamicResource replacement, and StaticResource/DynamicResource Style setters. Automatic localization metadata such as `x:Uid` and resource-key generation are still unsupported. Verification on 2026-12-31: `dotnet build Wcl.sln -m:1 --no-restore` completed with 0 warnings / 0 errors; `Wcl.Tests` 589/589; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `8b703ca` (`feat(runtime): localize access keys through resources`).


### Access-key TemplateBinding (2026-12-31)

Added `AccessKeyManager.AccessKey` to the allow-listed `WclTemplateBindingExpression` source paths. The Avalonia builder supports the matching attached-property path inside `ControlTemplate`, propagating both the initial templated-parent value and subsequent live changes through the existing `StateChanged` lifecycle. Invalid one-Unicode-text-element values continue to be rejected by the normal access-key validation. Regression coverage checks initial propagation, live replacement and clearing. `x:Uid`-based automatic localization metadata remains open. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 590/590; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


### Automatic XAML localization through x:Uid (2026-12-31)

The parser and IR now preserve non-empty `x:Uid` metadata. The Avalonia `BuildRuntimeWindow` path creates optional live string-resource expressions using `${Uid}.${PropertyPath}`. Supported targets are `Window.Title`, Content on content controls without an explicit visual child, TextBlock/TextBox Text, `AccessKeyManager.AccessKey`, and `AutomationProperties.Name` / `HelpText`. The usual Runtime resource lookup applies (element local resources, visual ancestors/Window, application resources), including theme and merged dictionary precedence. Values refresh on dictionary mutations, theme changes and reparenting. A missing or removed entry restores the authored XAML fallback; when no literal was supplied, the current Style-provided value is retained as the fallback. Explicit Binding, StaticResource, DynamicResource and TemplateBinding expressions take precedence. `AutomationProperties.AutomationId` is intentionally excluded so automation IDs remain stable. Compiled PRI package loading, automatic OS culture selection, resource-key generation and localization on legacy `BuildWindow` are not included; direct `.resx` / `.resw` XML loading is implemented in the follow-up section below.

Added `FrameworkElement.BindDynamicResourceWithFallback<T>` as an opt-in optional-resource API without changing normal `BindDynamicResource<T>` missing-resource errors. Regression coverage verifies parser metadata and empty UID rejection, resource fallback restoration including type mismatch, resource scope precedence, replacement of merged language dictionaries, live Window title/text/content/access-key/automation updates, Style fallback retention, and localization inside ControlTemplate visuals. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 596/596; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


### Application localization manager and RESX/RESW string loading (2026-12-31)

Added backend-neutral `WclLocalizationManager` with culture registration, exact-culture/parent-culture fallback, an optional configured default-language chain, `SetLanguage`, `RemoveLanguage`, `ClearLanguage`, `CurrentLanguage`, `Languages` and `LanguageChanged`. Its stable `Resources` dictionary is merged into application resources once. Language selection swaps its merged dictionary sequence in one observable update, allowing existing Avalonia `BuildRuntimeWindow` `x:Uid` expressions and other DynamicResource consumers to update without rebuilding the tree. The manager does not change `CultureInfo.CurrentCulture` or auto-select the operating-system language.

Added `WclResourceDictionary.ReplaceMergedDictionaries`, validating cycles/duplicate references before atomically updating the merge sequence and subscriptions, then emitting one change notification. Added `WclLocalizationResourceLoader.LoadResx` / `LoadResw` and manager convenience methods. The loader reads plain string XML entries only, allows `System.String` type declarations, ignores standard RESX headers/metadata, rejects serialized object and mimetype entries, prohibits DTD/external-entity resolution and limits input to 4 MiB of XML characters. Compiled PRI package loading and automatic OS-language selection remain unsupported. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 607/607; `Wcl.SkiaTests` 21/21; `git diff --check` passes.

Regression coverage verifies exact/parent/default culture precedence, active fallback changes when language dictionaries are added or removed, invalid selection, clearing and language events, atomic merge replacement/subscription detach, plain-text resource loading, DTD/object-resource/malformed-entry rejection, and switching the language of an already-built Avalonia XAML window.

### Transactional localization registry updates (2026-12-31)

Hardened `WclLocalizationManager.AddLanguage` and `RemoveLanguage`: the registry mutation is now rolled back if rebuilding the active merged-resource chain fails validation. This prevents a failed registration (for example, a dictionary that would introduce a resource lookup cycle) from leaving `Languages` inconsistent with the live `Resources` graph. Added regression coverage for failed active-language registration and verified the previously selected language, merged dictionary sequence and lookup results remain unchanged. Verification: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 608/608; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `f1d16fc` (`fix(runtime): make localization updates transactional`).

### TextBox PlaceholderText and x:Uid localization (2026-12-31)

Added the backend-neutral `WclTextBox.PlaceholderText` dependency property and synchronized it with Avalonia's native `TextBox.PlaceholderText`. The XAML compatibility registry now accepts the property on TextBox. Runtime construction supports literal values, Binding, StaticResource and DynamicResource; TextBox styles support literal / StaticResource / DynamicResource setters, with the parser's Style setter resource allow-list extended accordingly. `x:Uid` now generates `<Uid>.PlaceholderText` localization keys, updates the prompt live when resources change, and restores the authored or effective Style fallback when a translation is removed. Explicit Binding, StaticResource and DynamicResource expressions take precedence over `x:Uid` localization.

Regression coverage exercises native-property synchronization, direct literal/StaticResource/DynamicResource/Binding values, live Style DynamicResource, TextBox Style fallback, live `x:Uid` replacement and fallback restoration, and explicit expression precedence. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 609/609; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `5218354` (`feat(runtime): localize text box placeholder text`).

### Window.Title OneWay / OneTime binding (2026-12-31)

Extended the Avalonia `BuildRuntimeWindow` path so `Window.Title` can use a data-only `{Binding ...}` expression. The binding is anchored to the root Runtime visual rather than the native Linux desktop window (through Avalonia), allowing it to share the normal Runtime binding lifecycle and be disposed by `DisposeRuntimeTree` on Window close. OneWay (default) supports the root visual's DataContext and ElementName sources; OneTime is deferred until the initial Runtime tree, DataContext and namescope are assembled. Values are converted using the builder's invariant string conversion and null becomes an empty title.

The native Window itself remains outside the namescope. Consequently Window.Title rejects TwoWay, RelativeSource FindAncestor, TemplateBinding, ElementName references to the Window root itself, and usage without a Runtime root visual. Regression coverage verifies initial and live DataContext updates, ElementName updates, OneTime snapshot behavior, teardown after close, and all unsupported cases. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 616/616; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `9d0efb5` (`feat(runtime): bind window title in runtime windows`).


### TextBox.IsReadOnly Runtime property and Binding target (2026-12-31)

Added the backend-neutral `WclTextBox.IsReadOnly` dependency property and synchronized it from Runtime state to Avalonia's native `TextBox.IsReadOnly`. The compatibility registry accepts the property on TextBox in both XAML validation paths. Runtime XAML construction supports literal values and OneWay / OneTime Binding; the property is also a literal TextBox Style Setter target. TwoWay Binding is intentionally rejected because the read-only flag is not an editable target.

Regression coverage verifies live DataContext Binding updates through the Runtime property into the native control, literal local-value precedence over a Style Setter, Style application, and TwoWay rejection. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 618/618; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


### TextBox.MaxLength Runtime property and Binding target (2026-12-31)

Added the backend-neutral `WclTextBox.MaxLength` dependency property with a default of zero (unlimited) and a non-negative value invariant. The Avalonia TextBox proxy synchronizes the Runtime property to the native `TextBox.MaxLength`; the compatibility registry accepts the XAML property. Runtime construction supports literal values, OneWay / OneTime Binding, and literal TextBox Style setters. Binding conversion uses invariant integer parsing; invalid or negative values produce a source-aware `WclException` rather than silently selecting a fallback. TwoWay Binding is rejected. The legacy native `BuildWindow` path also applies the property directly to Avalonia TextBox.

Regression coverage verifies live OneWay DataContext changes through the Runtime/native pair, OneTime snapshot semantics, style application and local-value precedence, the zero/unlimited default, negative literal and Binding rejection, and TwoWay rejection. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 622/622; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


### Strict Binding target conversion and source-aware errors (2026-12-31)

Standardized the Avalonia Runtime builder's OneWay / OneTime target conversion policy for supported scalar and geometry targets. Boolean, enum, integer, size, thickness, point, transform and opacity converters no longer silently substitute values such as `false`, enum zero, `-1`, `Auto`, zero thickness or opacity one when a non-null input is malformed. Invalid values raise a `WclException` carrying the originating XAML property location. Opacity is validated in the inclusive 0..1 range before assignment; sizes, thicknesses and points are validated for the target Runtime invariants, including typed source values. Property-specific null mappings are retained for compatibility (`Width` / `Height` to Auto, thickness to zero, transform to null, transform origin to center, selected index to -1, nullable Boolean to null, and established defaults for other scalar targets).

For live source notifications, a failed target conversion leaves the previous valid target value intact and propagates the source-aware exception to the notifying caller; a later valid notification can recover the existing binding. Regression tests cover invalid Boolean, enum, size, thickness, point, opacity, integer and nullable Boolean values, plus live failure / recovery. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 624/624; `Wcl.SkiaTests` 21/21; `git diff --check` passes.

### TextBox.MaxLength StaticResource / DynamicResource support (2026-12-31)

Extended the Avalonia Runtime XAML path so `TextBox.MaxLength` can consume `StaticResource` and `DynamicResource`, including resource-backed Style setters. Added restricted `x:Int32` resource materialization in the secure parser/builder path; resource values are typed as `Int32`, and MaxLength still rejects negative values. Direct and Style DynamicResource expressions track application-resource updates and detach with the Runtime visual lifetime. Binding conversion was tightened to accept only `int`, invariant integer strings, or the established null-to-zero mapping; unrelated types now raise source-aware `WclException`s. TwoWay remains unsupported.

Regression coverage verifies direct and Style StaticResource / DynamicResource application, propagation to native Avalonia TextBox, live application-resource replacement, post-close detachment, negative resource rejection, and wrong-type Binding rejection. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 626/626; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


## TextBox.IsReadOnly resource parity (2026-12-31)

Extended `TextBox.IsReadOnly` beyond literal, Style literal and OneWay/OneTime Binding values. Direct properties and Style setters now accept `StaticResource` and `DynamicResource` backed by Boolean resources (including XAML `x:Boolean`). Dynamic resource subscriptions are owned by the Runtime visual lifetime and detach on Window close. Parser validation explicitly permits these resource expressions only for the supported IsReadOnly target; unrelated unsupported Style resource references remain rejected. TwoWay remains unsupported. Regression coverage verifies direct/static, direct/dynamic, style/static, style/dynamic values, native Avalonia synchronization, live updates and cleanup after close. Verification: solution build 0 warnings/errors; Wcl.Tests 627/627; Wcl.SkiaTests 21/21.


### TextBox editing resource parity (2026-12-31)

Added direct and Style Setter resource support for `TextBox.AcceptsReturn` and `TextBox.TextWrapping`. `AcceptsReturn` accepts Boolean resources (including XAML `x:Boolean`); `TextWrapping` requires a typed `WclTextWrapping` resource. Both properties accept StaticResource and DynamicResource, synchronize through their existing Runtime dependency properties to Avalonia, and release dynamic subscriptions with the Runtime visual lifetime. Parser validation and the Style target allow-list were extended narrowly; unrelated resource references remain rejected. Regression coverage verifies direct static/dynamic values, Style static/dynamic values, live updates, native Avalonia synchronization and cleanup after Window close. Verification: solution build 0 warnings/errors; Wcl.Tests 628/628; Wcl.SkiaTests 21/21.

### CheckBox and ScrollViewer resource parity (2026-12-31)

Extended direct Runtime property resource support to `CheckBox.IsThreeState`, `ScrollViewer.HorizontalScrollBarVisibility`, `ScrollViewer.VerticalScrollBarVisibility` and `ScrollViewer.BringIntoViewOnFocusChange`. Boolean properties require Boolean resource values; scrollbar visibility properties require typed `WclScrollBarVisibility` values. All four properties accept StaticResource / DynamicResource on direct properties and resource-backed Style setters. Dynamic subscriptions follow the Runtime visual lifetime and detach when the Window closes. Parser Style-resource validation and the StaticResource property allow-list were extended narrowly; unsupported resource references remain rejected.

Regression coverage verifies direct static/dynamic references, Style static/dynamic references, live application-resource replacement, and post-close detachment. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 629/629; `Wcl.SkiaTests` 21/21; `git diff --check` passes. WCL implementation commit: `c0c6085` (`feat(runtime): extend control resource support`); WCL documentation commit: `325f9e1` (`docs: record control resource parity`).

### CheckBox and selection resource parity (2026-12-31)

Extended direct Runtime resource support to `CheckBox.IsChecked`, `ComboBox.SelectedIndex` and `ListView.SelectedIndex`. `IsChecked` accepts Boolean resources; both selection properties require typed Int32 resources. StaticResource and DynamicResource are supported on direct properties and resource-backed Style setters. Dynamic subscriptions are owned by the Runtime visual tree and detach on Window close. Parser resource-reference allow-lists were extended narrowly; unsupported property references remain rejected.

Regression coverage verifies direct StaticResource / DynamicResource values, Style DynamicResource values, live updates, and post-close detachment. Verification on 2026-12-31: solution build 0 warnings / 0 errors; Wcl.Tests 630/630; Wcl.SkiaTests 21/21; `git diff --check` passes. WCL implementation commit: `e116db7` (`feat(runtime): support selection resources`).


### ContentPresenter content resources (2026-12-31)

Extended the Avalonia Runtime `ContentPresenter.Content` path to resolve arbitrary non-null StaticResource values and observe live DynamicResource values. A dynamic replacement updates the Runtime content and its projected Avalonia visual; the resource subscription is owned by the Runtime visual lifetime and is detached on Window close. Existing Binding and TemplateBinding paths remain unchanged. The resource-reference allow-list is intentionally narrow: this addition applies to the Runtime ContentPresenter, not arbitrary controls' Content properties. Regression coverage verifies initial StaticResource and DynamicResource values, native visual projection, live replacement and post-close detachment. Verification: solution build with 0 warnings / 0 errors; Wcl.Tests 631/631; Wcl.SkiaTests 21/21; `git diff --check` passes.


### Focus-scope resource support (2026-12-31)

Extended the attached `FocusManager.IsFocusScope` property to accept Boolean `StaticResource` and live `DynamicResource` values. Resource-backed Style setters support both static and dynamic references. Dynamic updates immediately change the effective focus-scope metadata, and subscriptions are detached when the Runtime visual tree closes. Binding and literal behavior remain unchanged. The parser resource-reference allow-list was extended only for this attached property. Regression coverage verifies direct static/dynamic references, dynamic Style setters, live updates and post-close detachment. Verification: solution build with 0 warnings / 0 errors; Wcl.Tests 632/632; Wcl.SkiaTests 21/21; `git diff --check` passes.


### Spatial-navigation occluder Binding (2026-12-31)

Extended the attached `FocusManager.IsSpatialNavigationOccluder` property from Boolean literals to OneWay / OneTime Binding. Source changes update the Runtime focus-navigation metadata through the existing strict Boolean conversion path; Binding lifecycle remains owned by the Runtime visual tree and is disposed when the Window closes. TwoWay is not supported because this is declarative navigation metadata, not an editable target. Regression coverage verifies initial state, live source updates and post-close detachment. Verification: solution build completed with 0 warnings / 0 errors; Wcl.Tests 633/633; Wcl.SkiaTests 21/21; `git diff --check` passes.


### `x:Bind` compiler boundary audit (2026-12-31)

Audited the current Kotlin XAML model, .NET WCL parser/IR/runtime and build graphs. The repository has no existing compile-time XAML generator or MSBuild integration; `xaml-core` preserves XML attributes as strings, while `Wcl.Parser` builds the runtime-oriented IR consumed by `Wcl.Render`. Documented a separate .NET/Roslyn compiler pipeline and a deliberately narrow first slice in `ai/logics/07-xbind-compiler-design.md`. This is an architecture milestone, not an `x:Bind` implementation. The audit also identified literal-only transform component values inside transform property elements as a separate remaining runtime Binding gap; immutable transform records mean live support needs a replacement/observable model rather than mutation.

### Transform component OneWay / OneTime Binding (2026-12-31)

Extended `RenderTransform` property-element materialization so `TranslateTransform.X/Y`, `ScaleTransform.ScaleX/ScaleY` and `RotateTransform.Angle` accept OneWay and OneTime Binding. Component updates replace the immutable leaf transform and rebuild every enclosing `TransformGroup`; the updated root is published through the existing Runtime-to-Avalonia synchronization path. Transform component conversion accepts any finite numeric value (including negative offsets/scales and angles outside 0..1), rather than reusing the 0..1 opacity converter. TwoWay is explicitly rejected. Binding expressions remain owned by the Runtime target and are disposed with the visual tree.

Regression coverage verifies initial and live values for all three transform kinds in a nested group, native Avalonia synchronization, OneTime snapshot semantics, TwoWay rejection and source-subscription cleanup on Window close. Verification on 2026-12-31: `dotnet build Wcl.sln --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` 635/635; `Wcl.SkiaTests` 21/21; `git diff --check` passes.


Extended transform property-element components `TranslateTransform.X/Y`, `ScaleTransform.ScaleX/ScaleY` and `RotateTransform.Angle` with finite numeric `StaticResource` and live `DynamicResource` support. Dynamic changes rebuild immutable transform leaves and enclosing groups, then publish through Runtime-to-Avalonia synchronization. Resource types and finiteness are validated with source-aware diagnostics. Dynamic subscriptions are owned by the Runtime target visual and stop after teardown. Literal and OneWay/OneTime Binding support remains; TwoWay and TemplateBinding are not supported for component properties. Regression coverage verifies all three transform types, static/dynamic resolution, live updates and post-close detachment. Verification on 2026-12-31: solution build 0 warnings / 0 errors; Wcl.Tests 636/636; Wcl.SkiaTests 21/21; `git diff --check` passes.


### TwoWay nullable and numeric write-back validation (2026-12-31)

Hardened the TwoWay scalar converter against floating-point overflow. `Convert.ChangeType` can produce infinity for an out-of-range textual float/double input on modern .NET rather than throwing; the Runtime now rejects non-finite `Single` and `Double` values both after conversion and when already-typed values are passed through. Existing nullable behavior is retained: empty and whitespace-only text becomes null only for nullable source properties. Invalid numeric text and integral/decimal overflow remain conversion diagnostics and do not mutate the source.

Regression coverage verifies nullable decimal whitespace-to-null, `decimal.MaxValue` acceptance and one-above-maximum rejection, plus finite valid values and overflow rejection for both `float` and `double`. Existing builder regressions continue to cover non-nullable integer empty input, invalid text, integer overflow and later valid recovery. Verification on 2026-12-31: solution build 0 warnings / 0 errors; Wcl.Tests 645/645; Wcl.SkiaTests 21/21; `git diff --check` passes.


### PreviewHost trust boundary and CI rendering tests (2026-12-31)

The PreviewHost now uses `BuildUntrustedRuntimeWindow` for all input documents by default. Document event wiring is disabled, Binding uses the `[WclBindingAccessible]` allow-list, and the builder receives neither an application DataContext nor application resources. The explicit `--allow-document-events` CLI option enables only the fixed PreviewHost resolver, which recognizes `OnDemoButtonClick`; arbitrary method names still fail and no other trust boundary is relaxed. Regression tests verify default event suppression, fixed-handler opt-in, rejection of unknown names, null DataContext and denial of unmarked Binding getters.

WCL GitHub Actions now runs `Wcl.SkiaTests` separately after `Wcl.Tests`, so the 21 rendering/geometry regressions are included in every workflow run. Numeric TwoWay tests now cover invariant decimal syntax under `ru-RU`, no thousands separators, typed decimal/double round-trip precision, current-culture OneWay StringFormat, and TwoWay StringFormat rejection. Verification on 2026-12-31: Release solution build 0 warnings / 0 errors; Wcl.Tests 656/656; Wcl.SkiaTests 21/21; `git diff --check` passes.

### TwoWay numeric conversion boundary regression coverage (2026-12-31)

Extended the typed numeric write-back regression suite without changing the conversion algorithm: it already converts through the requested source-property type and verifies that converting the result back to the original input type reproduces the original value. New cases cover the `2^53` precision boundary for signed and unsigned 64-bit integers written to `double`, the `2^24` boundary for `double` written to `float`, fractional floating-point input written to an integer, signed-negative input written to `ulong`, integer overflow, and `decimal`/`double` range overflow. Failed conversions retain the previous source value and emit `BindingConversionFailed`; exactly representable boundary values remain accepted. This supplements the existing tests for invariant text parsing, underflow-to-zero rejection, non-finite floating values and decimal/floating round-trip precision. Release verification: `dotnet build Wcl.sln --configuration Release --no-restore -m:1` completed with 0 warnings / 0 errors; `Wcl.Tests` passed 661/661 and `Wcl.SkiaTests` passed 21/21.


### Typed numeric conversion matrix and enum write-back validation (2026-12-31)

A complete 11 × 11 TwoWay conversion matrix now exercises every supported numeric CLR type pair (`byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal`) using an exactly representable value. Existing boundary cases cover precision loss, fractions, signed/unsigned range mismatches, overflow and decimal/floating conversion limits. The audit also found that numeric-to-enum write-back bypassed the round-trip rule used by ordinary numeric properties; for example, a fractional value could be rounded to an existing enum member. Numeric enum input now must round-trip through the enum's underlying integral type unchanged before `Enum.IsDefined` is applied. Case-insensitive enum-name input remains supported; non-numeric non-string inputs fail closed. Regression tests verify an exact declared numeric value is accepted and fractional/overflowing values leave the source unchanged.

Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 663/663 and `Wcl.SkiaTests` passed 21/21. The numeric matrix covers all 121 supported numeric source/target pairs. `git diff --check` passes.


### XAML numeric and geometry parsing audit (2026-12-31)

Standardized the remaining numeric literal boundaries across the parser and both Avalonia builder paths. `RelativeSource.AncestorLevel` uses invariant integer parsing. Runtime and legacy Grid definitions now share an explicit invariant GridLength parser for `Auto`, fixed pixel values, `*` and weighted Star values. This closes a locale-dependent acceptance bug in `Avalonia.GridLength.Parse`, which accepted a comma decimal such as `1,5*` when `ru-RU` was active. Style Setter Opacity now shares strict parsing with direct Opacity properties; direct and programmatic StaticResource Opacity values are validated against the inclusive 0..1 range before assignment. Programmatic StaticResource Double / Thickness values are also checked for finiteness and geometry validity. Width / Height, Window minimum dimensions, spacing, Grid definition constraints and Thickness totals reject invalid non-finite or out-of-range values; Grid minimum constraints must be finite and maximum constraints may additionally use positive infinity. Regression tests verify invariant GridLength and GridView width parsing under `ru-RU`, rejection of comma decimal/group separators, both builder paths, Style Setter parsing, and invalid resource-backed values.

Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 670/670 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passes. This was local verification; the GitHub-hosted Actions run was not checked.


### Resource-value validation follow-up (2026-12-31)

Extended source-aware validation to programmatic StaticResource and DynamicResource numeric / geometry values. Width and Height reject NaN, infinities and negatives (literal `Auto` remains valid); Opacity must remain within 0..1; Margin / Padding require finite non-negative Thickness sides and finite horizontal / vertical totals; RenderTransformOrigin requires finite coordinates. DynamicResource replacement values are validated before assignment, and rejected updates preserve the last valid target value while reporting the originating XAML location. The `x:Double` resource type now accepts any finite signed value, with constraints imposed by its consuming property; negative TranslateTransform offsets are therefore allowed while negative dimensions are rejected. Regression coverage includes non-finite / negative size updates, invalid Opacity, Thickness and Point updates, target-value preservation and signed transform resources.

Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 673/673 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passes. This was local verification; GitHub-hosted Actions was not checked.


### Style Point resource and application fallback follow-up (2026-12-31)

Applied finite-coordinate validation to Style Setter `RenderTransformOrigin` values backed by StaticResource and DynamicResource. Invalid live replacements raise a source-aware WclException and leave the prior style value unchanged. Fixed `BuildRuntimeWindowCore` resource-scope initialization so application resources are pushed before Window.Resources is materialized; this enables application-level StaticResource fallback from within Window Style setters, consistent with the documented scope precedence. If Window resource creation fails, the application scope is popped before rethrow; on normal paths the existing finalizer pops Window and application scopes. Regression tests cover successful application Point fallback into a Style, invalid non-finite static Point resource, and invalid dynamic Point replacement with last-value preservation.

Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 674/674 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passes. This was local verification; GitHub-hosted Actions was not checked.


### Transform resource type-boundary follow-up (2026-12-31)

Closed the remaining custom-subclass paths for `WclTransform`. The Runtime `RenderTransform` dependency property now validates the complete transform recursively and accepts only `TranslateTransform`, `ScaleTransform`, `RotateTransform` and `TransformGroup` containing supported children. This protects direct Runtime assignments and Binding / TemplateBinding updates before the Avalonia adapter receives a value. The builder also performs source-aware `WclException` validation for programmatic StaticResource / DynamicResource values used by direct properties and Style setters, plus StaticResource values used by VisualState RenderTransform setters. Unsupported nested children are rejected. Failed DynamicResource callbacks preserve the last successfully assigned transform according to the existing expression lifecycle.

Regression coverage includes direct Runtime property assignments, unsupported root and nested resource values, direct DynamicResource target preservation, Style DynamicResource and VisualState StaticResource paths. Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 676/676 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passes. This was local verification; GitHub-hosted Actions was not checked.


### Brush resource and Style Setter validation follow-up (2026-12-31)

Centralized brush-resource consumption through a source-aware validator for direct StaticResource properties, direct DynamicResource expressions and Brush-valued Style setters. Programmatic `WclSolidColorBrush` resources are checked for a non-empty color and parsed by Avalonia before native assignment; wrong resource types and malformed brush syntax report the consuming property / Setter source. Invalid DynamicResource updates retain the last successfully applied native brush, and later valid replacements apply normally. XAML-declared SolidColorBrush entries are parsed when the Window resource scope is materialized, so an invalid declaration fails even if unused. Extended Style Setter IR parsing and Builder materialization to accept literal Background / Foreground colors plus typed StaticResource / DynamicResource brush values. TargetType/property validation enables Background for Button, Border, ContentPresenter and supported templated controls; Foreground is limited to TextBlock and supported templated controls. Unsupported combinations (such as TextBlock.Background or Border.Foreground) remain rejected. Regression tests cover invalid static / dynamic programmatic resources, empty colors, invalid XAML brush declarations, last-value preservation, literal/static/dynamic Style brush setters and unsupported target/property combinations.

Verification on 2026-12-31: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 682/682 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passes. This was local verification; GitHub-hosted Actions was not checked.

### Resource graph precedence and DynamicResource detach follow-up (2026-12-31)

Audited the depth-first precedence across nested theme and merged dictionaries. Lookup checks local values, recursively resolves the matching-theme branch (including that branch's merges), then the Default branch, then the current dictionary's merged dictionaries in reverse declaration order; nested lookups inherit the requested theme. Added regression tests for that ordering and for DynamicResource behavior during nested merge replacement/removal and theme dictionary replacement/removal. Existing `Changed` propagation refreshes consumers when a branch changes, and removed branches are detached so later mutations do not reach former owners. When a branch disappears and no lower-precedence value remains, a required DynamicResource retains its last successfully applied value; when a fallback entry is exposed, it applies the fallback immediately.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 685/685 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. Local verification only; GitHub-hosted Actions was not checked.

### TemplateBinding owner-thread lifecycle hardening (2026-12-31)

Closed a Runtime ownership gap in `WclTemplateBindingExpression`: binding creation now verifies both source and target on the calling thread before it subscribes or applies a value; `Dispose()` verifies both owners before changing the disposed flag or detaching either endpoint. Previously, a cross-thread disposal could detach `StateChanged` and then fail when unregistering from the target, leaving a partially disposed expression. Regression tests cover foreign-thread source/target rejection and verify that a rejected foreign-thread disposal leaves the binding fully live until it is disposed correctly on the owner thread.

Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 688/688; `Wcl.SkiaTests` 21/21; diff checks pass. Local verification only; GitHub-hosted Actions was not checked.

### VisualState transition reentrancy and overlay transaction guard (2026-12-31)

Added a per-group transition guard covering setter preflight/validation, `CurrentStateChanging`, previous-overlay clearing, new-overlay application and rollback. A nested `GoToState` request on the same group now fails before it can modify state-source entries or `_applied` bookkeeping. This closes a concrete leak: a dependency-property callback during the outer transition could previously enter a second state, attach an overlay for a different property, then return while the outer transition committed a different `CurrentState`, leaving the second overlay stranded. The guard is released in `finally` on every failure path. `CurrentStateChanged` remains post-commit and runs after release, so a listener may intentionally initiate the next transition.

Regression coverage verifies nested requests from `CurrentStateChanging` are rejected without committing state, same-group requests from a dependency-property callback do not leak an unrelated overlay, and post-commit `CurrentStateChanged` may initiate a new transition. Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 690/690; `Wcl.SkiaTests` 21/21; WCL and parent diff checks pass. Local verification only; GitHub-hosted Actions was not checked.

### Cross-group DependencyProperty overlay and post-commit event semantics (2026-12-31)

Added cross-layer regressions for two VisualState groups targeting the same DependencyProperty on the same element. They establish the current deterministic WCL policy across group boundaries: the last-applied overlay wins; transitioning one group promotes its source; clearing the winning group reveals the still-active overlay from the other group; clearing the remaining overlay reveals the local value. Also locked down post-commit notification semantics: if a `CurrentStateChanged` listener throws, `GoToState` propagates that exception but the already-committed `CurrentState` and overlay remain consistent, and a later transition can clear them normally.

Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 692/692; `Wcl.SkiaTests` 21/21; WCL and parent diff checks pass. Local verification only; GitHub-hosted Actions was not checked.

### DependencyProperty callback rollback boundary and inherited DataContext rebind (2026-12-31)

Confirmed and documented the rollback boundary for cascading `PropertyChanged` callbacks: a successful mutation of a different property is its own operation and remains committed even if the outer property's callback later throws; only the outer source mutation is rolled back. Added a regression to prevent this behavior from changing implicitly. Added inherited-DataContext binding coverage for parent context replacement, subtree reparenting, notifications from detached old parents, a second parent context replacement, and disposal. The binding tracks only the current inherited source.

Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 694/694; `Wcl.SkiaTests` 21/21; WCL and parent diff checks pass. Local verification only; GitHub-hosted Actions was not checked.

### Binding initialization registration and reentrant cleanup (2026-12-31)

Found a lifecycle gap in both `WclBindingExpression` and `WclTemplateBindingExpression`: constructors subscribed to sources and applied the initial value before registering with the target element. If the initial getter/apply callback called `target.DisposeBindings()`, cleanup could not see the in-progress expression, leaving source subscriptions alive. Refactored both APIs to construct, register, then initialize. Normal `WclBindingExpression` now attaches its TwoWay target-value handler before initial source evaluation/apply, so reentrant cleanup also detaches that handler. If registration occurs during an existing cleanup pass, the expression is disposed before initialization and does not attach or apply anything. DynamicResource already followed register-before-refresh and needed no code change. Added regression tests for initial TwoWay Binding and TemplateBinding applies that call `DisposeBindings()`.

Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 696/696; `Wcl.SkiaTests` 21/21; WCL and parent diff checks pass. Local verification only; GitHub-hosted Actions was not checked.

### Binding dispatcher refresh coalescing and stale-path recovery (2026-12-31)

Fixed a Binding refresh race where a queued worker notification for an ancestor segment could be erased by a later owner-thread notification from a deeper segment. The partial refresh could read the replacement object for the value while retaining a subscription on the old intermediate object, so subsequent changes to the replacement path were missed. Owner-thread refresh now merges the earliest pending segment before it claims work. Dispatcher callbacks leave the pending segment in the shared slot until `RefreshPath` claims it atomically with the generation change; a notification arriving in the handoff window is therefore merged rather than lost, and one arriving after the claim remains queued for the next pass. Duplicate/stale callbacks also require an active pending slot, and stale generations remain no-ops after refresh or disposal. Added a regression using a three-segment path, an ancestor replacement from a worker, and a deeper notification on the owner thread; verified that subsequent replacement of the new intermediate segment is observed. Confirmed the regression fails against the previous implementation (`replacement` remained visible instead of updating to `final`).

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 697/697 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. Local verification only; GitHub-hosted Actions was not checked.

### Binding recovery after transient source getter failures (2026-12-31)

Fixed a recovery hole in `WclBindingExpression.RefreshPath`: when a subscribed source object's property getter threw, the catch path detached every subscription beginning at the refresh segment, including the notification from the object whose getter had failed. Because that observer was the only signal that could report a later recovery, the binding remained on its fallback indefinitely. Refresh now tracks the last successfully observed segment, keeps that observer after a getter failure, and detaches only downstream subscriptions derived from the failed read. A failure before an observer has attached still cleans that incomplete segment. Diagnostics now identify the actual segment being read when the failure occurs rather than always naming the refresh start segment. Added regression coverage for fallback on a throwing intermediate getter, retained root observer, cleanup of old descendants, and successful live recovery after the source replaces the failed path. Confirmed the regression fails against the previous implementation because the source observer count falls to zero.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 698/698 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. Local verification only; GitHub-hosted Actions was not checked.

### Binding dispatcher retry after coalesced notifications (2026-12-31)

Closed a dispatcher ingress race in `WclBindingExpression`: if one worker notification began `Post` and a second notification arrived while that call was blocked, the second event joined the pending slot without making its own scheduling attempt. If the in-flight `Post` then threw, the catch path cleared both notifications and the binding could remain stale until another source change. Each worker notification now advances a pending revision. On `Post` failure the expression retries scheduling when the revision advanced during that attempt; if there was no newer event, it releases the pending slot as before. The first dispatcher exception still propagates to the originating source setter, and the original exception stack is preserved. Added a deterministic blocking-dispatcher regression that reproduces the lost-update race and verifies that the coalesced latest value is eventually applied. Confirmed the test fails against the old implementation (`PendingCount` was 0 rather than 1).

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 699/699 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The targeted dispatcher regressions passed 3/3 after the fix. Local verification only; GitHub-hosted Actions was not checked.

### Dispatcher retry across DynamicResource and ItemsSourceView (2026-12-31)

Extended the pending-revision retry contract to the other Runtime ingress paths. `WclDynamicResourceExpression` could discard a second dictionary/theme invalidation if it arrived while the first `Post` was in flight and that call then threw. `WclItemsSourceView` had the same race for collection and item-property notifications. Both paths now advance a pending revision for every worker notification, retry posting when a newer revision joined during a failed attempt, and release the pending slot when no newer event arrived. Existing generation checks still invalidate queued callbacks after a scope/source replacement or disposal. Added deterministic regressions using a blocking one-shot failing dispatcher and two independent notifying sources; both tests fail against the previous implementation (`PendingCount` 0 instead of 1) and pass with the revision retry.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 701/701 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The three targeted dispatcher retry regressions passed 3/3. Local verification only; GitHub-hosted Actions was not checked.

### TwoWay Binding reentrant write-back cycle guard (2026-12-31)

Found that `WclBindingExpression.OnTargetValueChanged` serialized reentrant platform-origin changes with a queue but drained it without a pass limit. A source setter that continually raised another target-value change could therefore hold the owner thread in an unbounded synchronous loop. Added a 32-pass cap per write-back burst. The expression clears remaining queued values and reports `WCLBND005` (`BindingWriteBackDidNotStabilize`, Error) when the limit is reached. The queue is cleared again after diagnostic delivery because a host diagnostic sink is application code and may itself re-enter the target. Existing one-step reentrant write-back behavior remains serialized and covered. Added a regression whose source setter perpetually queues another value; it terminates after the configured limit, keeps setter call depth at one, preserves the last completed source value, and emits exactly one diagnostic.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 702/702 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The reentrant write-back cycle regression passed and confirms one setter call depth, bounded processing and one `WCLBND005` diagnostic. Local verification only; GitHub-hosted Actions was not checked.

### FocusManager repeated-disposal owner-thread contract (2026-12-31)

Fixed an ownership inconsistency in `WclFocusManager.Dispose()`: it previously returned on `_disposed` before checking the root's owner thread, so a repeated Dispose from a foreign thread silently succeeded. Other Runtime lifecycle objects verify ownership before their idempotent disposed fast path. Reordered the checks so all Dispose calls verify the root owner, while repeated calls from that owner remain no-ops. Added a regression which disposes on the owner thread, attempts a second disposal from a worker, verifies `InvalidOperationException`, then confirms owner-thread idempotence. The new test was first run against the old implementation and failed because no exception was thrown.

Verification: full Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 703/703 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. Local verification only; GitHub-hosted Actions was not checked.

### ItemsSourceView item-subscription refresh re-entry (2026-12-31)

Found that `WclItemsSourceView.SetSnapshot` protected synchronous notifications raised by custom `PropertyChanged.add` accessors, but enabled that protection only after `DetachObservedItems`. A custom `PropertyChanged.remove` accessor could therefore raise the event while the old observer set was still installed; the inline dispatcher recursively refreshed the same source, attached a duplicate handler, and the outer snapshot pass then lost track of one duplicate. Added a regression using an item whose remove accessor raises once. It fails on the previous implementation with two active delegates and proves the leak survives into disposal.

Moved the item-subscription update guard around the complete detach/attach phase. Owner-thread notifications raised synchronously by either custom accessor are now subsumed by the snapshot being rebuilt; worker-origin notifications retain the dispatcher path. Renamed the private flag to `_updatingItemSubscriptions` and documented the lifecycle rule.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 704/704 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The new reentrant-removal regression passed after being reproduced against the old implementation. Local verification only; GitHub-hosted Actions was not checked.

### Binding stale event delegates after rejected removal (2026-12-31)

Found that `SourceSubscription.Dispose()` correctly marked a token disposed before invoking a custom `INotifyPropertyChanged.remove` accessor, but `OnPropertyChanged` did not consult that state. If the accessor threw and retained the delegate, the stale delegate continued to invoke its path callback while the overall binding remained active. After replacing an intermediate object, a notification from the old object therefore caused an unnecessary read of the new path and a duplicate target apply. Added a regression that deliberately rejects removal and checks that stale notifications do not read or apply, while notifications from the replacement continue to work. The test failed before the fix (the new path getter was read again).

`OnPropertyChanged` now checks `_subscriptionDisposed` under `_lifecycleGate` before invoking the callback. Physical removal can still be impossible when user event accessors reject it, but a disposed attachment token is logically inert. Updated Runtime README and plan.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 705/705 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The stale-notification regression failed before the fix (the replacement path was read again) and passes after it; the replacement subscription still delivers live updates. Local verification only; GitHub-hosted Actions was not checked.

### ListView multiple selection (2026-12-31)

Implemented the first backend-neutral multi-selection slice for `WclListView`. `SelectionMode` supports `Single` and `Multiple`; Runtime exposes immutable ordered snapshots through `SelectedIndices`, `SelectedItems`, and `SelectedSourceItems`, while `SelectedIndex` remains the primary selection and the existing TwoWay binding target. Selection change args now include the current set plus added/removed indices. Observable source updates preserve selected reference-type items across insertions and moves and remove only items that leave the source. The Avalonia adapter now synchronizes complete selection in both directions. Literal XAML `SelectionMode` is accepted by the compatibility registry and both Runtime and legacy builders. `None`, `Extended`, selected-collection bindings, grouping, virtualization and full WinUI selection/accessibility semantics remain deferred.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 708/708 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. The WCL implementation was committed and pushed as `43ea9ab` (`feat(controls): add ListView multiple selection`). Local verification only; GitHub-hosted Actions was not checked.

### ListView SelectedItems / SelectedIndices Binding (2026-12-31)

Implemented OneWay and TwoWay XAML Binding for `ListView.SelectedIndices` and `ListView.SelectedItems`. `SelectedItems` now exposes original selected source objects (or the static `WclListViewItemData` entries); `SelectedDisplayItems` preserves access to the display records. Application-origin selection snapshots apply without write-back echo. Platform-origin changes notify both selected-collection targets even when the primary `SelectedIndex` did not change, fixing a missed-update case for multi-selection. TwoWay write-back creates a compatible typed array/list/ObservableCollection snapshot for the public writable source property; supported collection interfaces include the standard generic enumerable/list/read-only-list contracts. Model-to-control updates are driven by source property notifications; mutation of a collection instance in place without `INotifyPropertyChanged` on the property is not observed. Items not present in the current ItemsSource are ignored when applying SelectedItems.

Added end-to-end regressions for TwoWay SelectedIndices with an unchanged primary index and for typed `IReadOnlyList<ListViewPerson>` SelectedItems in both directions. Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 710/710 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. WCL implementation committed and pushed as `ee8d4fb` (`feat(binding): bind ListView selected collections`). Local verification only; GitHub-hosted Actions was not checked.


### ListView no-selection mode (2026-12-31)

Added `WclListViewSelectionMode.None` without changing the existing enum numeric values. Runtime clears selection when entering this mode, reports `SelectedIndex = -1`, and ignores subsequent application-origin and platform-origin selection updates. Switching back to `Single` or `Multiple` starts from an empty selection. The Runtime builder and legacy Avalonia builder both accept `SelectionMode="None"`.

Avalonia's `ListBox.SelectionMode` has no `None` value, so the native WCL ListView remains enabled in native `Single` mode while an adapter-level guard immediately clears selection changes. This preserves the control's focusability and keyboard navigation rather than disabling the entire control. Added Runtime, Runtime/native adapter, and legacy builder regressions.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 713/713 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. WCL implementation committed and pushed as `01e4009` (`feat(listview): support no-selection mode`). Local verification only; GitHub-hosted Actions was not checked.


### ListView Extended selection mode (2026-12-31)

Added `WclListViewSelectionMode.Extended` while preserving the existing numeric values of `Single`, `Multiple` and `None`. Runtime now accepts multi-index snapshots for both `Multiple` and `Extended`, and changing back to `Single` retains the first selected index. Both the Runtime and legacy XAML builders accept `SelectionMode="Extended"`.

The Avalonia adapter maps WinUI-style `Multiple` to `SelectionMode.Multiple | SelectionMode.Toggle`, which toggles items on unmodified activation. It maps `Extended` to `SelectionMode.Multiple`, whose native interaction model provides single-item selection without modifiers, Ctrl toggles and Shift ranges. Runtime/native synchronization now treats both modes as multi-selection. Regression coverage verifies mode flags and range operations, Runtime-to-native snapshots, selection-mode transitions, and direct-builder parsing. This relies on Avalonia's native input/selection handling; this suite does not synthesize physical keyboard or pointer input.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 716/716 and `Wcl.SkiaTests` passed 21/21; WCL and parent `git diff --check` passed. Implementation committed and pushed in WCL as `8fa6bf0` (`feat(listview): support extended selection mode`). Local verification only; GitHub-hosted Actions was not checked.


### ListView grouping and virtualization (2026-12-31)

Added Runtime/legacy `GroupMemberPath` support backed by a native, non-selectable group-header projection. Group keys are resolved from dotted public-property paths and groups retain first-seen key order and source order within each group. The Runtime's `Items`, `SelectedIndex`, `SelectedIndices`, `SelectedItems`, and `SelectedSourceItems` remain flat-source views; native/source index translation keeps selection synchronized across group headings, grouping changes and source insertions. Legacy builder applies static `ListViewItem` source items through the same projection. Added `IsVirtualizing` (default true) selecting Avalonia `VirtualizingStackPanel`, with false using `StackPanel`; confirmed the actual panel realizes only a bounded set of rows inside a finite viewport. Both Runtime and legacy builder support the new properties; compatibility metadata and docs/roadmap updated.

Limitations: grouping currently does not provide sort, collapse/expand, custom group templates or group-level virtualization settings; it is a native visual projection and relies on Avalonia public-property reflection. `GroupMemberPath` errors on missing/inaccessible public property are reported as `ArgumentException` from the projection.

Verification: Release solution build with 0 warnings / 0 errors; `Wcl.Tests` 720/720; `Wcl.SkiaTests` 21/21; WCL and parent `git diff --check` pass. WCL implementation committed and pushed as `4b9b764` (`feat(listview): add grouping and virtualization`). Local verification only; GitHub-hosted Actions was not checked.


### Grouped ListView restricted-builder boundary and documentation (2026-12-31)

Added a trust-boundary regression confirming that `BuildUntrustedRuntimeWindow` ignores a document-supplied `GroupMemberPath`; untrusted XAML therefore cannot install reflective grouping getters. Updated the WCL overview and Runtime README to describe the actual ListView selection/grouping/virtualization scope, GridView rendering status, and the explicit limitation that item-level group-key `PropertyChanged` alone does not regroup until the source snapshot or path is refreshed. Verification after the test addition: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 721/721 and `Wcl.SkiaTests` passed 21/21; WCL diff checks pass. The documentation/test follow-up is committed and pushed as WCL `da22532` (`docs(security): document grouped ListView boundary`). Local verification only; GitHub-hosted Actions was not checked.

### DependencyProperty failed VisualState-source update rollback (2026-12-31)

Added a focused regression for a previously under-specified rollback case: updating an already-active VisualState source can fail in its property-changed callback after another group's overlay has become effective. The test verifies that the failed update restores the first source's exact prior entry and ordering, leaves both overlays active, and reveals the original value again when the newer group is cleared. This complements the existing tests for failed first-time overlay creation, clear rollback, style-source ordering and multi-property VisualState transitions.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 722/722 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL test/plan commit `7bdbd54` (`test(runtime): cover visual-state source rollback`) pushed to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### ItemsSourceView re-entrant projection and subscription lifecycle (2026-12-31)

Found a snapshot-consistency bug where a public `DisplayMemberPath` getter could replace `ItemsSource` while display values were being built. The nested update committed in the middle of the outer projection, leaving `SourceItems` and `DisplayValues` from different sources and emitting transitions out of order. `WclItemsSourceView` now computes display values against a captured path before publishing the new source/display pair, serializes re-entrant snapshot requests after the current pass, uses latest-pending-request semantics, and stops a non-stabilizing chain after 32 passes. Disposal from a display getter cannot publish a stale snapshot after teardown.

The same lifecycle review found that `Dispose()` inside a custom `INotifyPropertyChanged.add` could attempt removal before the event accessor actually stored the handler. Item-observer cleanup is now deferred until the in-flight add returns. `INotifyCollectionChanged.add` is also checked after it returns: if the view was disposed or a nested source replacement won during the accessor, the just-installed stale handler is detached; a rejected subscription still leaves a usable enumerable snapshot. Re-entrant source replacement during collection subscription no longer detaches the replacement source.

Added six regressions: re-entrant display getter replacement and ordered transitions; bounded recursive refresh plus recovery; disposal inside a display getter; disposal inside item `PropertyChanged.add`; disposal inside collection `CollectionChanged.add`; and source replacement inside `CollectionChanged.add` with live update verification on the replacement. All tests passed.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 728/728 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `f236438` (`fix(runtime): serialize reentrant ItemsSource snapshots`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### ItemsSourceView re-entrant source replacement from CollectionChanged.remove (2026-12-31)

Extended the collection-accessor audit to removal. A custom `CollectionChanged.remove` accessor can synchronously assign a new `ItemsSource` while an older outer setter is detaching the previous source. Before the fix, the outer setter resumed after the callback and overwrote the newer source, leaving the replacement collection's handler attached but no longer owned by the view. Added an explicit source-mutation version: a later re-entrant `ItemsSource` or `SetStaticItems` request supersedes the interrupted outer operation, and disposal invalidates any in-flight mutation. Added a regression proving that the callback-installed replacement remains current, the old handler is detached, and replacement notifications continue updating the snapshot.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 729/729 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `8180653` (`fix(runtime): honor reentrant ItemsSource mutations`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### OneTime Binding and DynamicResource disposal after user diagnostics (2026-12-31)

Found two lifecycle gaps where application-controlled diagnostics could re-enter cleanup. `WclBindingExpression.ApplyOneTimeSnapshot()` previously applied its resolved value or fallback after a source getter had called `DisposeBindings()`. It now captures the dispatch generation and checks it after source resolution, property-policy evaluation, each getter and diagnostic delivery; fallback and final apply both require that generation to remain current. Added regressions for disposal from the OneTime source getter and from a diagnostic sink while reporting a throwing OneTime getter.

`WclDynamicResourceExpression.Refresh()` had a related path: on a type mismatch, its diagnostic sink could dispose the expression, after which the pending fallback still ran. `ApplyValue` now checks `_disposed` before invoking the target callback. Added a regression using a resource type mismatch whose diagnostic sink disposes the expression; the fallback is no longer applied.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 732/732 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `3dfb647` (`fix(runtime): stop disposed one-time and resource applies`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### TwoWay Binding disposal during user-defined equality (2026-12-31)

Found a final re-entrancy gap in TwoWay write-back. After resolving and converting the model value, `WriteTargetValueToSource` compared the existing source value with the candidate using `object.Equals`. A model can override `Equals` and run arbitrary application code; if it called `DisposeBindings()`, the old code still invoked the source setter after the Binding had been disposed. The write-back path now captures the comparison result, checks the dispatch generation again, and only then calls the setter. Added a regression with a custom equality implementation that disposes the target's bindings and confirms that the source setter is never entered.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 733/733 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `85cf80b` (`fix(binding): recheck after custom equality`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.


### Binding intermediate-path and conversion callback guards (2026-12-31)

Found two additional re-entrancy gaps in Binding. During a partial refresh triggered by a deeper path segment, resolving the unchanged path prefix could continue invoking getters on an old intermediate object after a getter had synchronously replaced the target DataContext. `GetValueAt` now checks the active refresh generation after source resolution, property-policy evaluation and each getter, so stale traversal stops immediately.

TwoWay collection conversion previously used LINQ materialization without generation checks; an application-controlled enumerator could dispose the binding and still be followed by another enumeration step and a read of the final source property's current value. Collection materialization now checks the write-back generation after `GetEnumerator`, `MoveNext`, and `Current`, and custom `IConvertible` conversion is checked before any subsequent source access. The destination collection shape is validated before enumeration starts. New regressions cover DataContext replacement during intermediate-path traversal, disposal from a custom enumerable during TwoWay conversion, and disposal from a custom `IConvertible.ToType` callback.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 736/736 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation and Runtime documentation committed and pushed as `125edd6` (`fix(binding): guard reentrant path and conversion callbacks`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.


### Generated visual and ControlTemplate lifecycle serialization (2026-12-31)

Found a re-entrancy defect in `WclContentPresenter`: a content-template factory could synchronously replace the owning `WclControl.Template`, then return an obsolete content visual that the outer update installed after the newer ControlTemplate. The abandoned visual could also retain live Binding subscriptions. A second class of failures occurred when a newly attached visual's inherited `DataContextChanged` callback changed another content property while `ReplaceVisualChild` was still running; nested replacement could observe a stale owner pointer or interleave structural updates.

`WclContentPresenter` now drains re-entrant rebuild requests serially with a 32-pass stabilization limit. It publishes the current-child pointer before invoking visual-parent callbacks, discards stale factory results, disposes bindings on abandoned unparented candidates, and disposes the previous subtree only after a replacement commits. Same-instance reuse keeps bindings, and rejected replacements retain the prior child. `WclControl` commits its `TemplateNameScope` with the visual root and performs template-part validation / `OnApplyTemplate` only for the committed current generation. ContentTemplate changes are ignored while a ControlTemplate owns the visual tree.

Regression coverage: re-entrant Content update from a new root's DataContext callback; re-entrant ContentTemplate update from a direct visual root's callback; ControlTemplate replacement inside a ContentTemplate factory, including disposal of the abandoned root's Binding subscription; and failed replacement by an already-parented visual, verifying the DP rolls back and the old visual/namescope remain intact.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 740/740 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `de8c93b` (`fix(runtime): serialize generated visual lifecycle`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.


### XAML ContentTemplate coverage for Border and ScrollViewer (2026-12-31)

Extended the parser and compatibility registry to accept typed `ContentTemplate` DataTemplates on `Border` and `ScrollViewer`, in addition to the previously supported Button / ContentPresenter path. The Avalonia builder uses the existing scoped runtime DataTemplate materializer for both owners, preserving each generated root's content DataContext, inherited outer resource scopes, Binding lifecycle and synchronization through the native Border / ScrollViewer proxies. Border's dedicated property path now also accepts literal or StaticResource `Content`. As before, a direct visual child and ContentTemplate cannot be declared together; unsupported owners such as TextBlock remain rejected.

Regression coverage: parser test verifies the typed DataTemplate and Binding path for both owners; runtime integration test verifies generated WCL visuals, PropertyChanged-driven Binding updates and corresponding updates to native `Border.Child` / `ScrollViewer.Content`.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 742/742 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation committed and pushed as `6574cd2` (`feat(templates): add ContentTemplate for Border and ScrollViewer`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.


### XAML DataTemplate.Resources (2026-12-31)

Extended the typed `WclDataTemplateDefinition` with resource entries and allowed exactly one `DataTemplate.Resources` property element. Template attributes, events and other unsupported property elements remain rejected. The Avalonia builder materializes the template resource dictionary once per template, layers it above inherited outer resource scopes during visual construction, and attaches it as a merged dictionary to each generated root so Runtime `TryFindResource` / DynamicResource lookup can reach it. Element-local dictionaries retain higher precedence. StaticResource values resolve during template construction; DynamicResource expressions observe subsequent template-dictionary mutations. Added parser coverage, duplicate declaration rejection, and an Avalonia integration test covering static lookup, live dynamic updates and local resource precedence.

Verification: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 745/745 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation and Runtime documentation committed and pushed as `3f0393a` (`feat(templates): support DataTemplate resources`) to `logic/listview-gridview-runtime`. Parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.


### XAML DataTemplate selectors (2027-01-01)

Added typed `WclDataTemplateSelectorDefinition` and support for `ContentTemplateSelector` / `ItemTemplateSelector` on the supported content / item owners. The declarative `<DataTemplateSelector>` contains exact-type `<DataTemplate DataType="...">` branches and optionally one untyped fallback. `DataType` must be a non-empty literal CLR `FullName`; matching is ordinal against the exact runtime type name, with no inheritance/interface match and no custom CLR selector activation. Selector branches participate in the existing IR graph cycle/depth/node budget and reuse normal DataTemplate resources, Binding setup and item/content instance lifetime tracking. A direct `ContentTemplate` / `ItemTemplate` cannot coexist with its selector. Null content/items temporarily produce an empty text visual; an unmatched non-null runtime type without fallback raises a source-aware `WclException`.

Regression coverage: parser typed IR and invalid declarations (duplicate types / fallback, missing typed branch, invalid DataType); `ItemsControl.ItemTemplateSelector` selects different branches and its fallback; `ContentPresenter.ContentTemplateSelector` rebuilds correctly as Content changes; null initial content is accepted; unmatched type without fallback throws; direct template and selector conflict is rejected. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 754/754 and `Wcl.SkiaTests` passed 21/21; WCL diff checks passed. WCL implementation and Runtime documentation committed and pushed as `028ab1eaca8a25b274e5d365e6ca4a8171322b5f` (`feat(templates): add DataTemplate selectors`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### Assignable DataTemplate selector matching (2027-01-01)

Extended `ContentTemplateSelector` / `ItemTemplateSelector` matching beyond exact runtime types. Literal ordinal CLR `FullName` keys can match the content item's exact type, any base class, or an implemented interface. When multiple keys match, the unique most-specific assignable type wins; incomparable class/interface matches are rejected with a source-aware ambiguity diagnostic. The fallback is used only when there is no typed match. Matching uses the existing runtime type graph only: WCL does not resolve `DataType` strings with `Type.GetType`, scan or load assemblies, or activate CLR selector classes.

Regression coverage verifies base-class matching, derived-class preference, interface matching, fallback behavior, ambiguous matches and preservation of the previously presented visual after a failed update. The `ItemsControl.ItemTemplateSelector` test also verifies derived-type selection. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 756/756 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and Runtime documentation committed and pushed as `a084c7b613fdee89b7481aeaed689b8aaf91586b` (`feat(templates): match assignable selector types`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### XAML ContentControl template owner (2027-01-01)

Closed the parser/backend mismatch for `ContentControl`. The parser already accepted `ContentControl.ContentTemplate` and `ContentTemplateSelector`, but the compatibility registry had no `ContentControl` descriptor and the Avalonia Runtime builder had no corresponding backend element. Added `WclControlKind.ContentControl`, a dedicated `WclAvaloniaContentControlProxy` backed by Avalonia `ContentControl` and WCL `WclContentControl`, and direct-content support in the legacy native builder. The Runtime path supports one direct visual child or bound/literal `Content`, `ContentTemplate`, and `ContentTemplateSelector`; visual children remain mutually exclusive with the associated Content property or template. The proxy synchronizes generated content, Padding, common FrameworkElement state, focus snapshots and layout invalidation. Template rendering continues to require `BuildRuntimeWindow`.

Regression coverage verifies parser acceptance of both template property elements, initial binding/template materialization, Content replacement through `INotifyPropertyChanged`, and native ContentControl updates for both DataTemplate and selector paths. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 758/758 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. The focused ContentControl tests passed 7/7. WCL implementation and Runtime documentation committed and pushed as `38df54e61cfcee4584dccd6fa363331d51d2e43e` (`feat(templates): add ContentControl template owner`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### XAML ContentControl ControlTemplate owner (2027-01-01)

Extended the XAML `ControlTemplate` owner subset to `ContentControl`. The parser now accepts `ContentControl.Template`, and the compatibility registry validates it as a supported template property element. The Avalonia ContentControl proxy now derives from backend-neutral `WclControl`, reusing the template-root generation, namescope commit, `OnApplyTemplate`, TemplateBinding and cleanup lifecycle already used by Button and CheckBox. The runtime builder materializes the template through `CreateRuntimeControlTemplate` and rejects simultaneous `ContentTemplate` / `ControlTemplate` declarations or a direct visual child alongside a template. Ordinary Content and ContentTemplate behavior remains available when no ControlTemplate is declared.

Regression coverage verifies typed parser IR, initial native ContentControl template projection, live Content and Padding TemplateBinding, rejection of direct visual content alongside ControlTemplate, and rejection of simultaneous ContentTemplate and ControlTemplate. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 762/762 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and Runtime documentation committed and pushed as `89d12fc7ab60929a4525f944dc3988489f443de1` (`feat(templates): add ContentControl ControlTemplate owner`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in this parent commit. Local verification only; GitHub-hosted Actions was not checked.

### XAML ScrollViewer ControlTemplate owner (2027-01-01)

Extended the supported `ControlTemplate` owner subset to `ScrollViewer`. The backend-neutral `WclScrollViewer` now derives from `WclControl`, so it shares the existing template-root generation, namescope, `TemplateBinding`, replacement and cleanup lifecycle. The parser and compatibility registry accept `ScrollViewer.Template`; the Avalonia Runtime builder materializes the template through the common control-template factory and rejects combining `ContentTemplate` with `ControlTemplate`, or either template with a direct visual child. Scrollbar settings and native ScrollViewer synchronization remain unchanged.

Regression coverage verifies typed parser IR, initial native template projection, live Content and Padding TemplateBinding updates, and rejection of simultaneous ContentTemplate and ControlTemplate. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 765/765 and `Wcl.SkiaTests` passed 21/21; 13 ScrollViewer-focused tests passed; `git diff --check` passed. WCL implementation and Runtime documentation committed and pushed as `82b762613667c61fe943b882a18caafc435dd31b` (`feat(templates): add ScrollViewer ControlTemplate owner`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### CheckBox state TemplateBinding (2027-01-01)

Extended the allow-listed `TemplateBinding` source paths with `CheckBox.IsChecked` and `CheckBox.IsThreeState`. These paths are available only when the templated parent is a WCL CheckBox, and update matching CheckBox properties in the generated template visual through the existing state-change subscription and visual-lifetime cleanup. Added a Runtime integration regression that checks initial state and subsequent changes on both the generated WCL child and its native Avalonia control.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 766/766 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and Runtime documentation committed and pushed as `24458debac3f7ea6a42287374c5c82ad78cc1090` (`feat(templates): bind CheckBox state in ControlTemplate`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### ItemsPresenter ControlTemplate support (2027-01-01)

Added the `ItemsPresenter` compatibility type and enabled XAML `ControlTemplate` property elements on `ItemsControl` and `ListView`. The Runtime builder creates a native Avalonia `ItemsPresenter` inside the WCL template visual tree and requires exactly one instance named `PART_ItemsPresenter`. The native adapter registers the part in the Avalonia template namescope and forwards the owning control's `ItemsPanel`; this connects the native collection host to the presenter rather than rendering an inert visual placeholder. ListView synchronization updates the presenter's panel when `IsVirtualizing` changes, preserving the default `VirtualizingStackPanel` and the non-virtualizing `StackPanel` opt-out. Existing item-source projection and selection state remain owned by the Runtime controls. ItemsPresenter is restricted to ItemsControl / ListView runtime ControlTemplates and rejects children, property elements and events in this subset.

Regression coverage verifies ItemsControl item-template rendering and observable collection updates; ListView selection preservation, collection updates, finite-viewport virtualization, and live virtualizing / non-virtualizing panel switching; exactly-one and required-name validation; and rejection of ItemsPresenter outside an ItemsControl / ListView ControlTemplate. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 770/770 and `Wcl.SkiaTests` passed 21/21; WCL `git diff --check` passed. WCL implementation and Runtime documentation committed and pushed as `6171fe4ddf574488d0deb31657e2d017758d80a2` (`feat(templates): add ItemsPresenter ControlTemplate support`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in this parent commit. Local verification only; GitHub-hosted Actions was not checked.

### GridView header with custom ListView ControlTemplate (2027-01-01)

Extracted sticky GridView header construction into `WclListView.CreateGridViewHeader`, which accepts the item ScrollViewer and keeps the header's horizontal offset synchronized. A runtime ListView with both GridView and a user ControlTemplate now keeps the user's template visual root, wraps it below the GridView header, and uses the named `PART_ScrollViewer` as the scroll source. The template validator requires exactly one `ScrollViewer` named `PART_ScrollViewer` for this combination, alongside the existing `PART_ItemsPresenter` requirement. The custom-template path without GridView is unchanged.

Regression coverage verifies the GridView header renders outside the selectable item collection, horizontal scrolling updates the header, and a missing named ScrollViewer is rejected during build. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 771/771 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and docs committed and pushed as `3343e2597320cd597a9b78bd14e91643ce78c2ae` (`feat(listview): preserve GridView header in custom templates`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in this parent commit. Local verification only; GitHub-hosted Actions was not checked.

### GridView scroll synchronization lifetime (2027-01-01)

Hardened `WclListView.CreateGridViewHeader` so replacing a generated GridView header explicitly detaches the previous item ScrollViewer's `PropertyChanged` handler before installing the next subscription. `SetGridViewColumns` also detaches the current synchronization before clearing or rebuilding the template. This prevents old template scroll viewers from retaining header controls and their event closure after a template rebuild. Existing custom-template/GridView scroll synchronization regression tests pass. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 771/771 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and docs committed and pushed as `54f69bf41bbf3832dfc6a859a93be1413eb21ad3` (`fix(listview): detach stale GridView scroll handlers`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in this parent commit. Local verification only; GitHub-hosted Actions was not checked.

### Grouped ListView with custom ControlTemplate (2027-01-01)

Extended `RuntimeListViewGroupsSourceItemsWithoutChangingFlatSelectionIndices` to use a custom ListView ControlTemplate with `PART_ItemsPresenter`. The test now shows the window, realizes the native template, verifies the ItemsPresenter uses the owning ListView's ItemsPanel, and then exercises the grouped source-index mapping, multi-selection, observable insertion and grouping removal assertions. This covers the interaction between grouping and the custom-template presenter rather than testing those features only in isolation. Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 771/771 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL test and documentation changes committed and pushed as `3b7d7a90d868b7eaac1cc0f99850459aff81c965` (`test(listview): cover grouping with custom templates`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in this parent commit. Local verification only; GitHub-hosted Actions was not checked.
### Grouped ListView virtualization in a finite viewport (2027-01-01)

Added a realized custom-ControlTemplate integration regression with 240 source items distributed across three groups. The test verifies that the native projection contains the expected group headers, the custom `PART_ItemsPresenter` uses the ListView's `VirtualizingStackPanel`, and only a bounded visible range is realized inside a finite ScrollViewer. Scrolling advances the realized range without materializing the full grouped sequence. Selecting a source item by its flat Runtime index verifies that native grouped indices (including group headers) map back to the original source index and object.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 772/772 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL test and documentation changes committed and pushed as `68c9b4e3fdc2e41c1e1529e413a70bdb251bebc3` (`test(listview): cover grouped virtualization`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.
### Live regrouping after item property changes (2027-01-01)

Extended the grouped ListView integration regression with mutable `INotifyPropertyChanged` source items. After selecting four items and inserting another source item, the test changes one selected item's `Department` without modifying the collection. It verifies the native group headers and source-index projection are rebuilt in first-seen group order, the item moves to its new group, and Runtime/native selection still refers to the same source objects and flat indices. No runtime change was needed: the existing `WclItemsSourceView` item-notification refresh already propagates the updated snapshot to the native grouped projection. Updated Runtime documentation to describe this behavior and clarify that dotted paths require the root source item to raise `PropertyChanged` when a nested grouping value changes.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 772/772 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL regression and documentation changes committed and pushed as `f65db492e087febb348dbfb6002c32a27ae88bb5` (`test(listview): cover live regrouping`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### Dotted ListView grouping after intermediate-object replacement (2027-01-01)

Added a Runtime/Avalonia integration regression for `GroupMemberPath="Department.Name"`. The test establishes first-seen grouping over nested string values, selects two source objects, then replaces one selected item's intermediate `Department` reference and raises `PropertyChanged(nameof(Department))` on the source item. The grouped native projection is rebuilt with the changed group membership, while Runtime selection, source-object references, flat source indexes and native selection mapping remain correct. No Runtime algorithm change was needed: the existing item notification refresh resolves the full dotted path again. The Runtime README now explicitly states that nested value changes and intermediate-object replacement require a root source-item notification; WCL does not subscribe independently to intermediate objects.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 773/773 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL regression and documentation committed and pushed as `ac9790828e4dc2cb03a39e4b564116c6f3f5a065` (`test(listview): cover dotted grouping refresh`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### Item PropertyChanged observer tokens and stale-handler isolation (2027-01-01)

Changed `WclItemsSourceView` item observers from one shared method-group delegate to per-item subscription tokens. The view tracks the active token for each source object; detachment clears the active map and deactivates each token before invoking application-defined event-remove accessors. Each token validates its own active state and sender before forwarding notifications, so a custom event accessor that refuses removal can leave only an inert stale delegate. Re-adding the same object creates a distinct active token, avoiding duplicate refreshes from an earlier rejected removal. Tokens keep only a weak reference to the view, preventing a stale handler retained by a source item from keeping the view alive. Added regressions for collection removal/re-addition, observable source replacement, static snapshot replacement, and an item whose event-remove accessor always throws. The new tests reproduced the stale-callback defect against the old shared delegate implementation.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 775/775 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation, regression tests and docs committed and pushed as `89c47b6daba542365cf8491a33e33e005703ad22` (`fix(runtime): isolate stale item observers`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.


### Linux-only direction and Wcl.Render rename (2027-01-01)

WCL's product target is Linux desktop only. The WinUI relationship is a deliberately bounded XAML dialect and framework-semantics reference; WCL does not attempt to load WinUI, reproduce Windows composition, or support Windows/macOS as runtime targets. The rendering project was renamed from `Wcl.Avalonia` to `Wcl.Render` (assembly and namespace included), and its entry points are now `WclRenderBuilder` / `WclRenderPresenter`. Avalonia remains an explicit third-party dependency. `Wcl.Controls` and `Wcl.Theme` still depend directly on Avalonia, so the toolkit is not yet isolated to a single project. CI now runs the full solution build and test suites on Ubuntu 24.04; real graphical-session checks remain a separate Linux acceptance task. See `wcl/docs/architecture/linux-desktop-validation.md`.


### Duplicate XAML property-element declarations (2027-01-01)

`WclXamlParser` now rejects a second property-element declaration for the same owner/property pair, while allowing different properties on the same owner. The generic guard does not replace the specialized validation paths for `VisualStateManager.VisualStateGroups` and `DataTemplate.Resources`. The diagnostic identifies the second declaration's source location. Added regressions for duplicate `Grid.RowDefinitions`, `Button.ContentTemplate`, and `Window.Resources`, plus a positive case for distinct Grid row/column definitions.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 779/779 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation, parser tests, README and PLAN committed and pushed as `465458902250588ec2013e409e01df149b9654a9` (`fix(parser): reject duplicate property elements`) to `logic/listview-gridview-runtime`. Local verification only; GitHub-hosted Actions was not checked.

### Runtime audit fixes: ItemsSource, Binding and DynamicResource (2027-01-01)

Closed the nine findings from the January 1 Runtime audit:

- `ComboBox.SelectedIndex` and `ListView.SelectedIndex` now retain a non-negative pending request while the current `ItemsSource` snapshot does not contain that index. The request survives empty and partial observable snapshots and is applied once the item appears. Binding initialization no longer clamps an out-of-range value to `-1`, and the Avalonia proxies keep native selection empty while a request is pending.
- `WclItemsSourceView` reports an oversized snapshot (`WCLITM001`) or an enumeration failure (`WCLITM002`) through `IWclRuntimeDiagnosticSink`, retaining the last known-good snapshot. The Render builder supplies the originating element source location to the view-backed controls.
- Added `WclReflectionPropertyResolver`, which resolves public instance properties from the most-derived declaring type toward base types. Binding path reads/writes and `DisplayMemberPath` use it, so hidden `new` properties no longer cause `AmbiguousMatchException`.
- TwoWay bindings may end in a public write-only property. Initial target state uses `FallbackValue` (or null); platform-origin writes invoke the setter without trying to read the old value.
- Style DynamicResource validation is aligned with the actual `ApplyStyleSetter` implementation. The parser reports an explicit source-aware error for unsupported setters, and the Render builder independently validates programmatically constructed IR before materialization.
- The first audit correction made legacy `BuildWindow` throw for Binding / DynamicResource values. The compatibility follow-up below supersedes that behavior: legacy native `BuildWindow` preserves the old ignore behavior with a `WCLBLD002` Warning, while Runtime paths remain fail-fast. Root `Window` Binding in the Runtime path remains limited to `Title`.
- Removed unreachable duplicate `IsChecked` and `SelectedIndex` cases from `TryQueueDynamicResource`.
- `WclComboBox.SetItems` captures selection before replacing its source, preserves a valid index, and raises a correct old/new selection event when the shorter replacement clears selection.
- Corrected the documented parser nesting limit from 512 to 128, matching `WclXamlParser` and `WclBuildTreeValidator`.

Regression coverage includes both XAML property orders, empty and initially partial observable item sources for ComboBox and ListView, valid/invalid static SetItems selection, hidden properties in Binding and DisplayMemberPath, write-only TwoWay setters, ItemsSource diagnostics with source coordinates, parser and programmatic-IR DynamicResource rejection, explicit Runtime root Window binding failures, and legacy warning behavior.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 796/796 and `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. WCL implementation and documentation committed and pushed as `745ae3a` (`fix(runtime): resolve audited binding and items issues`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this log entry are included in the accompanying parent commit. Local verification only; GitHub-hosted Actions was not checked.

### Legacy BuildWindow compatibility and visual theme baseline (2027-01-01)

Restored backward-compatible behavior for the legacy native `BuildWindow` path. Binding and DynamicResource expressions that the path cannot materialize are still ignored, but now report `WCLBLD002` Warning through the optional `IWclRuntimeDiagnosticSink`, with element/property, binding path or resource key, operation and source location. Diagnostic-sink exceptions are contained. This policy is scoped explicitly to legacy `BuildWindow`; Runtime builder paths continue to reject unsupported targets with source-aware exceptions. README and `wcl/PLAN.md` document the distinction.

Added a single regression that sets `SelectedIndex` before an initially null bound `ItemsSource` on both ComboBox and ListView, then supplies a source and verifies that both pending selections resolve to index 1 and the same source object. Renamed the old `DirectAvaloniaBuilder` test to `DirectRenderBuilder`. Kept the custom event-remove accessor catch behavior as a documented cleanup risk rather than changing teardown semantics.

Continued the first visual-design slice: WCL CheckBox now has a shared-metrics surface around its indicator/content and explicit pointer-over, pressed, focus and disabled styling. Flyout menu entries share WCL item metrics and interaction surfaces; grouped ListView headings and sticky GridView column headings use shared palette, spacing, border and typography tokens. Regression tests cover the CheckBox surface and focus outline, menu-entry metrics, ListView group heading and GridView heading. This is progress within the visual-design phase, not completion of the full visual pass.

Updated `wcl/PLAN.md` with the requested product order: visual design → clipboard → public WCL API → Kotlin/Native `.so` loading and TextBox/CheckBox input/state bridge → animations → Kotlin Designer last. Also recorded cleanup-accessor, SDK-selection and graphical-session release risks.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 800/800; `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. Generated `bin` / `obj` directories were removed. WCL implementation commit `41a4e527100b4b285976aa98c54fab294ccc3c50` (`fix(runtime): preserve legacy builder compatibility and continue theme`) was pushed to `logic/listview-gridview-runtime`. A real Linux graphical-session smoke test and GitHub-hosted Actions were not checked; graphical verification remains an explicit release gate.

### Live WCL palette switching and Theme Gallery (2027-01-01)

Made `WclTheme.Apply` idempotent per Avalonia `Application`: it creates one WCL-owned `Styles` group and retains it. Semantic colors are stored in stable mutable brushes; repeated Light/Dark applications update the brush colors in place, so existing controls and template-bound surfaces consume the new palette without rebuilding the visual tree or accumulating duplicate style entries. The palette now includes a distinct focus ring for the primary Button. ComboBox and ListView selection use the same translucent WCL selection token and readable foreground; menu selected/focused states and sticky GridView header foreground are explicitly themed. Invalid theme variants are validated before mutating `Application`.

Added `wcl/Wcl.PreviewHost/Samples/ThemeGallery.xaml`, with Button, CheckBox, ComboBox, single/multiline TextBox, ListView and Flyout examples. Added parser/Runtime integration coverage for the sample and regressions verifying Light → Dark → Light updates against existing Button, CheckBox, TextBox and ListView controls; style count remains stable. Additional checks cover selection/focus, GridView header foreground and invalid theme application without partial mutation. Preview commands are documented in `wcl/README.md` and `wcl/PLAN.md`.

The active visual-design work remains unfinished: an initial TextBlock typography baseline is now implemented, while the full spacing/geometry audit, scrollbar gutter, consistent horizontal content insets, system accent integration and the final graphical acceptance pass still need attention. Clipboard, public API, Kotlin/Native `.so` hosting and animation work remain deferred in the planned order; Kotlin Designer remains last.

Verification on 2027-01-01: Release solution build completed with 0 warnings / 0 errors; `Wcl.Tests` passed 803/803; `Wcl.SkiaTests` passed 21/21; `git diff --check` passed. Generated `bin` / `obj` directories were removed. WCL implementation commit `d1dfc254273539f03822b5ca00bfe493b8d74477` (`feat(theme): support live palette switching and add gallery`) was pushed to `logic/listview-gridview-runtime`. A real Linux graphical screenshot/interaction pass and GitHub-hosted Actions were not checked.


### TextBlock typography baseline (2027-01-01)

Added backend-neutral `WclTextBlock.FontSize` (default 14, finite range 1–512) and `FontWeight` (`Normal`, `Medium`, `SemiBold`, `Bold`). Both invalidate measure and synchronize to Avalonia TextBlock. The XAML compatibility allow-list, Runtime literals, OneWay/OneTime Binding, typed StaticResource (`x:Double` / `x:String`), live DynamicResource, implicit/explicit Style setters and the legacy direct Avalonia builder accept this bounded subset. FontSize bindings preserve the default during the builder's initial pre-DataContext binding pass, then update when DataContext arrives. Invalid sizes and undefined weights fail with source-aware diagnostics. ThemeGallery now has a semi-bold title and section headings, with its integration test asserting native font values. FontFamily, font stretch, decorations, line-height and inline runs remain unsupported.

Recorded the next visual backlog from desktop review in `wcl/PLAN.md`: reserve a separate vertical scrollbar gutter, apply consistent horizontal content insets, and investigate GTK/GNOME/Cinnamon system accent sources with a deterministic fallback. Wallpaper-derived accent is optional only if a reliable supported interface is available; Mica-like surfaces are not treated as a cross-desktop guarantee.

Verification on 2027-01-01: focused typography tests 11/11; `Wcl.Tests` 814/814; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. WCL implementation commit `1f68ebb5cfeabef45629628199d900cc86cd9fd3` (`feat(runtime): add bounded TextBlock typography`) was pushed to `logic/listview-gridview-runtime`. A real Linux desktop screenshot/interaction pass and GitHub-hosted Actions were not checked.

### Initial scrollbar gutter and content insets (2027-01-01)

Added shared WCL geometry tokens for the first scrollbar/content-spacing pass: `ScrollViewerPadding = 12,10,28,10` reserves a wider right-side content inset, and `ListViewPadding = 4` provides a small outer inset around list content. The WCL theme applies these to native Avalonia ScrollViewer/ListView controls; ThemeGallery and the dedicated ScrollViewer sample show the intended spacing. README and `wcl/PLAN.md` explicitly describe this as an initial content-inset baseline, not proof that all desktop overlay/non-overlay scrollbar templates provide a physically separate gutter. Real desktop verification and the broader page/control spacing audit remain open.

Verification on 2027-01-01: `Wcl.Tests` 814/814; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Generated `bin` / `obj` directories were removed. WCL implementation commit `71ebf9fbda55cd9883aeb1d9dcae30beef65e8b8` (`feat(theme): add scrollbar and list content insets`) was pushed to `logic/listview-gridview-runtime`.

### XDG Desktop Portal system accent integration (2027-01-01)

Added the Linux `WclSystemAccentColorProvider` using the user's session D-Bus connection and the read-only `org.freedesktop.portal.Settings` interface. It reads `org.freedesktop.appearance/accent-color` as a normalized sRGB triple and watches `SettingChanged`; missing session buses, unavailable portals, missing keys and malformed values fall back to the built-in WCL light/dark accent. Connection and initial read have a bounded 2-second timeout, caller cancellation is preserved, and disposal removes the signal subscription and closes the connection.

`WclTheme.SetAccentColor` updates the stable accent, hover, pressed, selection, focus-ring and accent-foreground brushes on Avalonia's UI thread. Existing controls therefore update without reconstructing the visual tree or duplicating styles. The selected black/white Button foreground and CheckBox mark are chosen using relative luminance. Re-applying Light/Dark preserves the system accent. PreviewHost connects asynchronously, posts portal changes to the UI dispatcher and disposes its provider at exit. The XApp portal backend can source GTK theme `accent_color` on Cinnamon/MATE/Xfce when defined; no GTK CSS parsing, wallpaper sampling or Mica-like cross-desktop guarantee is included.

Verification on 2027-01-01: focused system-accent tests 11/11; `Wcl.Tests` 825/825; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. The D-Bus provider was manually connected to the active user session portal in a TTY session and read `#FF0C75DE`; this is not graphical validation. GitHub-hosted Actions and real GNOME/Cinnamon desktop appearance were not checked.

### Button, CheckBox and input-field spacing polish (2027-01-01)

Increased WCL primary Button baseline geometry from 64×32 to 80×36 and padding from 12×6 to 16×8. The WCL Button style now sets horizontal and vertical content alignment to Center while preserving the existing ContentPresenter template binding, so a caller can still override alignment locally. The CheckBox Path mark now uses a centered 14×14 layout box with uniform geometry scaling and no extra margin, inside its 18×18 indicator.

Fixed the inner input insets rather than relying solely on outer control Padding. Avalonia Fluent's ComboBox selected-value display is a separate `ContentControl` named `ContentPresenter`; WCL now applies the 10×6 input padding directly to it and keeps its display left/center aligned. The native TextBox template's `ScrollViewer` named `PART_ScrollViewer` also receives the shared 10×6 input inset, so the editable content, caret and selection area no longer sit flush with the border. Native Fluent popup and text-editing templates remain intact.

Headless regression tests now add a real FluentTheme for ComboBox and TextBox template checks. Added assertions for button geometry/alignment, CheckBox mark centering, the selected-value ContentPresenter padding and the TextBox inner ScrollViewer padding. Verification on 2027-01-01: `Wcl.Tests` 825/825; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. This remains headless template validation, not a real desktop screenshot/interaction pass. GitHub-hosted Actions were not checked.


### Responsive ThemeGallery, ScrollViewer extent and Segoe UI Variable (2027-01-01)

Raised the shared TextBox/ComboBox inner content inset to 12×8 and applied it to the actual Fluent template parts (`PART_ScrollViewer` and the selected-value `ContentPresenter`). Reduced the CheckBox mark to 12×12 with a 1.75 px stroke, centered in its existing 18×18 indicator. The primary Button remains 80×36 with 16×8 padding and centered content.

Added the theme typography preference `Segoe UI Variable, Segoe UI, sans-serif`, publishing the chosen family as `Wcl.FontFamily` and a 14 px Regular TextBlock baseline as `Wcl.BodyFontSize`. XAML-local font size/weight settings continue to override the theme baseline. No font files are bundled; Linux systems without Segoe UI fonts use their available fallback.

Reworked ThemeGallery for a 360 px minimum width. Its ComboBox, TextBoxes and ListView stretch with the viewport instead of using fixed field widths; horizontal scrolling is disabled and vertical scrolling remains available. A regression resizes the gallery 360→720 px, verifies no horizontal extent overflow, scrolls to its bottom Flyout trigger and checks that the trigger becomes reachable.

The regression exposed a general measurement bug: the Window client-size substitution in `WclRenderPresenter.MeasureOverride` was also applied to presenters nested inside ScrollViewer, truncating the content extent while lower controls were arranged far outside the viewport. The fallback is now scoped to the Window's actual content root, so nested scroll content preserves the infinite axis and reports its full height. `WclAvaloniaScrollViewerProxy` measures the WCL content before its native ScrollViewer host.

Verification on 2027-01-01: `Wcl.Tests` 826/826; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Verification is local and headless; no real desktop screenshot/interaction pass or GitHub-hosted Actions run is claimed. WCL source changes are committed alongside this log and the parent submodule pointer.


### Accent-framed Flyout and improved WCL body typography (2027-01-01)

Added `WclMetrics.OverlayCornerRadius = 8` as a separate token from the standard 4 px control radius. The Runtime builder assigns `wcl-flyout-presenter` to the Avalonia `FlyoutPresenter` created for each WCL `Button.Flyout`. WCL styles that presenter with the live system accent as its 1 px border, the current WCL surface and foreground, a 4 px inner inset, and the 8 px overlay radius. Menu entry backgrounds, padding and interaction states remain independent from the popup frame.

Expanded the preferred font chain to `Segoe UI Variable, Segoe UI, Noto Sans, sans-serif`. TextBlock and the specific WCL TemplatedControl styles now use a 14 px Regular baseline; explicit page/section titles remain unchanged. ListView group headings and GridView column headings were increased from 12 to 14 px Semibold. On the active Linux host, Segoe names resolve to the installed Noto Sans fallback; no fonts are bundled.

Added tests for the overlay geometry resource, FlyoutPresenter accent border/background/radius/inset and body font, plus an integration assertion that the Runtime builder applies the presenter class to the actual ThemeGallery Flyout.

Verification on 2027-01-01: focused theme tests 26/26; `Wcl.Tests` 827/827; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Verification is local and headless; no live graphical popup screenshot or GitHub-hosted Actions run is claimed.


### Cross-platform font-family fallback chain (2027-01-01)

Expanded the single shared font family sequence to `Segoe UI Variable, Segoe UI, Source Sans 3, Open Sans, Noto Sans, Inter, IBM Plex Sans, sans-serif`. The same resource is consumed by TextBlock, WCL templated controls, input controls, list/combo items, menu entries and FlyoutPresenter, avoiding different typefaces across the visual system. Source Sans 3 and Open Sans are the first non-Segoe UI candidates; Noto Sans remains the neutral established fallback, with Inter and IBM Plex Sans after it.

The application only names system-installed fonts; it does not bundle them or install system packages. Linux Mint/Ubuntu packages available in the development host's configured apt sources: `fonts-adobe-sourcesans3`, `fonts-open-sans`, `fonts-inter`, `fonts-ibm-plex`. Added exact `FontFamily.FamilyNames` sequence assertions for Button and FlyoutPresenter. Avalonia's comma-separated family list is the supported unavailable-family fallback mechanism; per-codepoint missing-glyph fallback is a separate concern. Verification: focused theme tests 26/26; `Wcl.Tests` 827/827; `Wcl.SkiaTests` 21/21; Release build 0 warnings / 0 errors; `git diff --check` passed. No font packages were installed on the host as part of this code change.

### ThemeGallery font selector and Pixelify Sans on Linux Mint (2027-01-01)

Added a live Typography selector to ThemeGallery for WCL's automatic fallback and the available Segoe UI / open-source candidates, including Pixelify Sans. The selector changes the font for the full gallery and can restore automatic fallback. `WclTheme.SetFontFamily(Application, FontFamily?)` updates an application-level shared resource and adds/removes a bounded set of runtime override styles so existing and future controls receive the selected typeface. Repeated selections replace prior override styles; they do not accumulate. The API validates its UI-thread and theme-initialization requirements.

PreviewHost wires the selector only when `--allow-document-events` is explicitly supplied. It maps selected labels through a fixed allow-list, rather than relying on item indices, and removes its event handler when the window closes. The untrusted XAML mode remains unchanged. Updated WCL README with the launch command and per-user Linux Mint install commands using the official Google Fonts Pixelify Sans TTF and its OFL license. Pixelify Sans metadata confirms variable weights 400–700 plus Cyrillic and Latin coverage. No font binary is bundled or installed by WCL.

Verification on 2027-01-01: `Wcl.Tests` 829/829; `Wcl.SkiaTests` 21/21; Release build 0 warnings / 0 errors; `git diff --check` passed. This is local/headless validation only; no live graphical desktop review or GitHub-hosted Actions check was performed.


### Windows app design-guideline pass: Flyout elevation and semantic typography (2027-01-01)

Continued the visual reconstruction against the Microsoft Windows app design foundations. The new gap audit in `wcl/PLAN.md` records that WCL still lacks general responsive breakpoints/reflow, full high-contrast and text-scaling support, accessibility acceptance, portable materials, NavigationView/TabView/BreadcrumbBar, a unified icon system, and motion/reduce-motion foundations. These remain explicit work items rather than being hidden by control styling.

Added the first Flyout elevation layer. The Avalonia Fluent `FlyoutPresenter` template root (`Border` named `LayoutRoot`) receives one WCL `BoxShadow`, published along with a level-32 semantic token. The accent contour and 8 px radius remain on the popup surface, not on each menu item. Since Avalonia does not provide Windows ThemeShadow's compositor Z-depth, the drop shadow is documented as an approximation; Tooltip, Card and ComboBox-native popup elevations still need their own review.

Closed the typography foundation gap with a backend-neutral `WclTextBlock.LineHeight` dependency property (NaN means natural font metrics; explicit values are finite and bounded to 1–1024). It is projected to Avalonia TextBlock and supported through Runtime literals, Binding, typed `x:Double` StaticResource, DynamicResource, Style setters and the legacy direct Avalonia builder. Added the Windows-inspired semantic type ramp: Caption 12/16, Text 14/20, Text Strong 14/20, Body Large 18/24, Body Large Strong 18/24, Subtitle 20/28, Title 28/36, Title Large 40/52 and Display 68/92. `WclTypography.TypeRamp` provides immutable metadata; `WclTheme.RuntimeResources` provides corresponding typed resource values to trusted XAML builders. The PreviewHost trusted gallery receives this one explicit public theme dictionary; its untrusted path remains without application resources. ThemeGallery headings and specimens now consume semantic StaticResource values rather than isolated numeric typography values.

Verification on 2027-01-01: `Wcl.Tests` 839/839; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. The responsive-layout sample copy was shortened slightly because the new 20 px body line-height correctly made its former long Auto row taller than the 360 px sample viewport; the revised example still wraps and leaves a positive Star-sized region. WCL implementation and tests were committed and pushed as `c18561b` (`feat(theme): add semantic typography and flyout elevation`) to `logic/listview-gridview-runtime`. Parent submodule pointer and this work-log entry are included in the accompanying parent commit. Validation is local/headless only; no real desktop screenshot/interaction pass or GitHub-hosted Actions run is claimed.


### Window-root AdaptiveTrigger and responsive ThemeGallery gutters (2027-01-01)

Extended the existing WCL VisualStateManager rather than introducing a parallel breakpoint engine. The IR now stores optional `WclAdaptiveTriggerDefinition` metadata per visual state. The parser accepts exactly one `<AdaptiveTrigger>` within `VisualState.StateTriggers`, with finite `MinWindowWidth` / `MinWindowHeight` values from 0 to 32768 epx. Each adaptive group requires one 0/0 baseline and unique threshold pairs; malformed values and ambiguous duplicate trigger pairs fail with source-aware errors.

Added the backend-neutral `WclAdaptiveTrigger` Runtime model and adaptive-state selection on the existing `WclVisualStateGroup`. The highest matching minimum width wins, with minimum height as a tie-breaker. The group transition still uses the existing transactional typed Setter and dependency-property overlay pipeline. Runtime also exposes `UpdateAdaptiveStates(root,width,height)` and a root-based `GoToState` overload for page roots.

The Avalonia `BuildRuntimeWindow` path now materializes visual-state groups on the Window content root as well as existing ControlTemplate roots. The legacy direct `BuildWindow` path remains unchanged and does not evaluate adaptive triggers. It listens to `Window.SizeChanged`, evaluates the actual `Window.ClientSize`, and disposes that subscription together with the root Runtime tree. For now, AdaptiveTrigger is accepted only on the Window content root. A pre-build IR traversal rejects it on nested page elements and inside ControlTemplate/DataTemplate roots (including template resources) with a source-aware error instead of silently ignoring it. These scopes do not yet resolve their owning Window-size context. The boundary is documented in README and the plan.

ThemeGallery now wraps its ScrollViewer in a page-level Grid with an AdaptiveTrigger group. Below 641 epx it uses 12 epx side gutters (`Padding=12,10,28,10` to preserve the right scrollbar inset); at 641 epx and above it uses 24 epx side gutters (`24,10,40,10`). The layout remains fluid, with input/list controls stretching to their available width. Regression tests verify initial state and exact padding, resize transitions 360 → 720 → 500 epx, and preserve the existing no-horizontal-overflow, scroll-to-end and Flyout-trigger reachability checks. Additional tests cover parsing/validation, two-dimensional minimum thresholds, selecting the highest breakpoint, ordinary page-root state setters, and explicit rejection of AdaptiveTrigger on nested page elements, ControlTemplate and DataTemplate roots.

The next responsive phase is now to apply the newly available reflow contract to a real page layout and add the Microsoft Large class (1008 epx and above). The current implementation still evaluates AdaptiveTrigger only against the Window content root; nested responsive scopes and template-local window-size contexts remain deferred.

Verification on 2027-01-01: `Wcl.Tests` 851/851; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. WCL implementation and tests were committed and pushed as `21d1800` (`feat(layout): add window adaptive visual states`) to `logic/listview-gridview-runtime`. The parent submodule pointer and this work-log entry are included in the accompanying parent commit. This is local/headless Avalonia window-size/layout validation; it is not a real Cinnamon/GNOME DPI or screenshot acceptance run, and GitHub-hosted Actions were not checked.

### Adaptive Grid VisualState reflow setters (2027-01-01)

Extended the page-root VisualState Setter subset to support the existing Grid attached placement properties using the standard dependency-property overlay pipeline: `Element.Grid.Row`, `Element.Grid.Column`, `Element.Grid.RowSpan` and `Element.Grid.ColumnSpan`. The parser only accepts these explicit attached-property target shapes, and the builder validates row/column indices as non-negative integers and spans as positive integers. Switching states restores the previous local placement values as part of the existing transactional setter transition.

Added typed `WclGrid.RowDefinitions` and `WclGrid.ColumnDefinitions` properties backed by immutable `WclGridTrackLayout` / `WclGridTrackDefinition` snapshots. A named Grid can replace an axis with comma-separated `Auto`, pixel, `*` or weighted-Star tracks (for example `Auto,*,2*`); `None` clears the explicit definitions and selects the existing implicit single track. Collection replacement is atomic. The original declarative tracks, including Min/Max constraints, are captured as local values and restored when the visual-state overlay is removed. Direct collection mutations made outside an active state refresh that retained snapshot without replacing the caller's existing definition objects; mutations performed while a layout overlay is active remain temporary. Alternate XAML state track strings currently specify lengths only, not Min/Max constraints.

Added `Wcl.PreviewHost/Samples/ResponsiveReflow.xaml`, an independently previewable page that moves two sections between stacked rows and adjacent columns at 641 epx without rebuilding its visual tree. The existing ThemeGallery was intentionally left unchanged because its current gutter behavior already looks acceptable. Regression coverage opens the sample in an Avalonia headless Window, resizes it through both states, verifies attached placement/spans, restores original Min/Max tracks, verifies direct collection mutation snapshots, and checks malformed setter values and target forms.

Verification on 2027-01-01: `Wcl.Tests` passed 861/861; `Wcl.SkiaTests` passed 21/21; Release solution build completed with 0 warnings / 0 errors; `git diff --check` passed. This is local headless validation only: no real Cinnamon/GNOME screenshot or DPI acceptance pass and no GitHub-hosted Actions run are claimed. The Microsoft Large breakpoint at 1008 epx, applying reflow to the production ThemeGallery, and nested responsive scopes remain outstanding.

### Large adaptive width class (2027-01-01)

Completed the 1008 epx Large breakpoint in the page-root adaptive layout. `ResponsiveReflow.xaml` now demonstrates three actual layouts: Compact stacks three sections in one column; Medium places two sections side by side and spans the third across both columns; Large gives each section its own column. The headless Window regression resizes through 500, 900 and 1100 epx and back, checking track counts, attached placement, spans and layout slots.

ThemeGallery now has a third `Spacious` state at 1008 epx. Its left gutter is 32 epx and its right padding is 48 epx (including the existing scrollbar reserve); Medium remains 24/40 and Compact 12/28. Regression resizes 360 → 720 → 1100 → 720 → 500 epx and checks state and exact padding. The gallery's content layout itself remains unchanged at Large.

Verification: `Wcl.Tests` 861/861; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless; no real desktop DPI/screenshot acceptance run is claimed. WCL implementation and tests were committed and pushed as `021f7bb` (`feat(layout): add large adaptive breakpoint layouts`).


### Stable Runtime arranged-size notifications (2027-01-01)

Added `FrameworkElement.ArrangedSizeChanged` and `WclArrangedSizeChangedEventArgs` to the backend-neutral layout contract. The event reports old/new `ArrangedRect` dimensions only after a stable Arrange pass and after the element leaves its arrange phase. Position-only changes are ignored; a collapsed element reports zero size. Event access and delivery preserve the Runtime's UI-thread affinity. A handler can invalidate measure/arrange so a responsive state can be applied on the next pass.

The implementation tracks the last stable arranged size rather than the last attempted pass. This matters when an `ArrangeOverride` or child invalidates layout after provisional geometry was computed: the next stable pass still reports the transition correctly. Added regressions for initial size, resizing, position-only changes, collapse, invalidated-pass suppression/recovery, and callback-driven invalidation.

Verification on 2027-01-01: focused `RuntimeVisualTreeTests` 42/42; full `Wcl.Tests` 865/865; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. This is a Runtime lifecycle foundation only. Nested AdaptiveTrigger registration, per-container threshold evaluation, template/data-template instance mapping and cleanup are still deferred. No real desktop screenshot/interaction pass or GitHub-hosted Actions run is claimed.


### Container-scoped adaptive VisualState groups (2027-01-01)

Extended the existing adaptive layout engine with a second, explicit geometry scope rather than changing the meaning of the existing Window breakpoints. `AdaptiveTrigger MinWindowWidth` / `MinWindowHeight` continue to use the Window client size and remain valid only on the Window content root. `AdaptiveTrigger MinWidth` / `MinHeight` now use the owning visual-state root's stable arranged size. Window and container triggers cannot be mixed inside one group or in the same trigger declaration. Both forms retain finite 0–32768 epx bounds, unique threshold combinations and one zero/zero baseline per group.

Added the Runtime `WclAdaptiveTriggerScope` enum, separate `UpdateAdaptiveStates` and `UpdateContainerAdaptiveStates` paths, threshold aliases and `WclAdaptiveTrigger.ForContainer(...)` helper. The Avalonia builder now materializes visual-state groups on each WCL element that owns them, not only on the Window/ControlTemplate roots. Container scopes listen to `FrameworkElement.ArrangedSizeChanged` only after stable Arrange passes and release their subscription through the owning Runtime/template lifetime. Window updates ignore container groups and vice versa. The legacy direct `BuildWindow` path remains unchanged; it does not build the Runtime state scopes.

Validated nested page containers, ControlTemplate roots, ContentTemplate/DataTemplate roots, and multiple independent DataTemplate item instances produced by ItemsControl, ListView and ComboBox. Item-template retirement and Window-close paths release handlers. Added `Samples/ContainerAdaptiveLayout.xaml`: a fixed-width navigation rail with a content workspace that stacks/columns its cards according to the workspace's own width, independent of the Window breakpoint. README/PreviewHost docs explain both trigger syntaxes and preview command.

Verification on 2027-01-01: parser tests 24/24; full `Wcl.Tests` 872/872; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless. No live Cinnamon/GNOME screenshot/DPI acceptance or GitHub-hosted Actions run is claimed. Remaining risk: a trigger's own setters can alter an auto-sized trigger root's width and feed back into its next threshold evaluation; this feedback/oscillation case needs a dedicated policy/test before broad use. Physical DPI and desktop resize acceptance remain outstanding.

### Parent-slot adaptive sizing and checkbox outline inset (2027-01-01)

Refined the container adaptive breakpoint geometry after reviewing setter feedback. `AdaptiveTrigger MinWidth` / `MinHeight` now evaluate against the visual root's parent-assigned `LayoutSlot`, rather than the root's final `ArrangedRect`. Added `FrameworkElement.LayoutSlotSizeChanged`, a UI-thread-affine notification emitted only after a stable Arrange pass and only when the slot width/height changes. It is independent of the element's own Margin, alignment, Width and Height; the existing `ArrangedSizeChanged` keeps its previous effective-bounds semantics. A Runtime regression checks parent-slot changes, explicit root Width changes, Margin and position-only movement. An integration regression sets its own root Width to 200 epx in the Expanded state while the host slot stays 300 epx, then narrows the host to 220 epx and verifies the state returns to Compact without oscillating.

This removes direct feedback from the trigger root's own geometry setters. A parent whose auto-size itself depends on descendant desired sizes can still create an indirect feedback path, so arbitrary parent-layout cycle detection is not claimed and remains in `wcl/PLAN.md`.

Added a 4 epx horizontal outer inset around CheckBox interaction/focus outlines. The native WCL theme exposes it through `WclMetrics.CheckBoxMargin` and `Wcl.CheckBoxMargin`; the Runtime proxy applies the same default as WCL `Margin` because its native adapter intentionally clears native Margin to avoid applying layout insets twice. Existing inner `CheckBox.Padding` remains 8 epx horizontally and 4 epx vertically. Explicit XAML Margin overrides the default. The `WclMetrics` positional constructor signature is preserved by adding the new value as an init property.

Verification: full `Wcl.Tests` 875/875; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless; no real desktop screenshot/physical-DPI acceptance or GitHub-hosted Actions run is claimed. WCL implementation and tests were committed and pushed as `afd0444` (`fix(theme): inset checkbox outline and stabilize adaptive scopes`).

### Semantic type-ramp consumption in native control styles (2027-01-01)

Replaced repeated body typography literals in WCL native styles with the immutable `WclTypography.TypeRamp["Text"]` role. This now supplies the default font size and semantic weight for the global `TemplatedControl` and `TextBlock` styles and the Button, CheckBox, ComboBox, ComboBoxItem, MenuItem, ListView/ListViewItem, ScrollViewer and TextBox styles. The default TextBlock also consumes the role's 20 epx line height. List-group labels and GridView column headers use `TextStrong`, including its size, line height and semantic weight. A single mapping converts backend-neutral `WclFontWeight` to Avalonia `FontWeight`; existing body and strong typography visuals remain 14/20 and 14/20 semibold. The menu glyph's 16 epx size remains an icon metric, not a text-ramp role.

ThemeGallery integration coverage verifies the default body text and all five baseline control families use the shared Text role. The native TextBox editing pipeline has not been replaced; defining its line-height behavior and adding user font-size/text scaling acceptance remain outstanding in `wcl/PLAN.md`.

Verification: `Wcl.Tests` 875/875; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless; no real desktop screenshot or physical-DPI acceptance run is claimed. WCL implementation and tests were committed and pushed as `b232e37` (`refactor(theme): consume semantic typography roles in control styles`).

### Application text scaling and Runtime TextBlock style inheritance (2027-01-01)

Added bounded application text scaling from 100% to 200%. `WclTypography.GetScaledTypeRamp` produces a read-only scaled ramp with FontSize and LineHeight multiplied together. `WclTheme.SetTextScale(Application, factor)` updates existing and future native WCL controls and semantic application resources; it replaces a fixed set of selector overrides instead of accumulating styles, and returning to 100% removes the overrides. Body and TextStrong weights remain semantic. Explicit local XAML font values and icon-size metrics are not scaled. `WclTheme.CreateRuntimeResources(factor)` creates matching semantic resource tokens for trusted Runtime XAML, while the static `RuntimeResources` dictionary remains the 100% baseline. This is an application setting; no OS accessibility preference or DPI detector is connected yet.

A Runtime integration issue was found and fixed: the Avalonia presenter previously projected WCL TextBlock metadata defaults as local native FontSize/FontWeight values, masking the live WCL theme styles. Added `DependencyObject.HasValueSource` to distinguish metadata defaults from local, style and visual-state assignments. With WCL theme resources present, the presenter now leaves implicit TextBlock typography to application styles; explicit Runtime/XAML/style values are still projected as values. Without a WCL theme, it retains the legacy 14 epx fallback. ThemeGallery integration now verifies that implicit Runtime body copy scales from 14/20 to 21/30 and back, while explicit title resources remain unchanged. Trusted Runtime XAML using semantic resource setters should be built with `CreateRuntimeResources(factor)` to match the chosen scale.

The native TextBox editing template remains Avalonia-owned: TextBox FontSize scales and its measured height grows, but WCL does not inject a separate line-height into the text editor. API and dependency-property tests cover scaling bounds, local/style/visual-state value-source semantics, future controls, reset without style accumulation, explicit overrides and scaled Runtime resource dictionaries.

Verification: `Wcl.Tests` 881/881; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless; no real desktop screenshot, physical-DPI acceptance, or OS accessibility preference integration is claimed. WCL implementation and tests were committed and pushed as `97caae1` (`feat(theme): add runtime text scaling`).

### Maximum text-scale ThemeGallery acceptance (2027-01-01)

Added a headless 200% text-scale acceptance test for the trusted ThemeGallery sample, built with matching `WclTheme.CreateRuntimeResources(2.0)`. At a 360 epx Window width, body copy measures 28/40, the title 56/72, the title wraps to at least two lines, vertical scrolling remains available, and the disabled horizontal scrollbar has no horizontal extent overflow. The ThemeGallery title now explicitly sets `TextWrapping=Wrap` to avoid clipping at the maximum supported scale. This supplements the app-level text scaling implementation from `97caae1`; the new test/sample refinement was committed and pushed as `e4b0c37` (`test(theme): verify gallery layout at 200 percent text scale`). Verification: Wcl.Tests 882/882, Skia21/21, Release build 0 warnings / 0 errors; these remain headless layout checks, not pixel or physical-DPI acceptance.

### TextBox semantic line-height contract (2027-01-01)

Confirmed in the pinned Avalonia 12.2.2 reference API that `TextBox.LineHeight` is exposed and backed by the native `TextPresenter.LineHeight`. Added the WCL body `Text` role line-height (20 epx) to the native TextBox style and the matching override in `WclTheme.SetTextScale`; the Fluent editing template and its ScrollViewer/TextPresenter parts remain unchanged. Theme regressions verify the TextBox receives 20 epx at 100%, 30 at 150%, 25 at 125%, 40 at 200%, and restores 20 at 100%. A local explicit `LineHeight=44` remains 44 at all scales. The maximum-scale ThemeGallery acceptance verifies the Runtime-created TextBox also receives 28/40 at 200%. This closes the TextBox-specific typography contract without replacing the editor. Verification: `Wcl.Tests` 882/882; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. WCL implementation and tests were committed and pushed as `6e7021d` (`feat(theme): scale native textbox line height`).

### Palette contrast, focus-visible states and CheckBox surface inset (2027-01-01)

Completed the first WCL Light/Dark contrast sweep. Neutral border colors now meet the 3:1 control-boundary threshold against baseline, hover and pressed surfaces (`#707070` Light, `#909090` Dark). Accent hover/pressed foreground brushes and selected-item foreground are calculated against their actual backgrounds, including compositing translucent selection over the current surface. Primary Button pointer-over/pressed states now change text and background together. Repeated custom system-accent changes update the same brushes in place. Added headless WCAG contrast tests for both palettes, custom black/white accents, selected item text and real Button hover/pressed input.

Changed WCL control focus visuals to use `:focus-visible` rather than generic `:focus`, and disabled Avalonia's duplicate default focus adorners for the styled controls. The Button test verifies keyboard Tab focus shows the WCL ring while pointer focus does not. Tests that assert keyboard focus now request `NavigationMethod.Tab` explicitly; generic programmatic focus is no longer treated as proof of keyboard intent. This remains a partial cross-control audit, not a complete accessibility review.

Corrected the earlier CheckBox geometry implementation: the 4 epx horizontal inset now belongs to the actual `PART_Surface` Border (`WclMetrics.CheckBoxOutlineInset`), not to the CheckBox's outer layout Margin. The outlined/hovered/focused surface is inset 4 epx from both horizontal edges. `CheckBoxMargin` remains a separate zero-by-default outer gap; Runtime no longer injects the old 4 epx Margin, and caller-supplied XAML Margin remains independent. Inner content Padding remains 8×4. Added a shown-window Runtime regression that checks actual native bounds and the rendered surface geometry for default and explicitly margined CheckBoxes.

Verification: `Wcl.Tests` 887/887; `Wcl.SkiaTests` 21/21; Release solution build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless; no GNOME/Cinnamon screenshot, physical-DPI or assistive-technology acceptance run is claimed. WCL implementation and tests were committed and pushed as `75a29c4` (`feat(theme): improve contrast and focus visibility`); the parent submodule pointer now targets that commit.

### Keyboard-only focus rings across core WCL controls (2027-01-01)

Fixed a mismatch in the WCL CheckBox template: its indicator previously thickened its border for every `GotFocus`, bypassing the `:focus-visible` state. The template now reads Avalonia `FocusChangedEventArgs.NavigationMethod`; only Tab and directional keyboard navigation activate the 2 epx indicator ring. Check-state changes while keyboard-focused preserve the ring, while pointer focus stays at the normal 1 epx border.

Added explicit pointer-versus-Tab acceptance tests for CheckBox, ComboBox, ListViewItem and TextBox. Existing Button coverage already checks real Tab traversal and pointer focus. Each tested control retains its normal border after pointer focus and gets the WCL 2 epx ring after keyboard focus. Flyout/menu and a broader native focus audit remain open.

Verification: `Wcl.Tests` 891/891; `Wcl.SkiaTests` 21/21; Release `Wcl.sln` build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless. WCL implementation and tests were committed and pushed as `0002de2` (`fix(theme): limit focus rings to keyboard navigation`).

### Focus-visible coverage for ComboBox items and Flyout menu entries (2027-01-01)

Added the remaining core menu-entry focus checks: ComboBoxItem and WCL Flyout MenuItem now both retain the normal 1 epx border under pointer focus and receive the 2 epx accent border under Tab focus. The MenuItem test applies the WCL menu-entry style inside an actual Avalonia Menu. This complements the existing Button, CheckBox, ComboBox, ListViewItem and TextBox tests. Actual Flyout popup open/close traversal, submenus and assistive-technology behavior are still not claimed as tested.

Verification: `Wcl.Tests` 892/892; `Wcl.SkiaTests` 21/21; Release `Wcl.sln` build 0 warnings / 0 errors; `git diff --check` passed. Tests are headless. WCL tests/docs were committed and pushed as `361c2be` (`test(theme): verify focus visibility on menu items`).


### Flyout popup and nested submenu interaction follow-up (2027-01-01)

Closed the popup interaction gap in the bounded Button.Flyout Runtime path. Because WCL materializes the entries under an Avalonia Flyout + StackPanel instead of an Avalonia Menu, the default native menu host does not supply the expected check-state transition or dismissal policy. WCL now toggles ToggleMenuFlyoutItem on Click, maintains radio exclusivity within each sibling group (including nested submenus), and recursively dismisses the root Flyout after a leaf action. Submenu-open actions do not dismiss the root; nested ordinary, toggle and radio leaf actions do. The handler honors a host-set native StaysOpenOnClick. Submenu detection uses the full items collection so a separator-only child collection is not misclassified as a leaf.

Added a shown-window Avalonia Headless popup regression for opening two nested submenu levels, selecting a nested radio item, invoking a nested ordinary action, toggling a nested check item, and verifying root-Flyout dismissal. The existing popup test drives top-level pointer events, verifies real Tab and Shift+Tab traversal between neighboring items plus the WCL keyboard-visible ring, checks StaysOpenOnClick and Escape dismissal, and verifies presenter metrics. A live MenuFlyout.xaml PreviewHost was launched in the Cinnamon Wayland/XWayland session and the base window surface was inspected through the local screenshot bridge; automated input injection from the noninteractive SSH-side XWayland session did not activate the controls, so this run does not claim a new live nested-popup interaction check. A previous manual Cinnamon Flyout smoke remains documented in wcl/PLAN.md.

Verification on 2027-01-01: Wcl.Tests 894/894; Wcl.SkiaTests 21/21; Release solution build 0 warnings / 0 errors; git diff --check passed. WCL implementation commit is recorded with this parent documentation update. Physical-DPI, alternative desktop environments, forced-colors/high-contrast and assistive-technology acceptance remain open.


### Flyout directional keyboard navigation (2027-01-01)

The bounded WCL Button.Flyout path uses a Flyout StackPanel rather than Avalonia's Menu interaction host, so MenuItem's normal sibling-selection contract is unavailable. Added an owner-lifetime-tracked tunnel-phase key handler for every menu entry. Up/Down cycles enabled siblings with wraparound and skips disabled entries/separators. Home/End move to the first/last enabled sibling. Right opens a submenu and focuses its first enabled child. Left closes one submenu level and restores focus to its owner. Escape closes the active submenu and returns to its owner, or dismisses the root Flyout at the top level. Tab/Shift+Tab continue to use native focus traversal.

A directional Focus(NavigationMethod.Directional) request does not automatically add Avalonia's :focus-visible pseudo-class. WCL therefore applies the wcl-keyboard-focus class after a successful arrow-key focus transition, styles it with the same accent/2 epx ring as the Tab focus state, and removes it on LostFocus and Runtime teardown. Pointer focus does not set the class.

The native MenuItem submenu template also creates its own Popup child Border, whose Fluent defaults were visibly gray with a black edge, unlike WCL's white root Flyout presenter. WCL now watches MenuItem.IsSubMenuOpen; when a submenu opens, only the matching open Popup child Border under that WCL entry receives wcl-menu-submenu-presenter. The theme maps it to the same WCL Surface, Accent border, 8 epx overlay radius and elevation shadow as the root Flyout. Headless assertions cover both nested popup borders, and a live Xephyr PreviewHost screenshot confirms the matching surfaces. This is deliberately scoped to WCL Flyout entries and does not change all Avalonia Popup or ComboBox surfaces.

Shown-window Headless regressions exercise top-level Up/Down, Home/End positioning, disabled-entry skipping, WCL directional focus styling, Tab/Shift+Tab, Right/Left over two submenu levels, nested/root Escape, and nested ordinary/toggle/radio action dismissal. A live PreviewHost input pass now runs in an isolated Xephyr X11 nested display and has verified Tab, Up/Down, Home/End, wraparound, Right to open two submenu levels, Left to close levels in reverse order, and Escape to dismiss the root Flyout. The same live pass confirms that nested Popup surfaces match the root WCL palette/radius/accent treatment. This does not claim that the same arrow-key sequence has been tested on the native Cinnamon Wayland compositor; the earlier Cinnamon Wayland/XWayland smoke remains separate evidence for rendering, pointer interaction, Tab and Escape.

Verification on 2027-01-01: Wcl.Tests 894/894; Wcl.SkiaTests 21/21; Release solution build 0 warnings / 0 errors; git diff --check passed. Alternate desktop environments, physical DPI, forced-colors/high-contrast and assistive-technology behavior remain open.


### High-contrast theme slice and XDG appearance preference (2027-01-01)

Added WclPalette.ForHighContrast and WclTheme.SetHighContrast(Application, bool). The palette keeps Light/Dark as the base variant but uses pure black/white surfaces and foregrounds, high-contrast borders, an accent accepted only when its base-surface and black/white text contrast thresholds are met, and derived hover/pressed/focus/selection tokens. Unusable system accents fall back to Light navy or Dark cyan. The mode updates the existing mutable brushes in place and is preserved when the Light/Dark variant or system accent changes; the current state is exposed as Wcl.HighContrast.

The Linux XDG portal reader now observes org.freedesktop.appearance/contrast next to accent-color. It maps uint32 value 1 to higher contrast; 0 and unknown values mean no preference. A missing/unsupported contrast key is independent from accent acquisition and does not break the existing accent provider. PreviewHost follows the portal preference on the UI thread and accepts --high-contrast for deterministic visual review.

A live High Contrast review uncovered that Fluent's stock ListBoxItem template layers another 0.4/0.6-opacity selection overlay over WCL's already opaque selected background. WCL now gives its WclListViewItem a narrow Border/ContentPresenter template bound to the same control surface properties, eliminating that duplicate native overlay while retaining content, ContentTemplate, foreground, horizontal/vertical content alignment, border geometry and access-key recognition. The TextBox selection foreground no longer assumes white; it uses the palette's calculated SelectionForeground. ComboBox's WCL ComboBoxItem selection remained legible in the live Popup review and did not need a global Popup override.

Regressions cover Light/Dark high-contrast palettes, suitable and unsuitable custom accents, normal text, primary/hover/pressed accent foregrounds, borders, focus ring, selection foreground, portal enum mapping, in-place Light/Dark and accent changes, brush identity/style count, selected ListView surface opacity, TextBox selection brushes, and PreviewHost option parsing. Live Xephyr PreviewHost captures verify Light and Dark, full-strength ListView selected rows, and ComboBox selection/disabled rows. The current Cinnamon XDG portal reports contrast=0; direct live activation from a portal reporting contrast=1 has not yet been observed, so the end-to-end preference event remains a stated verification gap.

Verification on 2027-01-01: Wcl.Tests 906/906; Wcl.SkiaTests 21/21; Release solution build 0 warnings / 0 errors; git diff --check passed. This is the initial WCL high-contrast palette, not Windows forced-colors parity. Exhaustive state/control coverage, physical DPI and screen-reader/automation acceptance remain open.
