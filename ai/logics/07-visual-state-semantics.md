# 07 — Visual State Manager semantics and implementation boundary

- **Status:** programmatic and safe XAML group/state/Setter subset implemented; Button pointer/focus transitions wired in Avalonia backend
- **Reviewed:** 2026-12-29
- **Reference API:** Microsoft.UI.Xaml / Windows App SDK documentation; the exact Windows App SDK version used as WCL's conformance oracle still needs to be pinned.

## 1. Observable WinUI model

The WinUI Visual State Manager is attached to a visual root through `VisualStateManager.VisualStateGroups`. Each `VisualStateGroup` contains mutually exclusive `VisualState` instances and optional `VisualTransition` definitions.

The following behaviors are part of the compatibility target:

1. Each group has at most one active state at a time. Multiple groups can be active simultaneously, allowing independent dimensions such as common interaction state and focus state.
2. A group name is metadata for the group. `GoToState` is requested with a **state name**, not a group name.
3. Group names and named VisualState names must each be unique across one ControlTemplate, not merely within an individual group.
4. A group should normally have one state representing its neutral/default appearance.
5. `VisualState` can contain `Setter` values, a `Storyboard`, and `StateTriggers`. Setters express discrete property values; storyboards express time-based behavior.
6. A `VisualTransition` can constrain a transition by `From` and/or `To`. `GeneratedDuration` is not a generic interpolation rule for two Setter-only values; generated animation applies to supported animated property values in a Storyboard transition. Without an applicable transition, a Setter-only state change is instantaneous.
7. `CurrentStateChanging` and `CurrentStateChanged` belong to a group. A state change does not reapply the control template; `OnApplyTemplate` and visual-state changes are separate lifecycle operations.

When a VisualState contains a Setter, its `Target` identifies both a named element and a property. The `Setter.Property` form is for styles, not for the VisualState target path. A Setter must provide both its target and value.

## 2. Important trigger behavior

WinUI StateTriggers are a separate feature from manual `GoToState` calls. The documented precedence is:

1. Custom `StateTriggerBase` triggers.
2. `AdaptiveTrigger` activated by minimum window width.
3. `AdaptiveTrigger` activated by minimum window height.

When active triggers tie, the first declared trigger wins. A VisualState is activated when any of its triggers is active. WCL should not implement trigger arbitration as a side effect of the first manual state implementation.

## 3. WCL implementation sequence

### Step A — Dependency-property value sources

Do this before applying state setters. WCL now implements a narrow visual-state value overlay in `DependencyObject`: effective values resolve from visual-state overlays first, then local values, then the metadata default. `SetValueFromVisualState` and `ClearValueFromVisualState` identify an overlay by a stable source token. Calling `SetValue` while an overlay is active updates the retained local value without replacing the effective overlay; clearing the overlay reveals the latest local value or the metadata default.

### Step B — State-group model

Implemented in `Wcl.Runtime/WclVisualStateManager.cs`:

- Backend-neutral `WclVisualState` and `WclVisualStateGroup` models.
- Ordered groups are associated with one template visual root and have unique names.
- A group owns uniquely named states and an optional current-state reference; a group instance is attached to one template root only.
- Group names and state names are unique within the template's visual-state model.
- `WclVisualStateManager.GoToState(control, stateName)` searches the current ControlTemplate root's groups by state name and changes the matching group only.
- `CurrentStateChanging` and `CurrentStateChanged` expose the group transition lifecycle.
- State changes do not rebuild the template or call `OnApplyTemplate`.
- This step defines the programmatic model; XAML materialization is implemented separately in Step D below.

### Step C — Setter target resolution

Initial programmatic implementation exists in `WclVisualStateSetter` and `WclVisualStateManager.Setter<TTarget, TValue>`. A setter captures a typed dependency-property descriptor, an expected target type, a target element name, and an immutable value. `GoToState` resolves the name within the active template visual tree and preflights target type and metadata validation before removing the old group's overlay. The setter then applies through `SetValueFromVisualState`, using the group as the stable source token. Leaving a state clears that group's source and reveals the latest local value. This is intentionally a typed API, not reflection-based property lookup.

Current policy: when independent active groups target the same property, the most recently applied visual-state source wins; clearing it reveals the next most recent source, then the local value/default. This is a deterministic WCL policy, not a verified WinUI conformance claim. Each group transition snapshots the affected source entries across all setters. If clearing an old setter or applying a new setter throws, WCL restores the complete captured value-source layer and invokes callbacks to resynchronize effective values. If rollback callbacks also throw, the transition and rollback failures are aggregated. Callback side effects outside DependencyObject cannot be rolled back.

### Step D — XAML materialization and native interaction

Implemented:
- The parser accepts the bounded `VisualStateManager.VisualStateGroups` / `VisualStateGroup` / `VisualState` / `VisualState.Setters` / `Setter` syntax and validates names, target paths and literal values.
- The Avalonia builder creates runtime groups and typed setters for a documented property allow-list.
- The Button proxy drives `CommonStates` and `FocusStates` from pointer, capture, focus and effective enabled-state changes, including inherited disablement from an Avalonia parent.
- Setter values are checked against dependency-property metadata while the template is materialized, before the state is first entered.
- A PreviewHost sample demonstrates independent common/focus groups, a reachable Disabled state, and state setters.

### Step E — Transitions, triggers, and storyboards

Implemented bounded `VisualTransition.GeneratedDuration` support for named `Opacity`, `Width`, `Height`, `Margin`, and supported native `Padding` targets. The Avalonia backend registers one transition per native target/property and selects the active group's duration before its setters run. WCL framework-property changes are mirrored to native Avalonia controls so the native transitions observe the updates.

Still deferred:
- constrained `From`/`To` transition selection;
- `StateTriggerBase` / `AdaptiveTrigger` and trigger precedence;
- Storyboards, keyframes, easing functions, and animation value-source lifecycle.

## 4. Initial WCL scope

The current implementation targets manual state changes and a narrow automatic Button interaction subset. Defer:

- custom VisualStateManager subclasses;
- arbitrary StateTriggerBase subclasses and trigger arbitration;
- Storyboard, keyframes, easing functions, and implicit generated animation beyond the bounded `GeneratedDuration` property subset;
- dispatcher/thread-affinity parity;
- unverified WinUI-specific conflict resolution for setters targeting the same property from different active groups.

A missing state should return `false` and leave every current state and effective property value unchanged. An invalid setter must fail validation before partially applying the new state. Switching state within a group must clear that group's previous setter layer and apply the new state's layer atomically at the value-source level; arbitrary external side effects performed by callbacks remain outside that guarantee.

## 5. Conformance tests required

- Two states in one group are mutually exclusive.
- Two independent groups can remain active simultaneously.
- A state name, not a group name, is passed to GoToState.
- Unknown state returns false and does not mutate the tree or values.
- Switching state removes values contributed by the old state.
- Clearing a state layer reveals the latest local value or metadata default.
- Local values can change while a state layer is active without becoming visible until that layer is removed.
- Invalid target name, dependency property, target type, or value fails without partial mutation.
- State changes do not replace template visuals and do not call OnApplyTemplate.
- No matching VisualTransition means an instantaneous state change.

## 6. Microsoft references

- [VisualStateManager](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstatemanager)
- [VisualStateGroup](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstategroup)
- [VisualState](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstate)
- [Setter.Target](https://learn.microsoft.com/en-us/uwp/api/windows.ui.xaml.setter.target)
- [Setter.Value](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.setter.value)
- [VisualTransition.GeneratedDuration](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualtransition.generatedduration)
- [VisualStateManager.GoToState](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstatemanager.gotostate)
