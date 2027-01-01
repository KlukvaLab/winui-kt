# 06 — Linux-first WCL XAML runtime architecture

- **Status:** current Linux-only product decision; the original broad WinUI runtime proposal below is superseded
- **Last reviewed:** 2027-01-01

## Current product decision (2027-01-01)

WCL targets Linux desktop only. It accepts a deliberately limited WinUI-shaped XAML dialect and implements a useful subset of its framework semantics; it is not WinUI 3, does not load `Microsoft.UI.Xaml`, and does not provide WinUI source/API or binary compatibility. Windows and macOS are outside the product scope, not deferred targets.

`Wcl.Render` is the renderer integration module and currently uses Avalonia as a third-party Linux desktop toolkit. The module name does not imply that Avalonia is WCL-authored or WCL-owned. `Wcl.Controls` and `Wcl.Theme` also depend on Avalonia directly today. `Wcl.Runtime`, `Wcl.IR`, and `Wcl.Parser` remain independent of Avalonia where practical. The current CI target is Ubuntu 24.04; graphical-session verification on real Linux desktop environments remains separate from headless/Skia CI.

The original WinUI-oriented architecture exploration below explains which framework semantics WCL borrows as a compatibility reference. Any suggestion of a Windows runtime, Windows CI, or a full WinUI-compatible runtime is superseded by this decision.

## Context

WinUI controls and Avalonia controls are not interchangeable merely because both can be described with XAML-like markup. WinUI exposes a framework model that includes dependency objects and properties, UI elements, framework elements, layout, resources, styles, templates, binding, input, and visual states. `FrameworkElement` is documented as providing common UI interaction, automatic layout, binding, object-tree, and lifetime APIs; `DependencyObject` underpins much of the XAML property and style system. See the [FrameworkElement API](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.frameworkelement) and [DependencyObject API](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.dependencyobject).

WinUI's framework layer is built on the Windows Composition visual layer, which in turn sits on the graphics layer. See Microsoft's [Visual layer overview](https://learn.microsoft.com/en-us/windows/apps/develop/composition/visual-layer).

Avalonia already provides its own control, layout, styling, windowing, and rendering stack. Its templated-control and control-theme mechanisms allow a control's behavior and appearance to be separated. See [Avalonia templated controls](https://docs.avaloniaui.net/docs/custom-controls/templated-controls) and [control themes](https://docs.avaloniaui.net/docs/styling/control-themes).

The architectural opportunity is therefore not to port the WinUI graphics renderer. It is to reproduce the WinUI-facing framework semantics that applications depend on, then use Avalonia as the platform and drawing backend.

## Original architecture proposal (scope superseded)

**The initial proposal was to build a WinUI-compatible UI runtime with Avalonia responsible for native windows, input integration, composition primitives, and drawing. This was narrowed to a Linux-only WinUI-shaped XAML runtime.** WCL owns the supported-subset contract: object model, property semantics, layout behavior, controls, resources, templates, bindings, routed events, and supported visual states.

Do not start by implementing DirectX, DComposition, or a replacement for the WinUI renderer. Do not assume that mapping a WinUI control name to an Avalonia control makes their appearance or behavior identical.

The intended runtime path is:

    WinUI-flavored XAML / future compatible API surface
                       |
                       v
             WCL parser / object loader
                       |
                       v
                WCL runtime model
          /            |             \
     properties      layout      framework services
          \            |             /
                       v
              WCL control library
                       |
                       v
              Wcl.Render (Avalonia integration)
                       |
                       v
             Avalonia visual / control tree
                       |
                       v
             Avalonia compositor / renderer
                       |
                       v
                  Linux desktop

The WCL runtime model and parser/IR should stay independent of Avalonia wherever practical. Avalonia-specific objects should be created or updated behind a backend boundary.

## Responsibilities by layer

### 1. XAML input and document representation

- Preserve the original XAML document for editing and round-trip serialization.
- Resolve namespace-qualified element/property names against an explicit compatibility registry.
- Distinguish syntax parsing from object construction and from application-code execution.
- Produce source-aware diagnostics for unsupported types, properties, markup extensions, and values.

The Kotlin `xaml-core` remains the authoritative Designer document model. The current `Wcl.IR` is a smaller preview projection, not a second full-fidelity editor model. A versioned contract is required before connecting the two.

### 2. WCL object and property system

Implement the subset of WinUI's object model required by supported applications:

- `DependencyObject`-like base and registered property metadata;
- property identifiers, owner types, value types, defaults, validation, and change callbacks;
- local values, style values, inherited values, bindings, and animation precedence where required;
- attached properties and property storage;
- `UIElement` / `FrameworkElement`-like layout, parentage, namescopes, visibility, enabled state, focus, and lifetime contracts.

Do not blindly alias WinUI dependency properties to Avalonia properties. Similar concepts exist, but registration, precedence, inheritance, notification, and attached-property semantics must be checked and adapted.

### 3. Framework services

Build compatibility services above the backend:

- layout measure/arrange contracts and panel semantics;
- resources and dictionary lookup;
- styles, setters, theme resources, and template resolution;
- control templates and data templates;
- data context and binding evaluation;
- routed input/events, focus, keyboard navigation, and access-key behavior;
- visual states and state transitions;
- accessibility metadata and automation-facing behavior;
- a defined subset of animations, transforms, and composition concepts.

Where Avalonia already has equivalent behavior, WCL can adapt to it. Where behavior differs, WCL must preserve the supported WinUI contract instead of silently inheriting Avalonia defaults.

### 4. WinUI-shaped controls and themes

Build the supported WinUI-shaped controls around their observable contract, not just their names. A Button, for example, includes content, command/event behavior, focus and keyboard interaction, enabled/disabled states, pointer states, automation semantics, and a visual template.

WCL-owned templates/themes should provide the intended familiar visual language on top of Avalonia's templating and drawing facilities. Avalonia's default Fluent theme is a useful development fallback, but it is not a substitute for WinUI's templates or pixel/behavior parity.

Use Avalonia templated controls and control themes where practical. Use custom drawing only where a template cannot express the required visual behavior or performance characteristics.

### 5. Linux renderer integration (`Wcl.Render`)

The renderer integration should be responsible for:

- creating and managing Avalonia top-level windows;
- mapping WCL visual nodes to Avalonia controls or custom visuals;
- forwarding pointer, keyboard, text input, focus, and accessibility integration;
- translating layout invalidation and rendering invalidation;
- implementing supported WCL transforms/animations with Avalonia facilities;
- exposing diagnostics when a WinUI semantic cannot be represented faithfully.

The renderer integration should not become the owner of the XAML document model or of WinUI property semantics.

## Compatibility levels: define the promise

There are materially different goals. They must not be conflated:

1. **XAML subset compatibility** — load supported XAML, map it to WCL runtime objects, and preview it. This is the current direction of the prototype.
2. **Source API compatibility** — let application source code compile against WCL-provided APIs shaped like `Microsoft.UI.Xaml.*`. This requires compatible public types, inheritance, members, events, properties, and signatures, and is a substantially larger project.
3. **Binary/ABI compatibility** — load existing WinUI binaries and generated artifacts without recompilation. This would additionally involve Windows Runtime/COM ABI, metadata, generated XAML artifacts, and Windows-specific dependencies. It is not a current project goal and must not be implied by the XAML preview milestone.

The practical target is a documented Linux XAML subset plus an explicit WCL application API. Source-level namespace compatibility can be evaluated after the object model stabilizes. Binary compatibility is out of scope unless a separate feasibility study justifies it.

## Suggested implementation sequence

These are proposed milestones, not existing modules or completed features:

1. **Runtime foundation:** dependency-object/property registry, value precedence, change notifications, object parentage, namescopes, diagnostics.
2. **Layout semantics:** panel base, attached layout properties, `Grid` row/column definitions and placement, alignment, sizing, measure/arrange conformance tests.
3. **Resources and styling:** resource dictionaries, lookup scopes, static/theme resources, styles/setters, control themes and templates.
4. **Control primitives:** `ContentControl`, `Button`, `TextBox`, `Border`, `TextBlock`, `CheckBox`, `ComboBox`, list controls; implement states, commands/events, focus and keyboard behavior.
5. **Bindings and templates:** data context, basic binding paths, element-name/relative-source forms, data templates, then a constrained markup-extension model. `x:Bind` needs a separate design because it includes compile-time/code-generation semantics.
6. **Visual states and composition subset:** state groups, transitions, transforms, opacity, clipping, and supported animation primitives mapped to Avalonia. Do not promise full `Microsoft.UI.Composition` compatibility.
7. **Designer integration:** versioned preview protocol, document-change synchronization, diagnostics, selection mapping, reload/update strategy, and process lifetime.

Each milestone should add behavior tests against a written compatibility rule and, where possible, comparable WinUI reference behavior. Avoid growing the supported type list before the shared property/layout/style semantics are reliable.

## Important constraints and risks

- **Visual parity is not automatic.** Font rendering, text metrics, DPI scaling, platform decorations, focus visuals, animations, control defaults, and layout edge cases can differ. Define whether each milestone promises semantic compatibility, approximate visual similarity, or pixel parity.
- **Composition is a separate scope.** WinUI's visual layer exposes retained visuals, effects, and animation behavior. Avalonia has a different compositor/rendering model. Translate the commonly needed subset rather than recreating the Windows Composition API wholesale.
- **Threading and dispatcher semantics matter.** UI-affine object updates, event ordering, and asynchronous resource loads must be explicitly specified.
- **XAML is not safe just because it is XML.** Restrict assembly/type activation, markup extensions, external resources, and event-handler resolution. Keep preview capabilities explicit and least-privileged.
- **A matching type name is not a matching contract.** Every supported type/property/event needs documented semantics and tests.
- **Licensing and branding need a separate review.** WCL should not copy Microsoft source or bundled theme assets without checking their licenses. Public API compatibility and independently authored behavior should be distinguished from copying implementation or assets. Do not use Microsoft product names or logos in a way that suggests endorsement. Current Avalonia and WinUI notices are recorded in `wcl/THIRD-PARTY-NOTICES.md`; the repository still needs a complete transitive dependency inventory before packaging.

## Current implementation boundary

As of 2026-12-30, WCL has a working standalone PreviewHost. `Wcl.Runtime` provides typed DependencyProperty registration/storage, local/style/visual-state value sources, a backend-neutral visual tree, framework properties, measure/arrange contracts, StackPanel and Grid algorithms, resource dictionaries, DataContext and constrained Binding, ControlTemplate/DataTemplate foundations, namescopes, template-part validation, routed events, and visual-state groups/setters. The Avalonia backend materializes the supported XAML subset, maps Button pointer/focus events to CommonStates and FocusStates, and dispatches a bounded set of literal `KeyboardAccelerator` declarations from the owning Window to menu items. This is not full WinUI parity: broad style/template behavior, complete binding syntax, full keyboard navigation/accessibility semantics, triggers, storyboards, and Designer IPC remain incomplete. Property-changed callback exceptions roll back the individual DependencyObject value-source mutation; external callback side effects and multi-property group transitions are not transactional. See `ai/logics/plan.md` for the live milestone checklist.

## References

- [Microsoft: XAML overview](https://learn.microsoft.com/windows/uwp/xaml-platform/xaml-overview)
- [Microsoft: FrameworkElement](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.frameworkelement)
- [Microsoft: DependencyObject](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.dependencyobject)
- [Microsoft: Visual layer overview](https://learn.microsoft.com/en-us/windows/apps/develop/composition/visual-layer)
- [Avalonia: Templated controls](https://docs.avaloniaui.net/docs/custom-controls/templated-controls)
- [Avalonia: Control themes](https://docs.avaloniaui.net/docs/styling/control-themes)


## Platform non-goals

No Windows or macOS backend, CI matrix, native window integration, WinUI ABI implementation, or cross-platform release promise is planned. The existing WinUI concepts are a source of XAML shape and observable framework semantics, not an instruction to reproduce Windows internals. Linux desktop correctness is the product acceptance target.
