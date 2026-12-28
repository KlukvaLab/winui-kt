# WCL implementation plan

- **Status:** active roadmap; phase 1 in progress
- **Last reviewed:** 2026-12-29
- **Scope:** WCL sidecar under `wcl/`; Kotlin Designer modules remain independent unless a later integration milestone explicitly changes that boundary.

## Product direction

WCL is a data-safe, WinUI-XAML-compatible runtime whose first rendering backend is Avalonia. The goal is to reproduce a useful subset of WinUI's XAML, object, property, layout, control, resource, binding, input, and visual semantics—not to reimplement DirectX/Windows composition or claim binary compatibility with arbitrary WinUI applications.

The runtime model must not depend on Avalonia. Avalonia-specific objects belong behind `Wcl.Avalonia`. The parser must not instantiate CLR types or execute markup extensions, event handlers, or arbitrary application code.

## Milestones

### Phase 0 — Stabilize the vertical slice

- [x] Keep parser, IR, compatibility registry, Avalonia builder, preview host, and headless tests in separate projects.
- [x] Verify Linux build and headless tests on B85M.
- [x] Verify an actual Preview Host launch and basic button interaction on a Linux desktop (user-confirmed).
- [x] Correct stale prototype notes and keep this plan linked from `ai/logics/README.md`.

**Exit criteria:** documented current state; reproducible build/test commands; no claim of full WinUI compatibility.

### Phase 1 — Runtime foundation

- [x] Add `Wcl.Runtime`, with no Avalonia package or project reference.
- [x] Implement `DependencyObject`, `DependencyProperty`, metadata, validation, change callbacks, local values, defaults, and clear-value behavior.
- [x] Add owner/attached-property registration semantics and tests for them.
- [ ] Define property value precedence and inheritance as explicitly deferred capabilities (do not imply full WinUI DependencyProperty parity).
- [ ] Document public API and invariants.

**Exit criteria:** Runtime builds independently; tests prove default/local/clear/validation/callback and attached-property behavior; dependency graph confirms no Avalonia reference.

### Phase 2 — XAML document semantics and layout

- [ ] Extend IR to preserve property-element nodes and attached-property attributes without losing source locations.
- [ ] Parse `Grid.RowDefinitions` / `Grid.ColumnDefinitions` and `RowDefinition` / `ColumnDefinition`.
- [ ] Implement WinUI-like Grid sizing (`Auto`, pixel, star), row/column placement and spans in the WCL model.
- [ ] Map the model to Avalonia Grid only in the backend.
- [ ] Add parser, layout translation, and headless tests for multiple rows/columns, attached properties, and invalid definitions.

**Exit criteria:** the documented two-row sample renders with the header in the Auto row and main content in the star row; no attached property is silently ignored.

### Phase 3 — Framework element and visual tree

- [ ] Define WCL `UIElement`, `FrameworkElement`, panel/content abstractions, namescope, and routed event model independent of Avalonia.
- [ ] Implement measure/arrange contracts needed by the supported controls, with backend translation.
- [ ] Define focus, enabled/visibility, alignment, margin, padding, clipping, and transforms behavior.

**Exit criteria:** core visual-tree semantics are testable without creating Avalonia controls; backend tests verify parity for supported behavior.

### Phase 4 — Resources, styles, and templates

- [ ] Add resource dictionaries and scoped lookup.
- [ ] Support `StaticResource` first, then theme-aware resource lookup.
- [ ] Add styles/setters and explicit target-type validation.
- [ ] Add control/data template subset and visual states.
- [ ] Create WCL-owned WinUI-like templates rather than relying on Avalonia Fluent defaults for compatibility controls.

**Exit criteria:** a sample can define and resolve local resources/styles predictably; unsupported template features produce source-aware diagnostics.

### Phase 5 — Controls and input

- [ ] Expand controls incrementally: Button, TextBox, CheckBox, ComboBox, ScrollViewer, ItemsControl/ListView, then NavigationView based on demand.
- [ ] Specify keyboard, pointer, focus, disabled, pressed, hover, and accessibility behavior for each control.
- [ ] Keep control semantics in WCL and rendering details in the backend.

**Exit criteria:** each control has behavioral tests and at least one visual sample; no control is counted as supported based on appearance alone.

### Phase 6 — Binding and application integration

- [ ] Implement DataContext and a safe subset of Binding (path, mode, fallback/null values as scoped).
- [ ] Add ElementName and RelativeSource only after namescope and visual-tree semantics are stable.
- [ ] Research `x:Bind` separately; it requires compile-time code generation and is not part of the initial runtime subset.
- [ ] Define a versioned Designer ↔ WCL request/response contract and preview update lifecycle before IPC work.
- [ ] Keep Kotlin `xaml-core` authoritative for editing and round-trip preservation.

**Exit criteria:** a preview can update from Designer-owned document data through a documented versioned contract without moving editing responsibilities into WCL.

### Phase 7 — Composition, animation, and compatibility hardening

- [ ] Add a practical subset of transforms, opacity, clipping, transitions, and animations using Avalonia facilities.
- [ ] Evaluate effects and advanced composition features individually; do not promise full Microsoft.UI.Composition compatibility.
- [ ] Maintain a compatibility matrix for supported, partial, unsupported, and intentionally unsafe features.
- [ ] Add cross-platform CI and real desktop smoke tests where runners permit.

**Exit criteria:** documented feature matrix, reproducible CI, and clear compatibility claims.

## Engineering rules

1. `Wcl.IR` and `Wcl.Runtime` must not reference Avalonia or WinUI assemblies.
2. `Wcl.Parser` parses data only. It never performs type activation or executes XAML code.
3. Unsupported syntax/properties must fail with source-aware diagnostics; never silently drop semantics.
4. Add tests with each behavior. A project compiling is not proof of compatibility.
5. Keep each milestone small enough to review and revert independently.
6. Update this plan and the relevant `ai/logics` note in the same change that materially changes implementation status.
7. Do not modify existing Kotlin modules as part of WCL runtime work unless a separately reviewed integration milestone requires it.

## Current execution queue

1. Finish Phase 1 attached-property ownership semantics and tests.
2. Add property-element support to IR/parser (Phase 2 prerequisite).
3. Implement Grid definitions and attached placement end-to-end.
4. Refresh the Preview Host sample and verify visually on Linux.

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
