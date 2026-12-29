# 07 — Visual State Manager semantics and implementation boundary

- **Status:** research-backed implementation design
- **Reviewed:** 2026-12-29
- **Reference API:** Microsoft.UI.Xaml / Windows App SDK documentation; the exact Windows App SDK version used as WCL's conformance oracle still needs to be pinned.

## 1. Observable WinUI model

The WinUI Visual State Manager is attached to a visual root through `VisualStateManager.VisualStateGroups`. Each `VisualStateGroup` contains mutually exclusive `VisualState` instances and optional `VisualTransition` definitions.

The following behaviors are part of the compatibility target:

1. Each group has at most one active state at a time. Multiple groups can be active simultaneously, allowing independent dimensions such as common interaction state and focus state.
2. A group name is metadata for the group. `GoToState` is requested with a **state name**, not a group name.
3. Group names in one template's visual-state collection must be unique. A group should normally have one state representing its neutral/default appearance.
4. `VisualState` can contain `Setter` values, a `Storyboard`, and `StateTriggers`. Setters express discrete property values; storyboards express time-based behavior.
5. A `VisualTransition` can constrain a transition by `From` and/or `To`. `GeneratedDuration` controls generated interpolation for supported property types. Without an applicable transition, the state change is instantaneous.
6. `CurrentStateChanging` and `CurrentStateChanged` belong to a group. A state change does not reapply the control template; `OnApplyTemplate` and visual-state changes are separate lifecycle operations.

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

The initial backend-neutral value-source layer is implemented and tested for:

- metadata default;
- local value;
- one or more active visual-state values, keyed by source identity.

The current WCL conflict policy is most-recently-applied overlay wins. This gives deterministic behavior for the low-level value store, but it is not claimed to match WinUI's conflict resolution across active groups. The future VisualStateManager must apply active groups in a stable order and add explicit tests before claiming compatibility.

Keep the API generic and independent of Avalonia. Do not implement this by taking a one-time snapshot of a local value and restoring it later; that loses local changes made while the state is active.

### Step B — State-group model

Add backend-neutral `WclVisualState` and `WclVisualStateGroup` models. A group owns a unique name, a collection of uniquely named states, and a current-state reference. Different groups are independent. Attach the groups to a template visual root, not globally to a control type.

Implement a `GoToState`-like operation that searches the current template's groups by state name, changes the matching group only, and reports whether a state was found. State changes must not rebuild the template or call `OnApplyTemplate`.

### Step C — Setter target resolution

Represent each setter as a data-only target path plus a typed value. Resolve the target name through the active template namescope, then resolve the property through an explicit WCL dependency-property registry/allow-list. Reject unknown names, unsupported properties, invalid target types, and values that fail property validation. Do not use unrestricted reflection or arbitrary CLR property assignment.

If multiple active groups target the same dependency property, define and test a deterministic conflict policy before claiming compatibility. Do not assume that applying `SetValue` in call order reproduces WinUI precedence.

### Step D — Transitions, triggers, and storyboards

Implement these as separate milestones:

- First: state changes with instantaneous behavior and correct value-source restoration.
- Then: constrained `From`/`To` transition selection and generated transitions for explicitly supported interpolatable types.
- Later: a bounded `StateTriggerBase` / `AdaptiveTrigger` subset with tested precedence.
- Storyboards and keyframe animation require a separate animation value source and lifecycle model; do not treat them as ordinary local values.

## 4. Initial WCL scope

The first implementation should target manual state changes and setter-based states only. Defer:

- custom VisualStateManager subclasses;
- arbitrary StateTriggerBase subclasses and trigger arbitration;
- Storyboard, keyframes, easing functions, and implicit generated animation;
- dispatcher/thread-affinity parity;
- unverified WinUI-specific conflict resolution for setters targeting the same property from different active groups.

A missing state should return `false` and leave every current state and effective property value unchanged. An invalid setter must fail validation before partially applying the new state. Switching state within a group must clear that group's previous setter layer and apply the new state's layer atomically.

## 5. Conformance tests required

- Two states in one group are mutually exclusive.
- Two independent groups can remain active simultaneously.
- A state name, not a group name, is passed to GoToState.
- Unknown state returns false and does not mutate the tree or values.
- Switching state removes values contributed by the old state.
- Clearing a state layer reveals the latest local value or metadata default.
- Local values can change while a state layer is active without becoming visible until that layer is removed.
- Invalid target name, dependency property, target type, or value fails without partial mutation.
- State changes do not replace template visuals and do not call `OnApplyTemplate`.
- No matching VisualTransition means an instantaneous state change.

## 6. Microsoft references

- [VisualStateManager](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstatemanager)
- [VisualStateGroup](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstategroup)
- [VisualState](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstate)
- [Setter.Target](https://learn.microsoft.com/en-us/uwp/api/windows.ui.xaml.setter.target)
- [Setter.Value](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.setter.value)
- [VisualTransition.GeneratedDuration](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualtransition.generatedduration)
- [VisualStateManager.GoToState](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.visualstatemanager.gotostate)
