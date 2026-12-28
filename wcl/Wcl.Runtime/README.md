# Wcl.Runtime

`Wcl.Runtime` is the platform-independent home for WCL framework semantics. It must not reference Avalonia, WinUI, or Windows App SDK assemblies.

## Current DependencyProperty subset

- Typed descriptors are registered against an owner type and property name.
- Non-attached properties can be read/written only on instances of the registered owner type (including derived types).
- Attached properties can be stored on any `DependencyObject`.
- A metadata default is returned when no local value exists.
- `SetValue` validates before storing and invokes the metadata callback only when the effective value changes.
- `ClearValue` removes the local value and restores the metadata default, invoking the callback if that changes the effective value.
- A descriptor instance is the identity key for the value stored on an object.

## Explicitly deferred

This is not yet full WinUI `DependencyProperty` compatibility. Value-source precedence, inherited values, metadata overrides, coercion, read-only keys, property change reentrancy rules, animation and binding expressions are deferred. The current API supports one local value source plus a metadata default only.

## Initial visual-tree and layout primitives

`UIElement` maintains one visual parent and an ordered read-only child list. `WclPanel` and `WclContentControl` provide collection/content ownership helpers; adding an existing child to a second parent or creating a cycle is rejected. `WclNameScope` provides explicit, ordinal name registration and duplicate detection. `WclRoutedEvent` supports direct, tunnel, and bubble routes, class handlers, instance handlers, and the `Handled` / `handledEventsToo` behavior.

`FrameworkElement` exposes platform-neutral dependency properties for dimensions, margin, alignments, visibility, enabled state, and opacity. `Measure` / `Arrange` use `WclSize` and `WclRect`; the initial contract now accounts for margins, collapsed visibility, and alignment, and exposes both the parent-assigned `LayoutSlot` and the resulting `ArrangedRect`. `WclStackPanel` implements vertical and horizontal stack measurement/arrangement, spacing, and collapsed-child exclusion. This remains a deliberately small layout subset: Grid's full track sizing, baseline alignment, clipping, layout invalidation, inherited enabled state, and backend integration are still pending. Routed-event dispatch is currently synchronous and follows the WCL visual-parent chain; dispatcher/thread-affinity and WinUI-specific input event semantics are not implemented yet.

The runtime model is not yet the source of truth for the existing Avalonia builder. The builder still maps the current IR directly to Avalonia controls; semantic integration will be incremental.

## Verification

```bash
dotnet build Wcl.Runtime/Wcl.Runtime.csproj
dotnet test Wcl.Tests/Wcl.Tests.csproj
```
