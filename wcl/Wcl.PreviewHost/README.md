# WCL Preview Host

Run the preview host with a sample XAML document from the repository root:

```bash
dotnet run --project wcl/Wcl.PreviewHost -- --xaml wcl/Wcl.PreviewHost/Samples/VisualStates.xaml
```

Or, from this project directory:

```bash
dotnet run -- --xaml Samples/VisualStates.xaml
```

## Visual states sample

`Samples/VisualStates.xaml` demonstrates automatic input-state integration for a templated Button and CheckBox:

- `CommonStates`: `Normal`, `PointerOver`, `Pressed`, and `Disabled`.
- `FocusStates`: `Unfocused` and `Focused`.
- State setters update a template-local TextBlock and Border opacity. The sample animates opacity only so the label remains anchored while its text changes.
- Common and focus groups remain independent, so each can hold a state simultaneously.
- A second, intentionally disabled Button makes the `Disabled` state visible at startup without disabling the interactive example.

The current implementation wires Avalonia pointer and focus events for Button proxies. `GeneratedDuration` is mapped to Avalonia transitions for the supported opacity and layout properties; the sample intentionally animates opacity only. Storyboards, keyframes and general trigger declarations are not implemented.


## Responsive layout sample

`Samples/ResponsiveLayout.xaml` demonstrates a resizable Window with Auto and Star
Grid rows, a vertical StackPanel, and TextBlocks that explicitly set
`TextWrapping="Wrap"`. Resize the preview window to check that text reflows within
the available width and that the Star row uses the remaining height. The runtime
now resolves Star columns before measuring Auto-row content, so wrapped text is
measured at the actual viewport width and the Auto row grows accordingly.
TextBlock retains WinUI's `NoWrap` default; wrapping must be requested explicitly.
The runtime layout tests also cover a narrow 80px viewport where a Grid column's
`MinWidth="120"` intentionally overflows its viewport: the track keeps its
minimum width and the root presenter clips the rendered content to the window.
The Avalonia headless integration suite also opens this exact sample in a real
`Window`, resizes it through the window API, and checks nested presenter bounds,
wrapped-text remeasurement, shared-coordinate non-overlap, and single application
of Margin. A nested presenter is only a native visual host: its parent WCL layout
tree owns measurement, so the nested presenter must not independently remeasure
its runtime root with a stale Avalonia constraint. WCL owns Margin and passes
already-inset geometry to Avalonia, so native hosted controls must not apply the
same Margin a second time. Headless layout checks do not replace desktop checks
for platform windowing, DPI, or rendered pixels.


## Styles sample

`Samples/Styles.xaml` demonstrates an implicit `Button` style selected by `TargetType`,
an explicit keyed `TextBlock` style, common framework setters, and local-property
precedence. Run it with `dotnet run --project wcl/Wcl.PreviewHost -- --xaml
wcl/Wcl.PreviewHost/Samples/Styles.xaml`. This is a deliberately bounded subset:
style setters must be literals, setters are limited to the documented property set,
and selectors, BasedOn, triggers, and dynamic style replacement are not implemented.


## CheckBox sample

`Samples/CheckBox.xaml` demonstrates unchecked, checked, disabled, disabled-checked, and three-state CheckBox controls. `IsChecked` is a nullable Boolean (`null` means indeterminate), and `IsThreeState` enables the native three-state interaction cycle. `IsChecked` supports literals, Style setters, OneWay/OneTime and TwoWay Binding to writable Boolean or nullable-Boolean source properties. `Checked` and `Unchecked` are raised only when the new value is `true` or `false`; transitions involving `null` raise neither state event. `Click`, `Checked`, and `Unchecked` handlers require an explicit event resolver.


## ScrollViewer sample

`Samples/ScrollViewer.xaml` demonstrates a bounded vertical viewport around a taller StackPanel. The initial WCL wrapper supports one content element, `HorizontalScrollBarVisibility`, `VerticalScrollBarVisibility`, and `BringIntoViewOnFocusChange`. It delegates actual viewport measurement, offsets, wheel/touch input and scrollbar interaction to Avalonia's native ScrollViewer and its Fluent template.


## ComboBox sample

`Samples/ComboBox.xaml` demonstrates static `ComboBoxItem` children, an initial `SelectedIndex`, and a disabled item. The initial subset requires each item to have a literal `Content` string. `SelectedIndex` is a WCL runtime property and supports OneWay Binding and Style setters. The WCL visual layer supplies the palette, sizing, padding, corner radius and pointer/focus/disabled states. The native Avalonia ComboBox template continues to provide popup placement, keyboard navigation and selection mechanics. WCL styles item containers with hover, selected and disabled states. Light and dark colors are sourced from the shared `WclPalette` semantic tokens rather than being independently defined in each control style. Control dimensions, padding, corner radii and border thicknesses come from the shared `WclMetrics.Default` geometry set and are published as typed `Wcl.*` application resources.


## ItemsControl sample

`Samples/ItemsControl.xaml` demonstrates a static list of `TextBlock` entries. In this initial subset each child must contain only one literal `Text` value; WCL snapshots those strings into its runtime item model and projects them into Avalonia's native `ItemsControl`. Avalonia supplies the default vertical item presentation. Per-item properties, visual child controls, `ItemsSource`, data templates, item bindings, selection and virtualization are not implemented yet.


## ListView sample

`Samples/ListView.xaml` demonstrates static `ListViewItem` entries, a disabled item and an initial `SelectedIndex`. Each item currently requires literal string `Content`; `IsEnabled` is optional. Selection state and routed `SelectionChanged` are stored by WCL Runtime, while Avalonia's native ListBox supplies the list visuals, keyboard navigation and interaction.


## Focus and accessibility sample

`Samples/FocusAccessibility.xaml` demonstrates `Focusable`, `TabIndex`, and `AutomationProperties` values from Style setters and local properties. The local Name overrides the style value; clearing it at runtime reveals the style value again. WCL forwards the effective WCL dependency-property values to Avalonia's native controls. Button, CheckBox and TextBox have WCL focus indicators; selection controls keep Avalonia's native keyboard-focus visuals. The sample is useful for manual Tab / Shift+Tab checks in a desktop session.


## TextBox visual layer

`Samples/TextBox.xaml` demonstrates the WCL TextBox palette, pointer-over and focus surface states, caret/selection colors, disabled state and a multiline editor. `TextWrapping="Wrap"` is applied to both the editable TextBox and the explanatory TextBlock. The TextBox also sets `AcceptsReturn="True"`, because wrapping an editable control requires multiline input to be enabled; `TextWrapping` alone does not turn a single-line editor into a multiline editor. The visual layer targets only `WclTextBox` instances and styles the native Fluent template's `PART_BorderElement`; it does not replace Avalonia's `PART_TextPresenter` or scrolling/editing behavior.


## MenuFlyout sample

`Samples/MenuFlyout.xaml` demonstrates a `Button.Flyout` property element with
static `MenuFlyoutItem`, `ToggleMenuFlyoutItem`, `RadioMenuFlyoutItem`,
`MenuFlyoutSubItem` and `MenuFlyoutSeparator` entries. The Avalonia backend maps entries to native `MenuItem` controls.
`Text` must be a literal string; `Icon` is an optional literal text glyph;
`IsEnabled` is optional. Toggle items additionally accept literal Boolean
`IsChecked` and use Avalonia's native checkbox toggle mode. Menu entries also
accept literal `KeyboardAcceleratorTextOverride` as display metadata. Executable
shortcuts are declared separately with `MenuFlyoutItem.KeyboardAccelerators` and
`KeyboardAccelerator Key="O" Modifiers="Control"`. The owning Window dispatches
matching key-down events to enabled menu entries, including entries inside nested
submenus. Duplicate key/modifier combinations in one Window are rejected.
`MenuFlyoutSubItem` can contain nested static menu entries, including further
submenus, separators and toggle items; nesting is limited to eight levels. `Click` handlers can be
resolved through the explicit event resolver. Dynamic item collections and
standalone flyouts are not implemented. Flyouts are currently
materialized by `BuildRuntimeWindow`; the legacy direct `BuildWindow` path does
not create them.
