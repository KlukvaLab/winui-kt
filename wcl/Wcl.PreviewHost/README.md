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

`Samples/VisualStates.xaml` demonstrates the current automatic input-state integration for a templated Button:

- `CommonStates`: `Normal`, `PointerOver`, `Pressed`, and `Disabled`.
- `FocusStates`: `Unfocused` and `Focused`.
- State setters update a template-local TextBlock and Border opacity.
- Common and focus groups remain independent, so each can hold a state simultaneously.
- A second, intentionally disabled Button makes the `Disabled` state visible at startup without disabling the interactive example.

The current implementation wires Avalonia pointer and focus events for Button proxies. It does not yet implement VisualTransition durations, storyboards, or general trigger declarations.


## Responsive layout sample

`Samples/ResponsiveLayout.xaml` demonstrates a resizable Window with Auto and Star
Grid rows, a vertical StackPanel, and TextBlocks that explicitly set
`TextWrapping="Wrap"`. Resize the preview window to check that text reflows within
the available width and that the Star row uses the remaining height. TextBlock
retains WinUI's `NoWrap` default; wrapping must be requested explicitly.
