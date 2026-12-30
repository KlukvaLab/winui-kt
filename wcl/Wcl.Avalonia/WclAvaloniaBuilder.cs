using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Wcl.Compat;
using Wcl.Controls;
using Wcl.IR;
using Wcl.Runtime;

namespace Wcl.Avalonia;

/// <summary>Resolves code-behind event names. Parsing itself never compiles or invokes code.</summary>
public interface IWclEventHandlerResolver
{
    EventHandler<RoutedEventArgs> ResolveClick(string handlerName, WclElement source);

    EventHandler<RoutedEventArgs> ResolveChecked(string handlerName, WclElement source) =>
        ResolveClick(handlerName, source);

    EventHandler<RoutedEventArgs> ResolveUnchecked(string handlerName, WclElement source) =>
        ResolveClick(handlerName, source);

    EventHandler<RoutedEventArgs> ResolveSelectionChanged(string handlerName, WclElement source) =>
        ResolveClick(handlerName, source);
}

/// <summary>
/// Converts the WCL IR into public Avalonia controls. Unsupported properties and events
/// are errors rather than silently ignored values.
/// </summary>
public sealed class WclAvaloniaBuilder
{
    private readonly IWclEventHandlerResolver? eventHandlerResolver;
    private readonly bool allowDocumentEvents;
    private readonly bool restrictBindingProperties;
    private readonly WclResourceDictionary? applicationResources;
    private readonly Stack<WclResourceDictionary> resourceScopes = new();
    private readonly Stack<WclControl> templateParents = new();
    private readonly Stack<WclNameScope> bindingNameScopes = new();
    private readonly List<Action> pendingDynamicResourceBindings = new();
    private readonly List<Action> pendingOneTimeBindings = new();
    private readonly List<(KeyGesture Gesture, MenuItem Item, WclSourceLocation Source)> pendingKeyboardAccelerators = new();

    public WclAvaloniaBuilder(
        IWclEventHandlerResolver? eventHandlerResolver = null,
        WclResourceDictionary? applicationResources = null,
        bool allowDocumentEvents = true,
        bool restrictBindingProperties = false)
    {
        this.eventHandlerResolver = eventHandlerResolver;
        this.applicationResources = applicationResources;
        this.allowDocumentEvents = allowDocumentEvents;
        this.restrictBindingProperties = restrictBindingProperties;
    }

    public Window BuildWindow(WclDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        WclBuildTreeValidator.Validate(document.Root);

        var root = document.Root;
        var descriptor = WclCompatibilityRegistry.Resolve(root);
        if (descriptor.Kind != WclControlKind.Window)
        {
            throw new WclException(
                $"The document root must be Window, not '{root.TypeName}'.",
                root.Source);
        }

        RejectGridAttachedPropertiesOutsideGrid(root, "Window root");

        var window = new Window();
        if (!string.IsNullOrWhiteSpace(root.Name))
            window.Name = root.Name;

        ApplyProperties(window, root);

        var contentProperty = root.FindProperty("Content");
        if (root.Children.Count > 1)
        {
            throw new WclException("Window can contain only one root visual element.", root.Source);
        }

        if (root.Children.Count == 1 && contentProperty is not null)
        {
            throw new WclException(
                "Window Content cannot be set both as an attribute and as a child element.",
                contentProperty.Source);
        }

        if (root.Children.Count == 1)
            window.Content = BuildControl(root.Children[0]);

        return window;
    }

    /// <summary>Builds a Window whose Grid and StackPanel layout is calculated by WCL Runtime.</summary>
    /// <summary>Builds a runtime Window using the requested application theme for its root visual tree.</summary>
    /// <param name="document">Parsed WCL document.</param>
    /// <param name="dataContext">Optional initial data context for the root visual element.</param>
    /// <param name="applicationTheme">Initial effective theme inherited by elements that do not override it.</param>
    /// <summary>
    /// Builds a document in the restricted mode intended for XAML received from an
    /// untrusted source. Document event handlers are disabled, no application resource
    /// dictionary is exposed, and no application DataContext is attached.
    /// </summary>
    public Window BuildUntrustedRuntimeWindow(
        WclDocument document,
        WclTheme applicationTheme = WclTheme.Light)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new WclAvaloniaBuilder(allowDocumentEvents: false, restrictBindingProperties: true)
            .BuildRuntimeWindow(document, dataContext: null, applicationTheme);
    }

    public Window BuildRuntimeWindow(
        WclDocument document,
        object? dataContext = null,
        WclTheme applicationTheme = WclTheme.Light)
    {
        ArgumentNullException.ThrowIfNull(document);
        WclBuildTreeValidator.Validate(document.Root);
        if (!Enum.IsDefined(applicationTheme))
            throw new ArgumentOutOfRangeException(nameof(applicationTheme));
        var root = document.Root;
        var descriptor = WclCompatibilityRegistry.Resolve(root);
        if (descriptor.Kind != WclControlKind.Window)
            throw new WclException($"The document root must be Window, not '{root.TypeName}'.", root.Source);

        RejectGridAttachedPropertiesOutsideGrid(root, "Window root");
        pendingDynamicResourceBindings.Clear();
        pendingOneTimeBindings.Clear();
        pendingKeyboardAccelerators.Clear();
        var window = new Window();
        if (!string.IsNullOrWhiteSpace(root.Name)) window.Name = root.Name;

        FrameworkElement? runtimeRootForCleanup = null;
        var rootResources = CreateResourceScope(root);
        if (applicationResources is not null)
            resourceScopes.Push(applicationResources);
        resourceScopes.Push(rootResources.Dictionary);
        try
        {
            if (root.Properties.Any(property => property.DynamicResourceReference is not null))
            {
                var unsupported = root.Properties.First(property => property.DynamicResourceReference is not null);
                throw new WclException("DynamicResource is not supported on the Window root; apply it to a child FrameworkElement instead.", unsupported.Source);
            }
            ApplyProperties(window, root);
            if (root.Children.Count > 1)
                throw new WclException("Window can contain only one root visual element.", root.Source);
            if (root.Children.Count == 1 && root.FindProperty("Content") is not null)
                throw new WclException("Window Content cannot be set both as an attribute and as a child element.", root.FindProperty("Content")!.Source);
            if (root.Children.Count == 1)
            {
                if (!string.IsNullOrWhiteSpace(root.Name) && ContainsElementNameBinding(root.Children[0], root.Name))
                    throw new WclException($"ElementName binding cannot target the Window root '{root.Name}' because Window is not part of the WCL runtime visual tree.", root.Source);
                bindingNameScopes.Push(new WclNameScope());
                object builtRoot;
                try { builtRoot = BuildRuntimeControl(root.Children[0]); }
                finally { bindingNameScopes.Pop(); }
                if (dataContext is not null && GetRuntimeElement(builtRoot) is { } dataContextRoot) dataContextRoot.DataContext = dataContext;
                window.Content = GetNativeControl(builtRoot);
                if (GetRuntimeElement(builtRoot) is { } runtimeRoot)
                {
                    runtimeRootForCleanup = runtimeRoot;
                    runtimeRoot.RequestedTheme = applicationTheme;
                    // Merged dictionaries are searched from last to first: window resources
                    // override application resources while application resources remain fallback.
                    if (applicationResources is not null)
                        runtimeRoot.Resources.AddMergedDictionary(applicationResources);
                    if (rootResources.Dictionary.Count > 0)
                        runtimeRoot.Resources.AddMergedDictionary(rootResources.Dictionary);

                    // The runtime tree can outlive the native Window object through resource
                    // dictionaries or application services. Explicitly detach all binding
                    // subscriptions when the Window closes.
                    window.Closed += (_, _) => runtimeRoot.DisposeBindings();
                }
            }
            RegisterKeyboardAccelerators(window);
            try
            {
                foreach (var bind in pendingDynamicResourceBindings.ToArray())
                    bind();
                pendingDynamicResourceBindings.Clear();
                foreach (var bind in pendingOneTimeBindings.ToArray())
                    bind();
                pendingOneTimeBindings.Clear();
            }
            catch
            {
                runtimeRootForCleanup?.DisposeBindings();
                throw;
            }
            return window;
        }
        finally
        {
            pendingDynamicResourceBindings.Clear();
            pendingOneTimeBindings.Clear();
            pendingKeyboardAccelerators.Clear();
            resourceScopes.Pop();
            if (applicationResources is not null)
                resourceScopes.Pop();
        }
    }

    private static bool ContainsElementNameBinding(WclElement element, string name) =>
        element.Properties.Any(property => string.Equals(property.BindingReference?.ElementName, name, StringComparison.Ordinal)) ||
        element.Children.Any(child => ContainsElementNameBinding(child, name));

    private object BuildRuntimeControl(WclElement element)
    {
        var localResources = CreateResourceScope(element);
        resourceScopes.Push(localResources.Dictionary);
        try
        {
            var built = BuildRuntimeControlCore(element);
            if (GetRuntimeElement(built) is { } runtimeElement)
            {
                runtimeElement.Name = element.Name;
                if (!string.IsNullOrWhiteSpace(element.Name) && bindingNameScopes.TryPeek(out var bindingScope))
                    bindingScope.Register(element.Name, runtimeElement);
                foreach (var entry in localResources.Entries)
                    runtimeElement.Resources.Add(entry.Key, entry.Value);
            }
            return built;
        }
        finally
        {
            resourceScopes.Pop();
        }
    }

    private object BuildRuntimeControlCore(WclElement element)
    {
        var descriptor = WclCompatibilityRegistry.Resolve(element);
        if (descriptor.Kind == WclControlKind.Button)
        {
            var runtimeButton = new WclAvaloniaButtonProxy(new Wcl.Controls.WclButton());
            ApplyElementStyle(runtimeButton, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeButton.NativeControl.Name = element.Name;
            if (element.Children.Count > 1)
                throw new WclException("Button can contain at most one child element.", element.Source);
            if (element.Children.Count == 1 && element.FindProperty("Content") is not null)
                throw new WclException("Button Content cannot be set both as an attribute and as a child element.", element.Source);

            var dataTemplate = CreateRuntimeDataTemplate(element);
            var controlTemplate = CreateRuntimeControlTemplate(element);
            if (dataTemplate is not null && controlTemplate is not null)
                throw new WclException("Button cannot declare both ContentTemplate and ControlTemplate in this WCL subset.", element.Source);
            if ((dataTemplate is not null || controlTemplate is not null) && element.Children.Count == 1)
                throw new WclException("Button cannot combine a visual child with a template in this WCL subset.", element.Source);
            ApplyRuntimeLeafProperties(runtimeButton, element);
            if (dataTemplate is not null) runtimeButton.ContentTemplate = dataTemplate;
            if (controlTemplate is not null) runtimeButton.Template = controlTemplate;
            if (element.Children.Count == 1)
            {
                var runtimeChild = BuildRuntimeChild(element.Children[0], out var nativeChild);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeChild);
                runtimeButton.Content = runtimeChild;
            }
            WireRuntimeEvents(runtimeButton, element);
            ApplyRuntimeButtonFlyout(runtimeButton, element);
            return runtimeButton;
        }
        if (descriptor.Kind == WclControlKind.CheckBox)
        {
            var runtimeCheckBox = new WclAvaloniaCheckBoxProxy(new Wcl.Controls.WclCheckBox());
            ApplyElementStyle(runtimeCheckBox, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeCheckBox.NativeControl.Name = element.Name;
            if (element.Children.Count > 1)
                throw new WclException("CheckBox can contain at most one content element.", element.Source);
            if (element.Children.Count == 1 && element.FindProperty("Content") is not null)
                throw new WclException("CheckBox Content cannot be set both as an attribute and as a child element.", element.Source);
            var controlTemplate = CreateRuntimeControlTemplate(element);
            if (controlTemplate is not null && element.Children.Count == 1)
                throw new WclException("CheckBox cannot combine a visual child with a ControlTemplate in this WCL subset.", element.Source);
            ApplyRuntimeLeafProperties(runtimeCheckBox, element);
            if (controlTemplate is not null) runtimeCheckBox.Template = controlTemplate;
            if (element.Children.Count == 1)
            {
                var runtimeChild = BuildRuntimeChild(element.Children[0], out var nativeChild);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeChild);
                runtimeCheckBox.Content = runtimeChild;
            }
            WireRuntimeEvents(runtimeCheckBox, element);
            return runtimeCheckBox;
        }
        if (descriptor.Kind == WclControlKind.ListView)
        {
            var items = ParseRuntimeListViewItems(element);
            var runtimeListView = new WclAvaloniaListViewProxy(new Wcl.Controls.WclListView());
            runtimeListView.SetItems(items);
            var itemTemplate = CreateRuntimeDataTemplate(element, "ItemTemplate");
            if (itemTemplate is not null) runtimeListView.ItemTemplate = itemTemplate;
            WireRuntimeEvents(runtimeListView, element);
            ApplyElementStyle(runtimeListView, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeListView.NativeControl.Name = element.Name;
            ApplyRuntimeLeafProperties(runtimeListView, element);
            return runtimeListView;
        }
        if (descriptor.Kind == WclControlKind.ItemsControl)
        {
            var items = ParseRuntimeItemsControlItems(element);
            var runtimeItemsControl = new WclAvaloniaItemsControlProxy(new Wcl.Controls.WclItemsControl());
            runtimeItemsControl.SetItems(items);
            var itemTemplate = CreateRuntimeDataTemplate(element, "ItemTemplate");
            if (itemTemplate is not null) runtimeItemsControl.ItemTemplate = itemTemplate;
            ApplyElementStyle(runtimeItemsControl, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeItemsControl.NativeControl.Name = element.Name;
            ApplyRuntimeLeafProperties(runtimeItemsControl, element);
            return runtimeItemsControl;
        }
        if (descriptor.Kind == WclControlKind.ComboBox)
        {
            var items = ParseRuntimeComboBoxItems(element);
            var runtimeComboBox = new WclAvaloniaComboBoxProxy(new Wcl.Controls.WclComboBox());
            runtimeComboBox.SetItems(items);
            var itemTemplate = CreateRuntimeDataTemplate(element, "ItemTemplate");
            if (itemTemplate is not null) runtimeComboBox.ItemTemplate = itemTemplate;
            WireRuntimeEvents(runtimeComboBox, element);
            ApplyElementStyle(runtimeComboBox, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeComboBox.NativeControl.Name = element.Name;
            ApplyRuntimeLeafProperties(runtimeComboBox, element);
            return runtimeComboBox;
        }
        if (descriptor.Kind == WclControlKind.ScrollViewer)
        {
            var runtimeScrollViewer = new WclAvaloniaScrollViewerProxy(new Wcl.Controls.WclScrollViewer());
            ApplyElementStyle(runtimeScrollViewer, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeScrollViewer.NativeControl.Name = element.Name;
            if (element.Children.Count > 1)
                throw new WclException("ScrollViewer can contain at most one content element.", element.Source);
            if (element.Children.Count == 1 && element.FindProperty("Content") is not null)
                throw new WclException("ScrollViewer Content cannot be set both as an attribute and as a child element.", element.Source);
            ApplyRuntimeLeafProperties(runtimeScrollViewer, element);
            if (element.Children.Count == 1)
            {
                var runtimeChild = BuildRuntimeChild(element.Children[0], out var nativeChild);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeChild);
                runtimeScrollViewer.Content = runtimeChild;
            }
            return runtimeScrollViewer;
        }
        if (descriptor.Kind == WclControlKind.TextBox)
        {
            var runtimeTextBox = new WclAvaloniaTextBoxProxy(new Wcl.Controls.WclTextBox());
            ApplyElementStyle(runtimeTextBox, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeTextBox.NativeControl.Name = element.Name;
            ApplyRuntimeLeafProperties(runtimeTextBox, element);
            return runtimeTextBox;
        }
        if (descriptor.Kind == WclControlKind.TextBlock)
        {
            var runtimeTextBlock = new WclAvaloniaTextBlockProxy(new TextBlock());
            ApplyElementStyle(runtimeTextBlock, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) runtimeTextBlock.NativeControl.Name = element.Name;
            ApplyRuntimeLeafProperties(runtimeTextBlock, element);
            return runtimeTextBlock;
        }
        if (descriptor.Kind == WclControlKind.Border)
        {
            var nativeBorder = new Border();
            var runtimeBorder = new WclAvaloniaBorderProxy(nativeBorder);
            ApplyElementStyle(runtimeBorder, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) nativeBorder.Name = element.Name;
            if (element.Children.Count > 1)
                throw new WclException("Border can contain only one child element.", element.Source);

            foreach (var property in element.Properties)
            {
                if (property.Name == "Style") continue;
                var value = property.Value.Trim();
                EnsureStaticResourcePropertySupported(property);
                if (TryQueueDynamicResource(runtimeBorder, property))
                    continue;
                if (TryApplyRuntimeTemplateBinding(runtimeBorder, element, property))
                    continue;
                if (property.BindingReference is not null && property.Name != "Content")
                {
                    ApplyRuntimeFrameworkBinding(runtimeBorder, element, property);
                    continue;
                }
                if (property.Name == "Content" && property.BindingReference is { } binding)
                {
                    Action<object?> apply = content => runtimeBorder.Content = content;
                    BindRuntimeValue(runtimeBorder, property, binding, apply);
                    continue;
                }
                try
                {
                    switch (property.Name)
                    {
                        case "Padding":
                            runtimeBorder.Padding = ParseRuntimeThicknessProperty(property);
                            break;
                        case "Background":
                            nativeBorder.Background = ParseBrushProperty(property);
                            break;
                        case "Width": runtimeBorder.Width = ParseSize(value); break;
                        case "Height": runtimeBorder.Height = ParseSize(value); break;
                        case "Margin": runtimeBorder.Margin = ParseRuntimeThicknessProperty(property); break;
                        case "HorizontalAlignment": runtimeBorder.HorizontalAlignment = Enum.Parse<WclHorizontalAlignment>(value, true); break;
                        case "VerticalAlignment": runtimeBorder.VerticalAlignment = Enum.Parse<WclVerticalAlignment>(value, true); break;
                        case "IsEnabled": runtimeBorder.IsEnabled = bool.Parse(value); break;
                        case "Opacity": runtimeBorder.Opacity = double.Parse(value, CultureInfo.InvariantCulture); break;
                        case "Visibility": runtimeBorder.Visibility = Enum.Parse<WclVisibility>(value, true); break;
                        case "Grid.Row" or "Grid.Column" or "Grid.RowSpan" or "Grid.ColumnSpan":
                            // Grid owns attached-property placement; the parent Grid applies it
                            // after the child has been constructed.
                            break;
                        default: throw new WclException($"The WCL Runtime Border does not support property '{property.Name}'.", property.Source);
                    }
                }
                catch (WclException) { throw; }
                catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
                {
                    throw new WclException($"Invalid value '{property.Value}' for property '{property.Name}'.", property.Source, exception);
                }
            }

            if (element.Children.Count == 1)
            {
                var runtimeChild = BuildRuntimeChild(element.Children[0], out var nativeChild);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeChild);
                runtimeBorder.Content = runtimeChild;
            }
            return runtimeBorder;
        }
        if (descriptor.Kind == WclControlKind.ContentPresenter)
        {
            var nativeHost = new Border();
            var runtimePresenter = new WclAvaloniaContentPresenterProxy(nativeHost);
            ApplyElementStyle(runtimePresenter, element);
            if (!string.IsNullOrWhiteSpace(element.Name)) nativeHost.Name = element.Name;
            if (element.Children.Count > 1)
                throw new WclException("ContentPresenter can contain only one child element.", element.Source);
            if (element.Children.Count == 1 && element.FindProperty("Content") is not null)
                throw new WclException("ContentPresenter Content cannot be set both as an attribute and as a child element.", element.Source);

            var dataTemplate = CreateRuntimeDataTemplate(element);
            if (dataTemplate is not null && element.Children.Count == 1)
                throw new WclException("ContentPresenter cannot combine visual child content and ContentTemplate in this WCL subset.", element.Source);
            ApplyRuntimeLeafProperties(runtimePresenter, element);
            if (dataTemplate is not null) runtimePresenter.ContentTemplate = dataTemplate;
            if (element.Children.Count == 1)
            {
                var runtimeChild = BuildRuntimeChild(element.Children[0], out var nativeChild);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeChild);
                runtimePresenter.Content = runtimeChild;
            }
            return runtimePresenter;
        }

        if (descriptor.Kind is not (WclControlKind.Grid or WclControlKind.StackPanel))
            return BuildControl(element, BuildControl);

        var presenter = BuildRuntimePresenter(element, descriptor.Kind);
        ApplyElementStyle(presenter.RuntimeRoot, element);
        if (!string.IsNullOrWhiteSpace(element.Name)) presenter.Name = element.Name;
        ApplyRuntimeFrameworkProperties(presenter.RuntimeRoot, element);
        ApplyProperties(presenter, element);
        WireEvents(presenter, element, descriptor.Kind);
        return presenter;
    }

    private void ApplyRuntimeButtonFlyout(WclAvaloniaButtonProxy button, WclElement element)
    {
        var declarations = element.PropertyElements.Where(item => item.Name == "Flyout").ToArray();
        if (declarations.Length > 1)
            throw new WclException("Button can declare Flyout only once.", element.Source);
        if (declarations.Length == 0) return;

        var declaration = declarations[0];
        if (declaration.Items.Count == 0)
            throw new WclException("Button.Flyout must contain at least one menu entry.", declaration.Source);

        var menu = new StackPanel { Spacing = 2 };
        foreach (var item in declaration.Items)
            menu.Children.Add(BuildRuntimeFlyoutItem(item, 0));
        ConfigureRadioMenuGroups(menu.Children.OfType<MenuItem>());

        button.NativeControl.Flyout = new Flyout { Content = menu };
    }

    private Control BuildRuntimeFlyoutItem(WclElement item, int depth)
    {
        const int maxSubmenuDepth = 8;
        if (depth > maxSubmenuDepth)
            throw new WclException($"MenuFlyoutSubItem nesting cannot exceed {maxSubmenuDepth} levels.", item.Source);

        var descriptor = WclCompatibilityRegistry.Resolve(item);
        var acceleratorDeclarations = item.PropertyElements.Where(property => property.Name == "KeyboardAccelerators").ToArray();
        if (item.PropertyElements.Any(property => property.Name != "KeyboardAccelerators"))
            throw new WclException("Menu flyout entries support only the KeyboardAccelerators property element.", item.Source);
        if (acceleratorDeclarations.Length > 1)
            throw new WclException($"{item.TypeName}.KeyboardAccelerators can be declared only once.", acceleratorDeclarations[1].Source);

        if (descriptor.Kind == WclControlKind.MenuFlyoutSeparator)
        {
            if (item.Properties.Count != 0 || item.Events.Count != 0 || item.Children.Count != 0)
                throw new WclException("MenuFlyoutSeparator does not accept properties, children or events.", item.Source);
            return new Wcl.Controls.WclMenuFlyoutSeparator();
        }

        var isToggleItem = descriptor.Kind == WclControlKind.ToggleMenuFlyoutItem;
        var isRadioItem = descriptor.Kind == WclControlKind.RadioMenuFlyoutItem;
        var isSubItem = descriptor.Kind == WclControlKind.MenuFlyoutSubItem;
        if (descriptor.Kind != WclControlKind.MenuFlyoutItem && !isToggleItem && !isRadioItem && !isSubItem)
            throw new WclException("Flyouts can contain only MenuFlyoutItem, ToggleMenuFlyoutItem, RadioMenuFlyoutItem, MenuFlyoutSubItem and MenuFlyoutSeparator elements.", item.Source);
        if (!isSubItem && item.Children.Count != 0)
            throw new WclException($"{item.TypeName} cannot contain child elements.", item.Source);
        if (isSubItem && item.Children.Count == 0)
            throw new WclException("MenuFlyoutSubItem must contain at least one menu entry.", item.Source);
        if (item.Events.Count > 1)
            throw new WclException($"{item.TypeName} can declare at most one event.", item.Source);

        var text = item.FindProperty("Text")
            ?? throw new WclException($"{item.TypeName} requires a Text attribute.", item.Source);
        if (text.BindingReference is not null || text.StaticResourceReference is not null || text.DynamicResourceReference is not null)
            throw new WclException($"{item.TypeName} Text must be a literal string in this WCL subset.", text.Source);

        MenuItem nativeItem = isSubItem
            ? new Wcl.Controls.WclMenuFlyoutSubItem()
            : isToggleItem
                ? new Wcl.Controls.WclToggleMenuFlyoutItem()
                : isRadioItem
                    ? new Wcl.Controls.WclRadioMenuFlyoutItem()
                    : new Wcl.Controls.WclMenuFlyoutItem();
        var icon = item.FindProperty("Icon");
        if (icon is not null && (icon.BindingReference is not null || icon.StaticResourceReference is not null || icon.DynamicResourceReference is not null))
            throw new WclException($"{item.TypeName} Icon must be a literal text glyph in this WCL subset.", icon.Source);
        if (icon is null)
        {
            nativeItem.Header = text.Value;
        }
        else
        {
            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(new TextBlock
            {
                Text = icon.Value,
                MinWidth = 18,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Classes = { "wcl-menu-flyout-icon" }
            });
            header.Children.Add(new TextBlock
            {
                Text = text.Value,
                VerticalAlignment = VerticalAlignment.Center
            });
            nativeItem.Header = header;
        }

        if (item.FindProperty("IsEnabled") is { } enabled)
        {
            if (!bool.TryParse(enabled.Value, out var isEnabled))
                throw new WclException($"{item.TypeName} IsEnabled must be a Boolean.", enabled.Source);
            nativeItem.IsEnabled = isEnabled;
        }
        KeyGesture? firstAcceleratorGesture = null;
        foreach (var declaration in acceleratorDeclarations)
        {
            if (declaration.Items.Count == 0)
                throw new WclException("KeyboardAccelerators must contain at least one KeyboardAccelerator.", declaration.Source);
            foreach (var accelerator in declaration.Items)
            {
                if (accelerator.TypeName != "KeyboardAccelerator" || accelerator.NamespaceUri != "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
                    throw new WclException("KeyboardAccelerators may contain only KeyboardAccelerator elements.", accelerator.Source);
                if (accelerator.Children.Count != 0 || accelerator.PropertyElements.Count != 0 || accelerator.Events.Count != 0)
                    throw new WclException("KeyboardAccelerator must be an empty element without events or property elements.", accelerator.Source);
                if (accelerator.Properties.Any(property => property.Name is not ("Key" or "Modifiers")))
                    throw new WclException("KeyboardAccelerator supports only Key and Modifiers attributes.", accelerator.Source);
                var key = accelerator.FindProperty("Key")
                    ?? throw new WclException("KeyboardAccelerator requires a Key attribute.", accelerator.Source);
                if (key.BindingReference is not null || key.StaticResourceReference is not null || key.DynamicResourceReference is not null)
                    throw new WclException("KeyboardAccelerator Key must be a literal value.", key.Source);
                var modifierText = accelerator.FindProperty("Modifiers");
                if (modifierText is not null && (modifierText.BindingReference is not null || modifierText.StaticResourceReference is not null || modifierText.DynamicResourceReference is not null))
                    throw new WclException("KeyboardAccelerator Modifiers must be a literal value.", modifierText.Source);
                var gestureText = BuildKeyboardGestureText(key.Value, modifierText?.Value, accelerator.Source);
                try
                {
                    var gesture = KeyGesture.Parse(gestureText);
                    firstAcceleratorGesture ??= gesture;
                    pendingKeyboardAccelerators.Add((gesture, nativeItem, accelerator.Source));
                }
                catch (FormatException exception)
                {
                    throw new WclException($"KeyboardAccelerator is invalid: {exception.Message}", accelerator.Source);
                }
            }
        }
        if (firstAcceleratorGesture is not null && item.FindProperty("KeyboardAcceleratorTextOverride") is null)
            nativeItem.InputGesture = firstAcceleratorGesture;
        if (item.FindProperty("KeyboardAcceleratorTextOverride") is { } acceleratorText)
        {
            if (acceleratorText.BindingReference is not null || acceleratorText.StaticResourceReference is not null || acceleratorText.DynamicResourceReference is not null)
                throw new WclException($"{item.TypeName} KeyboardAcceleratorTextOverride must be a literal string in this WCL subset.", acceleratorText.Source);
            try
            {
                nativeItem.InputGesture = KeyGesture.Parse(acceleratorText.Value);
            }
            catch (FormatException exception)
            {
                throw new WclException($"{item.TypeName} KeyboardAcceleratorTextOverride is not a valid key gesture: {exception.Message}", acceleratorText.Source);
            }
        }
        if ((isToggleItem || isRadioItem) && item.FindProperty("IsChecked") is { } checkedProperty)
        {
            if (!bool.TryParse(checkedProperty.Value, out var isChecked))
                throw new WclException($"{item.TypeName} IsChecked must be a Boolean.", checkedProperty.Source);
            nativeItem.IsChecked = isChecked;
        }
        if (isRadioItem && item.FindProperty("GroupName") is { } groupName)
        {
            if (groupName.BindingReference is not null || groupName.StaticResourceReference is not null || groupName.DynamicResourceReference is not null)
                throw new WclException("RadioMenuFlyoutItem GroupName must be a literal string in this WCL subset.", groupName.Source);
            nativeItem.GroupName = groupName.Value;
        }
        foreach (var xamlEvent in item.Events)
        {
            if (!allowDocumentEvents) continue;
            if (xamlEvent.Name != "Click")
                throw new WclException($"Event '{xamlEvent.Name}' is not supported on {item.TypeName}.", xamlEvent.Source);
            if (eventHandlerResolver is null)
                throw new WclException($"Click handler '{xamlEvent.HandlerName}' requires an event resolver.", xamlEvent.Source);
            var handler = eventHandlerResolver.ResolveClick(xamlEvent.HandlerName, item);
            nativeItem.Click += (_, args) => handler(nativeItem, args);
        }

        if (isSubItem)
        {
            foreach (var child in item.Children)
                nativeItem.Items.Add(BuildRuntimeFlyoutItem(child, depth + 1));
            ConfigureRadioMenuGroups(nativeItem.Items.OfType<MenuItem>());
        }
        return nativeItem;
    }


    private static string BuildKeyboardGestureText(string key, string? modifiers, WclSourceLocation source)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new WclException("KeyboardAccelerator Key must be non-empty.", source);
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(modifiers))
        {
            foreach (var modifier in modifiers.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var normalized = modifier switch
                {
                    "Control" => "Ctrl",
                    "Menu" => "Alt",
                    "Windows" => "Meta",
                    "Shift" => "Shift",
                    _ => throw new WclException($"KeyboardAccelerator modifier '{modifier}' is not supported.", source)
                };
                if (parts.Contains(normalized, StringComparer.Ordinal))
                    throw new WclException($"KeyboardAccelerator modifier '{modifier}' is duplicated.", source);
                parts.Add(normalized);
            }
        }
        parts.Add(key.Trim());
        return string.Join("+", parts);
    }

    private void RegisterKeyboardAccelerators(Window window)
    {
        var duplicate = pendingKeyboardAccelerators
            .GroupBy(entry => (entry.Gesture.Key, entry.Gesture.KeyModifiers))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            var second = duplicate.Skip(1).First();
            throw new WclException($"Keyboard accelerator '{second.Gesture}' is assigned to more than one menu item in this Window.", second.Source);
        }

        if (pendingKeyboardAccelerators.Count == 0)
            return;

        var accelerators = pendingKeyboardAccelerators.ToArray();
        window.KeyDown += (_, args) =>
        {
            var match = accelerators.FirstOrDefault(entry =>
                entry.Gesture.Key == args.Key && entry.Gesture.KeyModifiers == args.KeyModifiers);
            if (match.Item is null || !match.Item.IsEffectivelyEnabled)
                return;
            args.Handled = true;
            match.Item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        };
    }

    private static void ConfigureRadioMenuGroups(IEnumerable<MenuItem> items)
    {
        var radioItems = items.OfType<Wcl.Controls.WclRadioMenuFlyoutItem>().ToArray();
        foreach (var radioItem in radioItems)
        {
            radioItem.Click += (_, _) =>
            {
                foreach (var sibling in radioItems)
                {
                    if (!ReferenceEquals(sibling, radioItem) &&
                        string.Equals(sibling.GroupName, radioItem.GroupName, StringComparison.Ordinal))
                        sibling.IsChecked = false;
                }
                radioItem.IsChecked = true;
            };
        }
    }

    private static IReadOnlyList<WclListViewItemData> ParseRuntimeListViewItems(WclElement listView)
    {
        var items = new List<WclListViewItemData>(listView.Children.Count);
        foreach (var child in listView.Children)
        {
            var descriptor = WclCompatibilityRegistry.Resolve(child);
            if (descriptor.Kind != WclControlKind.ListViewItem)
                throw new WclException("ListView can contain only ListViewItem elements in this WCL subset.", child.Source);
            if (child.Children.Count != 0 || child.PropertyElements.Count != 0 || child.Events.Count != 0)
                throw new WclException("ListViewItem must be a leaf without property elements or events.", child.Source);
            var content = child.FindProperty("Content")
                ?? throw new WclException("ListViewItem requires a Content attribute in this WCL subset.", child.Source);
            if (content.BindingReference is not null || content.StaticResourceReference is not null || content.DynamicResourceReference is not null)
                throw new WclException("ListViewItem Content must be a literal string in this WCL subset.", content.Source);
            var isEnabled = true;
            if (child.FindProperty("IsEnabled") is { } enabledProperty && !bool.TryParse(enabledProperty.Value, out isEnabled))
                throw new WclException("ListViewItem IsEnabled must be a Boolean.", enabledProperty.Source);
            items.Add(new WclListViewItemData(content.Value, isEnabled));
        }
        return items.AsReadOnly();
    }

    private static IReadOnlyList<WclItemsControlItem> ParseRuntimeItemsControlItems(WclElement itemsControl)
    {
        var items = new List<WclItemsControlItem>(itemsControl.Children.Count);
        foreach (var child in itemsControl.Children)
        {
            var descriptor = WclCompatibilityRegistry.Resolve(child);
            if (descriptor.Kind != WclControlKind.TextBlock)
                throw new WclException("ItemsControl can contain only TextBlock items in this WCL subset.", child.Source);
            if (child.Children.Count != 0 || child.PropertyElements.Count != 0 || child.Events.Count != 0)
                throw new WclException("ItemsControl TextBlock items must be leaves without property elements or events.", child.Source);
            var unsupported = child.Properties.FirstOrDefault(property => property.Name != "Text");
            if (unsupported is not null)
                throw new WclException($"ItemsControl TextBlock item property '{unsupported.Name}' is not supported in this WCL subset.", unsupported.Source);
            var text = child.FindProperty("Text")
                ?? throw new WclException("ItemsControl TextBlock items require a literal Text attribute.", child.Source);
            if (text.BindingReference is not null || text.StaticResourceReference is not null || text.DynamicResourceReference is not null)
                throw new WclException("ItemsControl TextBlock item text must be a literal string in this WCL subset.", text.Source);
            items.Add(new WclItemsControlItem(text.Value));
        }
        return items.AsReadOnly();
    }

    private static IReadOnlyList<WclComboBoxItemData> ParseRuntimeComboBoxItems(WclElement comboBox)
    {
        if (comboBox.FindProperty("Content") is not null)
            throw new WclException("ComboBox does not accept a Content attribute; declare ComboBoxItem children.", comboBox.FindProperty("Content")!.Source);

        var items = new List<WclComboBoxItemData>(comboBox.Children.Count);
        foreach (var child in comboBox.Children)
        {
            var descriptor = WclCompatibilityRegistry.Resolve(child);
            if (descriptor.Kind != WclControlKind.ComboBoxItem)
                throw new WclException("ComboBox can contain only ComboBoxItem elements in this WCL subset.", child.Source);
            if (child.Children.Count != 0 || child.PropertyElements.Count != 0 || child.Events.Count != 0)
                throw new WclException("ComboBoxItem must be a leaf with no property elements or events.", child.Source);
            var content = child.FindProperty("Content")
                ?? throw new WclException("ComboBoxItem requires a Content attribute in this WCL subset.", child.Source);
            if (content.BindingReference is not null || content.StaticResourceReference is not null || content.DynamicResourceReference is not null)
                throw new WclException("ComboBoxItem Content must be a literal string in this WCL subset.", content.Source);
            var enabled = true;
            if (child.FindProperty("IsEnabled") is { } isEnabled && !bool.TryParse(isEnabled.Value, out enabled))
                throw new WclException("ComboBoxItem IsEnabled must be a Boolean.", isEnabled.Source);
            items.Add(new WclComboBoxItemData(content.Value, enabled));
        }
        return items.AsReadOnly();
    }

    private WclAvaloniaPresenter BuildRuntimePresenter(WclElement element, WclControlKind kind)
    {
        WclPanel runtimeRoot = kind switch
        {
            WclControlKind.Grid => new WclGrid(),
            WclControlKind.StackPanel => new WclStackPanel(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        if (runtimeRoot is WclGrid grid)
            ApplyRuntimeGridDefinitions(grid, element);

        var nativeControls = new List<Control>();
        foreach (var childElement in element.Children)
        {
            if (kind != WclControlKind.Grid)
                RejectGridAttachedPropertiesOutsideGrid(childElement, element.TypeName);

            var builtChild = BuildRuntimeControl(childElement);
            var nativeControl = GetNativeControl(builtChild);
            FrameworkElement runtimeChild = builtChild switch
            {
                WclAvaloniaPresenter nestedPresenter => nestedPresenter.RuntimeRoot,
                IWclAvaloniaRuntimeControl runtimeControl => (FrameworkElement)runtimeControl,
                _ => new WclAvaloniaElementProxy(nativeControl)
            };
            WclAvaloniaControlSync.RegisterNativeControl(runtimeChild, nativeControl);
            nativeControls.Add(nativeControl);

            if (runtimeRoot is WclGrid)
            {
                runtimeChild.SetValue(WclGridProperties.RowProperty, ReadGridIndex(childElement, "Grid.Row", 0));
                runtimeChild.SetValue(WclGridProperties.ColumnProperty, ReadGridIndex(childElement, "Grid.Column", 0));
                runtimeChild.SetValue(WclGridProperties.RowSpanProperty, ReadGridIndex(childElement, "Grid.RowSpan", 1));
                runtimeChild.SetValue(WclGridProperties.ColumnSpanProperty, ReadGridIndex(childElement, "Grid.ColumnSpan", 1));
            }
            runtimeRoot.AddChild(runtimeChild);
        }

        var presenter = new WclAvaloniaPresenter(runtimeRoot, nativeControls);
        WclAvaloniaControlSync.RegisterNativeControl(runtimeRoot, presenter);
        return presenter;
    }

    private static FrameworkElement? GetRuntimeElement(object builtControl) => builtControl switch
    {
        WclAvaloniaPresenter presenter => presenter.RuntimeRoot,
        FrameworkElement frameworkElement => frameworkElement,
        _ => null
    };

    private WclDataTemplate? CreateRuntimeDataTemplate(WclElement owner, string propertyName = "ContentTemplate")
    {
        var declarations = owner.PropertyElements.Where(property => property.Name == propertyName).ToArray();
        if (declarations.Length == 0) return null;
        if (declarations.Length != 1)
            throw new WclException($"{propertyName} requires exactly one supported DataTemplate.", owner.Source);
        var declaration = declarations[0]!;
        if (declaration.DataTemplate is null)
            throw new WclException($"{propertyName} requires exactly one supported DataTemplate.", declaration.Source);

        var visualRoots = declaration.DataTemplate.VisualRoots;
        var visualRoot = visualRoots.Count == 1 ? visualRoots[0] : new WclElement(
            "StackPanel", visualRoots[0].NamespaceUri, null, Array.Empty<WclProperty>(),
            Array.Empty<WclEvent>(), visualRoots, declaration.DataTemplate.Source);
        var inheritedScopes = resourceScopes.ToArray();
        return new WclDataTemplate(content =>
        {
            var bindingStart = pendingDynamicResourceBindings.Count;
            var oneTimeBindingStart = pendingOneTimeBindings.Count;
            var pushedScopes = 0;
            try
            {
                for (var index = inheritedScopes.Length - 1; index >= 0; index--)
                {
                    resourceScopes.Push(inheritedScopes[index]);
                    pushedScopes++;
                }
                bindingNameScopes.Push(new WclNameScope());
                object built;
                try { built = BuildRuntimeControl(visualRoot); }
                finally { bindingNameScopes.Pop(); }
                var runtimeRoot = GetRuntimeElement(built)
                    ?? throw new WclException("The DataTemplate visual root did not produce a WCL FrameworkElement.", visualRoot.Source);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeRoot, GetNativeControl(built));
                runtimeRoot.DataContext = content;
                DeferDynamicResourceBindingsUntilParented(runtimeRoot, bindingStart);
                DeferOneTimeBindingsUntilParented(runtimeRoot, oneTimeBindingStart);
                return runtimeRoot;
            }
            finally
            {
                while (pushedScopes > 0) { resourceScopes.Pop(); pushedScopes--; }
            }
        });
    }

    private WclControlTemplate? CreateRuntimeControlTemplate(WclElement owner)
    {
        var declarations = owner.PropertyElements.Where(property => property.Name == "Template").ToArray();
        if (declarations.Length == 0) return null;
        if (declarations.Length != 1)
            throw new WclException("Template requires exactly one supported ControlTemplate.", owner.Source);
        var declaration = declarations[0]!;
        if (declaration.ControlTemplate is null)
            throw new WclException("Template requires exactly one supported ControlTemplate.", declaration.Source);

        var visualRoot = declaration.ControlTemplate.VisualRoot;
        ValidateTemplateNames(visualRoot);
        var inheritedScopes = resourceScopes.ToArray();
        return new WclControlTemplate(templatedParent =>
        {
            var bindingStart = pendingDynamicResourceBindings.Count;
            var oneTimeBindingStart = pendingOneTimeBindings.Count;
            var pushedScopes = 0;
            templateParents.Push(templatedParent);
            try
            {
                for (var index = inheritedScopes.Length - 1; index >= 0; index--)
                {
                    resourceScopes.Push(inheritedScopes[index]);
                    pushedScopes++;
                }
                bindingNameScopes.Push(new WclNameScope());
                object built;
                try { built = BuildRuntimeControl(visualRoot); }
                finally { bindingNameScopes.Pop(); }
                var runtimeRoot = GetRuntimeElement(built)
                    ?? throw new WclException("The ControlTemplate visual root did not produce a WCL FrameworkElement.", visualRoot.Source);
                WclAvaloniaControlSync.RegisterNativeControl(runtimeRoot, GetNativeControl(built));
                ApplyRuntimeVisualStateGroups(runtimeRoot, visualRoot);
                DeferDynamicResourceBindingsUntilParented(runtimeRoot, bindingStart);
                DeferOneTimeBindingsUntilParented(runtimeRoot, oneTimeBindingStart);
                return runtimeRoot;
            }
            finally
            {
                templateParents.Pop();
                while (pushedScopes > 0) { resourceScopes.Pop(); pushedScopes--; }
            }
        });
    }


    private void DeferOneTimeBindingsUntilParented(FrameworkElement runtimeRoot, int bindingStart)
    {
        var count = pendingOneTimeBindings.Count - bindingStart;
        if (count <= 0) return;
        var bindings = pendingOneTimeBindings.GetRange(bindingStart, count);
        pendingOneTimeBindings.RemoveRange(bindingStart, count);
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            if (runtimeRoot.Parent is null) return;
            runtimeRoot.VisualTreeChanged -= handler;
            try
            {
                foreach (var bind in bindings) bind();
            }
            catch
            {
                runtimeRoot.DisposeBindings();
                throw;
            }
        };
        runtimeRoot.VisualTreeChanged += handler;
        if (runtimeRoot.Parent is not null)
            handler(runtimeRoot, EventArgs.Empty);
    }

    private void DeferDynamicResourceBindingsUntilParented(FrameworkElement runtimeRoot, int bindingStart)
    {
        var count = pendingDynamicResourceBindings.Count - bindingStart;
        if (count <= 0) return;
        var bindings = pendingDynamicResourceBindings.GetRange(bindingStart, count);
        pendingDynamicResourceBindings.RemoveRange(bindingStart, count);
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            if (runtimeRoot.Parent is null) return;
            runtimeRoot.VisualTreeChanged -= handler;
            try
            {
                foreach (var bind in bindings) bind();
            }
            catch
            {
                runtimeRoot.DisposeBindings();
                throw;
            }
        };
        runtimeRoot.VisualTreeChanged += handler;
        // A template host may have parented the root before the subscription was attached.
        if (runtimeRoot.Parent is not null)
            handler(runtimeRoot, EventArgs.Empty);
    }

    private static void ApplyRuntimeVisualStateGroups(UIElement root, WclElement definition)
    {
        if (definition.VisualStateGroups is not { } groupsDefinition)
            return;

        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        var transitionsByTarget = new Dictionary<(Control Target, AvaloniaProperty Property), TransitionBase>();
        foreach (var groupDefinition in groupsDefinition.Groups)
        {
            var group = new WclVisualStateGroup(groupDefinition.Name)
            {
                GeneratedDuration = groupDefinition.GeneratedDuration
            };
            foreach (var stateDefinition in groupDefinition.States)
            {
                var state = new WclVisualState(stateDefinition.Name);
                foreach (var setterDefinition in stateDefinition.Setters)
                    state.AddSetter(CreateRuntimeVisualStateSetter(setterDefinition));
                group.AddState(state);
            }
            groups.Add(group);
            if (group.GeneratedDuration is { } duration)
            {
                var transitionTargets = groupDefinition.States
                    .SelectMany(state => state.Setters)
                    .Select(setter => (setter.Target[..setter.Target.LastIndexOf('.')], setter.Target[(setter.Target.LastIndexOf('.') + 1)..]))
                    .Where(item => item.Item2 is "Opacity" or "Width" or "Height" or "Margin" or "Padding")
                    .Distinct();
                foreach (var (targetName, propertyName) in transitionTargets)
                {
                    var target = FindRuntimeNamedElement(root, targetName);
                    if (target is null || WclAvaloniaControlSync.GetNativeContent(target) is not Control nativeTarget)
                        throw new WclException($"Visual-transition target '{targetName}' was not found or has no Avalonia control.", groupDefinition.Source);
                    var transition = CreateAvaloniaTransition(nativeTarget, propertyName, duration);
                    if (transition is null)
                        continue;
                    var property = transition.Property ??
                        throw new WclException($"Visual-transition target '{targetName}' does not expose a transition property.", groupDefinition.Source);
                    var key = (nativeTarget, property);
                    if (!transitionsByTarget.TryGetValue(key, out var sharedTransition))
                    {
                        sharedTransition = transition;
                        transitionsByTarget.Add(key, sharedTransition);
                        nativeTarget.Transitions ??= new Transitions();
                        nativeTarget.Transitions.Add(sharedTransition);
                    }

                    // Avalonia permits one transition per property. Each WCL group
                    // selects its own duration immediately before applying its setters.
                    var groupTransition = sharedTransition;
                    group.CurrentStateChanging += (_, _) => groupTransition.Duration = duration;
                }
            }
        }
    }

    private static TransitionBase? CreateAvaloniaTransition(Control target, string propertyName, TimeSpan duration)
    {
        return propertyName switch
        {
            "Opacity" => new DoubleTransition { Property = global::Avalonia.Visual.OpacityProperty, Duration = duration },
            "Width" => new DoubleTransition { Property = Layoutable.WidthProperty, Duration = duration },
            "Height" => new DoubleTransition { Property = Layoutable.HeightProperty, Duration = duration },
            "Margin" => new ThicknessTransition { Property = Layoutable.MarginProperty, Duration = duration },
            "Padding" when target is Decorator => new ThicknessTransition { Property = Decorator.PaddingProperty, Duration = duration },
            "Padding" when target is TemplatedControl => new ThicknessTransition { Property = TemplatedControl.PaddingProperty, Duration = duration },
            "Padding" => null,
            _ => null
        };
    }

    private static UIElement? FindRuntimeNamedElement(UIElement root, string name)
    {
        if (root is FrameworkElement element && string.Equals(element.Name, name, StringComparison.Ordinal))
            return root;
        foreach (var child in root.VisualChildren)
            if (FindRuntimeNamedElement(child, name) is { } found)
                return found;
        return null;
    }

    private static WclVisualStateSetter CreateRuntimeVisualStateSetter(
        WclVisualStateSetterDefinition definition)
    {
        var separator = definition.Target.LastIndexOf('.');
        var targetName = definition.Target[..separator];
        var propertyName = definition.Target[(separator + 1)..];
        try
        {
            return propertyName switch
            {
                "Width" => WclVisualStateManager.Setter<FrameworkElement, double>(
                    targetName, FrameworkElement.WidthProperty, ParseSetterSize(definition)),
                "Height" => WclVisualStateManager.Setter<FrameworkElement, double>(
                    targetName, FrameworkElement.HeightProperty, ParseSetterSize(definition)),
                "Margin" => WclVisualStateManager.Setter<FrameworkElement, WclThickness>(
                    targetName, FrameworkElement.MarginProperty, ParseSetterThickness(definition)),
                "HorizontalAlignment" => WclVisualStateManager.Setter<FrameworkElement, WclHorizontalAlignment>(
                    targetName, FrameworkElement.HorizontalAlignmentProperty,
                    Enum.Parse<WclHorizontalAlignment>(definition.Value, true)),
                "VerticalAlignment" => WclVisualStateManager.Setter<FrameworkElement, WclVerticalAlignment>(
                    targetName, FrameworkElement.VerticalAlignmentProperty,
                    Enum.Parse<WclVerticalAlignment>(definition.Value, true)),
                "Visibility" => WclVisualStateManager.Setter<FrameworkElement, WclVisibility>(
                    targetName, FrameworkElement.VisibilityProperty,
                    Enum.Parse<WclVisibility>(definition.Value, true)),
                "IsEnabled" => WclVisualStateManager.Setter<FrameworkElement, bool>(
                    targetName, FrameworkElement.IsEnabledProperty, bool.Parse(definition.Value)),
                "Opacity" => WclVisualStateManager.Setter<FrameworkElement, double>(
                    targetName, FrameworkElement.OpacityProperty, ParseSetterDouble(definition)),
                "Text" => WclVisualStateManager.Setter<WclTextBlock, string>(
                    targetName, WclTextBlock.TextProperty, definition.Value),
                "Padding" => CreatePaddingSetter(targetName, definition),
                _ => throw new WclException(
                    $"Visual-state Setter property '{propertyName}' is not supported in this WCL subset.",
                    definition.Source)
            };
        }
        catch (WclException)
        {
            throw;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException(
                $"Invalid value '{definition.Value}' for visual-state Setter target '{definition.Target}'.",
                definition.Source,
                exception);
        }
    }

    private static WclVisualStateSetter CreatePaddingSetter(string targetName, WclVisualStateSetterDefinition definition)
    {
        var value = ParseSetterThickness(definition);
        return WclVisualStateManager.Setter<WclContentControl, WclThickness>(
            targetName, WclContentControl.PaddingProperty, value);
    }

    private static double ParseSetterDouble(WclVisualStateSetterDefinition definition)
    {
        if (!double.TryParse(definition.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value))
            throw new FormatException("Value must be a finite number.");
        return value;
    }

    private static double ParseSetterSize(WclVisualStateSetterDefinition definition)
    {
        if (string.Equals(definition.Value, "Auto", StringComparison.OrdinalIgnoreCase))
            return double.NaN;
        var value = ParseSetterDouble(definition);
        if (value < 0)
            throw new FormatException("Size cannot be negative.");
        return value;
    }

    private static WclThickness ParseSetterThickness(WclVisualStateSetterDefinition definition)
    {
        var value = ParseThickness(definition.Value, definition.Source);
        return new WclThickness(value.Left, value.Top, value.Right, value.Bottom);
    }

    private static void ValidateTemplateNames(WclElement root)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var stateNames = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<WclElement>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!string.IsNullOrWhiteSpace(current.Name) && !names.Add(current.Name))
                throw new WclException(
                    $"The ControlTemplate contains duplicate name '{current.Name}'. Names must be unique within one template instance.",
                    current.Source);

            if (current.VisualStateGroups is { } groups)
            {
                foreach (var state in groups.Groups.SelectMany(group => group.States))
                {
                    if (!stateNames.Add(state.Name))
                        throw new WclException(
                            $"Visual state '{state.Name}' is duplicated in the ControlTemplate.",
                            state.Source);
                }
            }

            for (var index = current.Children.Count - 1; index >= 0; index--)
                pending.Push(current.Children[index]);
        }
    }

    private FrameworkElement BuildRuntimeChild(WclElement element, out Control nativeControl)
    {
        var builtChild = BuildRuntimeControl(element);
        nativeControl = GetNativeControl(builtChild);
        return builtChild switch
        {
            WclAvaloniaPresenter nestedPresenter => nestedPresenter.RuntimeRoot,
            FrameworkElement frameworkElement => frameworkElement,
            _ => new WclAvaloniaElementProxy(nativeControl)
        };
    }

    private static Control GetNativeControl(object builtControl) => builtControl switch
    {
        IWclAvaloniaRuntimeControl runtimeControl => runtimeControl.NativeControl,
        Control control => control,
        _ => throw new InvalidOperationException($"Unsupported runtime control object '{builtControl.GetType().FullName}'.")
    };

    private bool TryApplyRuntimeTemplateBinding(FrameworkElement runtimeElement, WclElement element, WclProperty property)
    {
        if (property.TemplateBindingReference is not { } templateBinding)
            return false;

        if (templateParents.Count == 0)
            throw new WclException("TemplateBinding can be used only inside a ControlTemplate.", property.Source);

        var templatedParent = templateParents.Peek();
        if (property.Name != templateBinding.Path)
            throw new WclException(
                $"TemplateBinding path '{templateBinding.Path}' must match target property '{property.Name}' in this WCL subset.",
                property.Source);

        switch (property.Name)
        {
            case "Content" when runtimeElement is WclContentPresenter contentPresenter:
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => contentPresenter.Content = value);
                return true;
            case "Padding" when runtimeElement is WclContentControl contentControl:
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => contentControl.Padding = (WclThickness)value!);
                return true;
            case "Width":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Width = (double)value!);
                return true;
            case "Height":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Height = (double)value!);
                return true;
            case "Margin":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Margin = (WclThickness)value!);
                return true;
            case "HorizontalAlignment":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.HorizontalAlignment = (WclHorizontalAlignment)value!);
                return true;
            case "VerticalAlignment":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.VerticalAlignment = (WclVerticalAlignment)value!);
                return true;
            case "Visibility":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Visibility = (WclVisibility)value!);
                return true;
            case "IsEnabled":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.IsEnabled = (bool)value!);
                return true;
            case "Opacity":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Opacity = (double)value!);
                return true;
            case "Focusable":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.Focusable = (bool?)value);
                return true;
            case "TabIndex":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.TabIndex = (int?)value);
                return true;
            case "AutomationProperties.Name":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.AutomationName = (string?)value);
                return true;
            case "AutomationProperties.HelpText":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.AutomationHelpText = (string?)value);
                return true;
            case "AutomationProperties.AutomationId":
                _ = WclTemplateBindingExpression.Bind(templatedParent, runtimeElement, templateBinding.Path,
                    value => runtimeElement.AutomationId = (string?)value);
                return true;
            default:
                throw new WclException(
                    $"TemplateBinding '{templateBinding.Path}' is not supported for property '{property.Name}' on '{element.TypeName}'.",
                    property.Source);
        }
    }

    private static bool SupportsTwoWayBindingTarget(FrameworkElement target, string propertyName) =>
        (propertyName == "Text" && target is Wcl.Runtime.WclTextBox) ||
        (propertyName == "IsChecked" && target is Wcl.Runtime.WclCheckBox) ||
        (propertyName == "SelectedIndex" && target is Wcl.Runtime.WclComboBox) ||
        (propertyName == "SelectedIndex" && target is Wcl.Runtime.WclListView);

    private void BindRuntimeValue(
        FrameworkElement runtimeElement,
        WclProperty property,
        WclBindingReference binding,
        Action<object?> apply)
    {
        if (binding.Mode == WclBindingMode.TwoWay && !SupportsTwoWayBindingTarget(runtimeElement, property.Name))
            throw new WclException($"TwoWay binding is not supported for target property '{property.Name}' on '{runtimeElement.GetType().Name}'.", property.Source);

        WclNameScope? nameScope = null;
        if (binding.ElementName is { } elementName && !bindingNameScopes.TryPeek(out nameScope))
            throw new WclException("ElementName binding requires an active XAML namescope.", property.Source);

        void CreateBinding()
        {
            var twoWay = binding.Mode == WclBindingMode.TwoWay;
            var oneTime = binding.Mode == WclBindingMode.OneTime;
            Func<System.Reflection.PropertyInfo, bool>? propertyAccessPolicy = restrictBindingProperties
                ? property => Attribute.IsDefined(property, typeof(WclBindingAccessibleAttribute), inherit: true)
                : null;
            if (binding.ElementName is { } name)
            {
                _ = WclBindingExpression.BindElementName(runtimeElement, nameScope!, name, binding.Path, apply,
                    binding.FallbackValue, binding.HasFallbackValue, binding.TargetNullValue, binding.HasTargetNullValue,
                    twoWay, oneTime, twoWay ? property.Name : null, propertyAccessPolicy);
            }
            else if (binding.AncestorType is { } ancestorType)
            {
                _ = WclBindingExpression.BindRelativeSource(runtimeElement, ancestorType, binding.AncestorLevel, binding.Path, apply,
                    binding.FallbackValue, binding.HasFallbackValue, binding.TargetNullValue, binding.HasTargetNullValue,
                    twoWay, oneTime, twoWay ? property.Name : null, propertyAccessPolicy);
            }
            else
            {
                _ = WclBindingExpression.Bind(runtimeElement, binding.Path, apply,
                    binding.FallbackValue, binding.HasFallbackValue, binding.TargetNullValue, binding.HasTargetNullValue,
                    twoWay, oneTime, twoWay ? property.Name : null, propertyAccessPolicy);
            }
        }

        if (binding.Mode == WclBindingMode.OneTime)
            pendingOneTimeBindings.Add(CreateBinding);
        else
            CreateBinding();
    }

    private void ApplyRuntimeFrameworkBinding(FrameworkElement runtimeElement, WclElement element, WclProperty property)
    {
        var binding = property.BindingReference ?? throw new InvalidOperationException("Binding reference is missing.");
        Action<object?> apply = property.Name switch
        {
            "Width" => x => runtimeElement.Width = BindingSize(x, property),
            "Height" => x => runtimeElement.Height = BindingSize(x, property),
            "Margin" => x => runtimeElement.Margin = BindingThickness(x, property),
            "HorizontalAlignment" => x => runtimeElement.HorizontalAlignment = BindingEnum<WclHorizontalAlignment>(x, property),
            "VerticalAlignment" => x => runtimeElement.VerticalAlignment = BindingEnum<WclVerticalAlignment>(x, property),
            "IsEnabled" => x => runtimeElement.IsEnabled = BindingBoolean(x, property),
            "Opacity" => x => runtimeElement.Opacity = BindingDouble(x, property),
            "Visibility" => x => runtimeElement.Visibility = BindingEnum<WclVisibility>(x, property),
            _ => throw new WclException($"Binding is not supported for property '{property.Name}' on '{element.TypeName}'.", property.Source)
        };
        BindRuntimeValue(runtimeElement, property, binding, apply);
    }

    private void ApplyRuntimeFrameworkProperties(FrameworkElement runtimeElement, WclElement element)
    {
        foreach (var property in element.Properties)
        {
            var value = property.Value.Trim();
            if (property.Name == "Style") continue;
            EnsureStaticResourcePropertySupported(property);
            if (TryQueueDynamicResource(runtimeElement, property))
                continue;
            if (TryApplyRuntimeTemplateBinding(runtimeElement, element, property))
                continue;
            if (TryApplyRuntimeAccessibilityBinding(runtimeElement, property))
                continue;
            if (property.BindingReference is not null)
            {
                ApplyRuntimeFrameworkBinding(runtimeElement, element, property);
                continue;
            }
            try
            {
                switch (property.Name)
                {
                    case "Width": runtimeElement.Width = ParseSizeProperty(property); break;
                    case "Height": runtimeElement.Height = ParseSizeProperty(property); break;
                    case "Margin": runtimeElement.Margin = ParseRuntimeThicknessProperty(property); break;
                    case "HorizontalAlignment": runtimeElement.HorizontalAlignment = Enum.Parse<WclHorizontalAlignment>(value, true); break;
                    case "VerticalAlignment": runtimeElement.VerticalAlignment = Enum.Parse<WclVerticalAlignment>(value, true); break;
                    case "IsEnabled": runtimeElement.IsEnabled = bool.Parse(value); break;
                    case "Opacity": runtimeElement.Opacity = ParseDoubleProperty(property); break;
                    case "Visibility": runtimeElement.Visibility = Enum.Parse<WclVisibility>(value, true); break;
                }
            }
            catch (WclException) { throw; }
            catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
            {
                throw new WclException($"Invalid value '{property.Value}' for property '{property.Name}'.", property.Source, exception);
            }
        }
    }

    private static double BindingSize(object? value, WclProperty property)
    {
        if (value is null) return double.NaN;
        if (value is double number && (double.IsNaN(number) || double.IsFinite(number))) return number;
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        try { return ParseSize(text); }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        { return double.NaN; }
    }

    private static WclThickness BindingThickness(object? value, WclProperty property)
    {
        if (value is WclThickness thickness) return thickness;
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
        try { return ParseRuntimeThickness(text, property.Source); }
        catch (WclException) { return default; }
    }

    private static double BindingDouble(object? value, WclProperty property)
    {
        try
        {
            var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (double.IsFinite(number)) return number;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException) { }
        return 1d;
    }

    private static int BindingInteger(object? value, WclProperty property)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
            ? index
            : -1;
    }

    private static bool TryBindingBoolean(object? value, out bool result)
    {
        if (value is bool boolean)
        {
            result = boolean;
            return true;
        }
        return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result);
    }

    private static bool TryBindingInteger(object? value, out int result) =>
        int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out result);

    private static bool? BindingNullableBoolean(object? value, WclProperty property)
    {
        if (value is null) return null;
        if (value is bool boolean) return boolean;
        if (bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed)) return parsed;
        throw new WclException($"Binding value for '{property.Name}' must be Boolean or null.", property.Source);
    }

    private static bool BindingBoolean(object? value, WclProperty property)
    {
        if (value is bool boolean) return boolean;
        if (bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed)) return parsed;
        return false;
    }

    private static TEnum BindingEnum<TEnum>(object? value, WclProperty property) where TEnum : struct, Enum
    {
        if (value is TEnum typed) return typed;
        if (Enum.TryParse<TEnum>(Convert.ToString(value, CultureInfo.InvariantCulture), true, out var parsed) && Enum.IsDefined(parsed)) return parsed;
        return default;
    }

    private void ApplyRuntimeLeafProperties(FrameworkElement runtimeElement, WclElement element)
    {
        foreach (var property in element.Properties)
        {
            var value = property.Value.Trim();
            if (property.Name == "Style") continue;
            EnsureStaticResourcePropertySupported(property);
            if (TryQueueDynamicResource(runtimeElement, property))
                continue;
            if (TryApplyRuntimeTemplateBinding(runtimeElement, element, property))
                continue;
            if (TryApplyRuntimeAccessibilityBinding(runtimeElement, property))
                continue;
            if (property.BindingReference is { } binding)
            {
                Action<object?>? apply = property.Name switch
                {
                    "Text" when runtimeElement is WclTextBlock textBlock => x => textBlock.Text = Convert.ToString(x, CultureInfo.InvariantCulture) ?? string.Empty,
                    "Text" when runtimeElement is Wcl.Runtime.WclTextBox textBox => x => textBox.Text = Convert.ToString(x, CultureInfo.InvariantCulture) ?? string.Empty,
                    "TextWrapping" when runtimeElement is WclTextBlock textBlock => x => textBlock.TextWrapping = BindingEnum<WclTextWrapping>(x, property),
                    "TextWrapping" when runtimeElement is Wcl.Runtime.WclTextBox textBox => x => textBox.TextWrapping = BindingEnum<WclTextWrapping>(x, property),
                    "AcceptsReturn" when runtimeElement is Wcl.Runtime.WclTextBox textBox => x => textBox.AcceptsReturn = BindingBoolean(x, property),
                    "Padding" when runtimeElement is Wcl.Runtime.WclButton button => x => button.Padding = BindingThickness(x, property),
                    "Padding" when runtimeElement is Wcl.Runtime.WclTextBox textBox => x => textBox.Padding = BindingThickness(x, property),
                    "HorizontalScrollBarVisibility" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer => x => scrollViewer.HorizontalScrollBarVisibility = BindingEnum<WclScrollBarVisibility>(x, property),
                    "VerticalScrollBarVisibility" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer => x => scrollViewer.VerticalScrollBarVisibility = BindingEnum<WclScrollBarVisibility>(x, property),
                    "BringIntoViewOnFocusChange" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer => x => scrollViewer.BringIntoViewOnFocusChange = BindingBoolean(x, property),
                    "IsThreeState" when runtimeElement is Wcl.Runtime.WclCheckBox checkBox => x => checkBox.IsThreeState = BindingBoolean(x, property),
            "ItemsSource" when runtimeElement is Wcl.Runtime.WclItemsControl itemsControl => x => itemsControl.ItemsSource = x as System.Collections.IEnumerable ?? (x is null ? null : throw new WclException("ItemsSource binding must resolve to an IEnumerable.", property.Source)),
                    "ItemsSource" when runtimeElement is Wcl.Runtime.WclListView listView => x => listView.ItemsSource = x as System.Collections.IEnumerable ?? (x is null ? null : throw new WclException("ItemsSource binding must resolve to an IEnumerable.", property.Source)),
                    "ItemsSource" when runtimeElement is Wcl.Runtime.WclComboBox comboBox => x => comboBox.ItemsSource = x as System.Collections.IEnumerable ?? (x is null ? null : throw new WclException("ItemsSource binding must resolve to an IEnumerable.", property.Source)),
                    "Content" when runtimeElement is WclContentPresenter contentPresenter => x => contentPresenter.Content = x,
                    "IsChecked" when runtimeElement is Wcl.Runtime.WclCheckBox checkBox => x => checkBox.IsChecked = BindingNullableBoolean(x, property),
                    "SelectedIndex" when runtimeElement is Wcl.Runtime.WclComboBox comboBox => x =>
                    {
                        var index = BindingInteger(x, property);
                        comboBox.SelectedIndex = index >= -1 && index < comboBox.Items.Count ? index : -1;
                    },
                    "SelectedIndex" when runtimeElement is Wcl.Runtime.WclListView listView => x =>
                    {
                        var index = BindingInteger(x, property);
                        listView.SelectedIndex = index >= -1 && index < listView.Items.Count ? index : -1;
                    },
                    "Width" => x => runtimeElement.Width = BindingSize(x, property),
                    "Height" => x => runtimeElement.Height = BindingSize(x, property),
                    "Margin" => x => runtimeElement.Margin = BindingThickness(x, property),
                    "HorizontalAlignment" => x => runtimeElement.HorizontalAlignment = BindingEnum<WclHorizontalAlignment>(x, property),
                    "VerticalAlignment" => x => runtimeElement.VerticalAlignment = BindingEnum<WclVerticalAlignment>(x, property),
                    "IsEnabled" => x => runtimeElement.IsEnabled = BindingBoolean(x, property),
                    "Opacity" => x => runtimeElement.Opacity = BindingDouble(x, property),
                    "Visibility" => x => runtimeElement.Visibility = BindingEnum<WclVisibility>(x, property),
                    _ => null
                };
                if (apply is null)
                    throw new WclException($"Binding is not supported for property '{property.Name}' on '{element.TypeName}'.", property.Source);
                BindRuntimeValue(runtimeElement, property, binding, apply);
                continue;
            }
            // DisplayMemberPath is evaluated by the native Avalonia item template,
            // outside WCL's restricted binding-property policy. Do not let untrusted
            // documents install a reflective path that could run application getters.
            if (restrictBindingProperties && property.Name == "DisplayMemberPath")
                continue;

            try
            {
                switch (property.Name)
                {
                    case "DisplayMemberPath" when runtimeElement is Wcl.Runtime.WclItemsControl itemsControl:
                        itemsControl.DisplayMemberPath = property.Value;
                        break;
                    case "DisplayMemberPath" when runtimeElement is Wcl.Runtime.WclListView listView:
                        listView.DisplayMemberPath = property.Value;
                        break;
                    case "DisplayMemberPath" when runtimeElement is Wcl.Runtime.WclComboBox comboBox:
                        comboBox.DisplayMemberPath = property.Value;
                        break;
                    case "Content" when runtimeElement is WclContentPresenter contentPresenter:
                        contentPresenter.Content = property.Value;
                        break;
                    case "Text" when runtimeElement is Wcl.Runtime.WclTextBox textBox:
                        textBox.Text = property.Value;
                        break;
                    case "TextWrapping" when runtimeElement is Wcl.Runtime.WclTextBox textBox:
                        textBox.TextWrapping = Enum.Parse<WclTextWrapping>(value, true);
                        break;
                    case "AcceptsReturn" when runtimeElement is Wcl.Runtime.WclTextBox textBox:
                        textBox.AcceptsReturn = bool.Parse(value);
                        break;
                    case "IsChecked" when runtimeElement is Wcl.Runtime.WclCheckBox checkBox:
                        checkBox.IsChecked = bool.Parse(value);
                        break;
                    case "IsThreeState" when runtimeElement is Wcl.Runtime.WclCheckBox checkBox:
                        checkBox.IsThreeState = bool.Parse(value);
                        break;
                    case "SelectedIndex" when runtimeElement is Wcl.Runtime.WclComboBox comboBox:
                        comboBox.SelectedIndex = int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case "SelectedIndex" when runtimeElement is Wcl.Runtime.WclListView listView:
                        listView.SelectedIndex = int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case "HorizontalScrollBarVisibility" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer:
                        scrollViewer.HorizontalScrollBarVisibility = Enum.Parse<WclScrollBarVisibility>(value, true);
                        break;
                    case "VerticalScrollBarVisibility" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer:
                        scrollViewer.VerticalScrollBarVisibility = Enum.Parse<WclScrollBarVisibility>(value, true);
                        break;
                    case "BringIntoViewOnFocusChange" when runtimeElement is Wcl.Runtime.WclScrollViewer scrollViewer:
                        scrollViewer.BringIntoViewOnFocusChange = bool.Parse(value);
                        break;
                    case "Text" when runtimeElement is WclTextBlock textBlock:
                        textBlock.Text = property.Value;
                        break;
                    case "Content" when runtimeElement is WclTextBlock textBlock:
                        textBlock.Text = property.Value;
                        break;
                    case "TextWrapping" when runtimeElement is WclTextBlock textBlock:
                        textBlock.TextWrapping = Enum.Parse<WclTextWrapping>(value, true);
                        break;
                    case "Background":
                        SetBackground(GetNativeControl(runtimeElement), ParseBrushProperty(property), property.Source);
                        break;
                    case "Foreground":
                        SetForeground(GetNativeControl(runtimeElement), ParseBrushProperty(property), property.Source);
                        break;
                    case "Padding" when runtimeElement is Wcl.Runtime.WclButton button:
                        button.Padding = ParseRuntimeThicknessProperty(property);
                        break;
                    case "Padding" when runtimeElement is Wcl.Runtime.WclTextBox textBox:
                        textBox.Padding = ParseRuntimeThicknessProperty(property);
                        break;
                    case "Width": runtimeElement.Width = ParseSizeProperty(property); break;
                    case "Height": runtimeElement.Height = ParseSizeProperty(property); break;
                    case "Margin": runtimeElement.Margin = ParseRuntimeThicknessProperty(property); break;
                    case "HorizontalAlignment": runtimeElement.HorizontalAlignment = Enum.Parse<WclHorizontalAlignment>(value, true); break;
                    case "VerticalAlignment": runtimeElement.VerticalAlignment = Enum.Parse<WclVerticalAlignment>(value, true); break;
                    case "IsEnabled": runtimeElement.IsEnabled = bool.Parse(value); break;
                    case "Opacity": runtimeElement.Opacity = ParseDoubleProperty(property); break;
                    case "Visibility": runtimeElement.Visibility = Enum.Parse<WclVisibility>(value, true); break;
                    case "Grid.Row" or "Grid.Column" or "Grid.RowSpan" or "Grid.ColumnSpan": break;
                    default: throw new WclException($"The WCL Runtime control does not support property '{property.Name}' on '{element.TypeName}'.", property.Source);
                }
            }
            catch (WclException) { throw; }
            catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
            {
                throw new WclException($"Invalid value '{property.Value}' for property '{property.Name}'.", property.Source, exception);
            }
        }
    }

    private static WclThickness ParseRuntimeThickness(string value, WclSourceLocation source)
    {
        var thickness = ParseThickness(value, source);
        return new WclThickness(thickness.Left, thickness.Top, thickness.Right, thickness.Bottom);
    }

    private void WireRuntimeEvents(WclAvaloniaCheckBoxProxy checkBox, WclElement element)
    {
        foreach (var xamlEvent in element.Events)
        {
            if (!allowDocumentEvents) continue;
            if (eventHandlerResolver is null)
                throw new WclException($"{xamlEvent.Name} handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);

            switch (xamlEvent.Name)
            {
                case "Click":
                    var clickHandler = eventHandlerResolver.ResolveClick(xamlEvent.HandlerName, element);
                    checkBox.AddHandler(Wcl.Runtime.WclCheckBox.ClickEvent,
                        (_, _) => clickHandler(checkBox.NativeControl, new RoutedEventArgs()));
                    break;
                case "Checked":
                    var checkedHandler = eventHandlerResolver.ResolveChecked(xamlEvent.HandlerName, element);
                    checkBox.AddHandler(Wcl.Runtime.WclCheckBox.CheckedEvent,
                        (_, _) => checkedHandler(checkBox.NativeControl, new RoutedEventArgs()));
                    break;
                case "Unchecked":
                    var uncheckedHandler = eventHandlerResolver.ResolveUnchecked(xamlEvent.HandlerName, element);
                    checkBox.AddHandler(Wcl.Runtime.WclCheckBox.UncheckedEvent,
                        (_, _) => uncheckedHandler(checkBox.NativeControl, new RoutedEventArgs()));
                    break;
                default:
                    throw new WclException($"The WCL Runtime CheckBox does not implement event '{xamlEvent.Name}'.", xamlEvent.Source);
            }
        }
    }

    private void WireRuntimeEvents(WclAvaloniaListViewProxy listView, WclElement element)
    {
        foreach (var xamlEvent in element.Events)
        {
            if (!allowDocumentEvents) continue;
            if (xamlEvent.Name != "SelectionChanged")
                throw new WclException($"The WCL Runtime ListView does not implement event '{xamlEvent.Name}'.", xamlEvent.Source);
            if (eventHandlerResolver is null)
                throw new WclException($"SelectionChanged handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
            var handler = eventHandlerResolver.ResolveSelectionChanged(xamlEvent.HandlerName, element);
            listView.AddHandler(Wcl.Runtime.WclListView.SelectionChangedEvent,
                (_, _) => handler(listView.NativeControl, new RoutedEventArgs()));
        }
    }

    private void WireRuntimeEvents(WclAvaloniaComboBoxProxy comboBox, WclElement element)
    {
        foreach (var xamlEvent in element.Events)
        {
            if (!allowDocumentEvents) continue;
            if (xamlEvent.Name != "SelectionChanged")
                throw new WclException($"The WCL Runtime ComboBox does not implement event '{xamlEvent.Name}'.", xamlEvent.Source);
            if (eventHandlerResolver is null)
                throw new WclException($"SelectionChanged handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
            var handler = eventHandlerResolver.ResolveSelectionChanged(xamlEvent.HandlerName, element);
            comboBox.AddHandler(Wcl.Runtime.WclComboBox.SelectionChangedEvent,
                (_, _) => handler(comboBox.NativeControl, new RoutedEventArgs()));
        }
    }

    private void WireRuntimeEvents(WclAvaloniaButtonProxy button, WclElement element)
    {
        foreach (var xamlEvent in element.Events)
        {
            if (!allowDocumentEvents) continue;
            if (xamlEvent.Name != "Click")
                throw new WclException($"The WCL Runtime control does not implement event '{xamlEvent.Name}'.", xamlEvent.Source);
            if (eventHandlerResolver is null)
                throw new WclException($"Click handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
            var handler = eventHandlerResolver.ResolveClick(xamlEvent.HandlerName, element);
            button.AddHandler(Wcl.Runtime.WclButton.ClickEvent,
                (_, _) => handler(button.NativeControl, new RoutedEventArgs()));
        }
    }

    private static void ApplyRuntimeGridDefinitions(WclGrid grid, WclElement element)
    {
        var rowDefinitions = element.PropertyElements.Where(x => x.Name == "RowDefinitions").ToArray();
        var columnDefinitions = element.PropertyElements.Where(x => x.Name == "ColumnDefinitions").ToArray();
        if (rowDefinitions.Length > 1 || columnDefinitions.Length > 1)
            throw new WclException("Grid can declare each definitions collection only once.", element.Source);

        if (rowDefinitions.Length == 1)
        {
            foreach (var definition in rowDefinitions[0].Items)
            {
                if (definition.TypeName != "RowDefinition" || definition.Children.Count != 0 || definition.PropertyElements.Count != 0)
                    throw new WclException("Grid.RowDefinitions may contain only empty RowDefinition elements.", definition.Source);
                EnsureOnlyDefinitionProperties(definition, "Height", "MinHeight", "MaxHeight");
                var row = new WclRowDefinition(ParseWclGridLength(definition.FindProperty("Height")?.Value ?? "*", definition.Source));
                if (definition.FindProperty("MinHeight") is { } min) row.MinHeight = ParseDefinitionConstraint(min.Value, min.Source);
                if (definition.FindProperty("MaxHeight") is { } max) row.MaxHeight = ParseDefinitionConstraint(max.Value, max.Source);
                grid.RowDefinitions.Add(row);
            }
        }

        if (columnDefinitions.Length == 1)
        {
            foreach (var definition in columnDefinitions[0].Items)
            {
                if (definition.TypeName != "ColumnDefinition" || definition.Children.Count != 0 || definition.PropertyElements.Count != 0)
                    throw new WclException("Grid.ColumnDefinitions may contain only empty ColumnDefinition elements.", definition.Source);
                EnsureOnlyDefinitionProperties(definition, "Width", "MinWidth", "MaxWidth");
                var column = new WclColumnDefinition(ParseWclGridLength(definition.FindProperty("Width")?.Value ?? "*", definition.Source));
                if (definition.FindProperty("MinWidth") is { } min) column.MinWidth = ParseDefinitionConstraint(min.Value, min.Source);
                if (definition.FindProperty("MaxWidth") is { } max) column.MaxWidth = ParseDefinitionConstraint(max.Value, max.Source);
                grid.ColumnDefinitions.Add(column);
            }
        }
    }

    private static WclGridLength ParseWclGridLength(string value, WclSourceLocation source)
    {
        try
        {
            var parsed = GridLength.Parse(value.Trim());
            if (!double.IsFinite(parsed.Value) || parsed.Value < 0)
                throw new FormatException("Grid length must be finite and non-negative.");
            if (parsed.IsAuto) return WclGridLength.Auto;
            if (parsed.IsStar) return WclGridLength.Star(parsed.Value);
            return WclGridLength.Pixel(parsed.Value);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException($"Invalid Grid length '{value}'.", source, exception);
        }
    }

    private static double ParseDefinitionConstraint(string value, WclSourceLocation source)
    {
        try
        {
            var parsed = double.Parse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (double.IsNaN(parsed) || double.IsNegativeInfinity(parsed) || parsed < 0)
                throw new FormatException("A definition constraint must be non-negative and finite or positive infinity.");
            return parsed;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            throw new WclException($"Invalid Grid definition constraint '{value}'.", source, exception);
        }
    }

    private static void EnsureOnlyDefinitionProperties(WclElement definition, params string[] allowedProperties)
    {
        var unsupported = definition.Properties.FirstOrDefault(property => !allowedProperties.Contains(property.Name, StringComparer.Ordinal));
        if (unsupported is not null)
            throw new WclException($"Property '{unsupported.Name}' is not supported on '{definition.TypeName}'.", unsupported.Source);
    }

    private Control BuildControl(WclElement element) => BuildControl(element, BuildControl);

    private Control BuildControl(WclElement element, Func<WclElement, Control> buildChild)
    {
        var descriptor = WclCompatibilityRegistry.Resolve(element);
        var templateBinding = element.Properties.FirstOrDefault(property => property.TemplateBindingReference is not null);
        if (templateBinding is not null)
            throw new WclException("TemplateBinding is available only in the WCL runtime ControlTemplate path.", templateBinding.Source);
        var unsupportedTemplate = element.PropertyElements.FirstOrDefault(property => property.Name is "ContentTemplate" or "Template");
        if (unsupportedTemplate is not null)
            throw new WclException("Template rendering is available only through BuildRuntimeWindow in this WCL subset.", unsupportedTemplate.Source);

        Control control = descriptor.Kind switch
        {
            WclControlKind.Grid => new Grid(),
            WclControlKind.StackPanel => new StackPanel(),
            WclControlKind.Border => new Border(),
            WclControlKind.ContentPresenter => new ContentControl(),
            WclControlKind.TextBlock => new TextBlock(),
            WclControlKind.Button => new Wcl.Controls.WclButton(),
            WclControlKind.CheckBox => new Wcl.Controls.WclCheckBox(),
            WclControlKind.ComboBox => new Wcl.Controls.WclComboBox(),
            WclControlKind.ComboBoxItem => new Wcl.Controls.WclComboBoxItem(),
            WclControlKind.ItemsControl => new Wcl.Controls.WclItemsControl(),
            WclControlKind.ListView => new Wcl.Controls.WclListView(),
            WclControlKind.ListViewItem => new Wcl.Controls.WclListViewItem(),
            WclControlKind.ScrollViewer => new Wcl.Controls.WclScrollViewer(),
            WclControlKind.TextBox => new Wcl.Controls.WclTextBox(),
            WclControlKind.Window => throw new WclException(
                "A Window cannot be nested inside another control.",
                element.Source),
            _ => throw new WclException(
                $"No Avalonia backend exists for '{element.TypeName}'.",
                element.Source)
        };

        if (!string.IsNullOrWhiteSpace(element.Name))
            control.Name = element.Name;

        if (descriptor.Kind is WclControlKind.ComboBox or WclControlKind.ListView)
        {
            ApplyChildren(control, element, descriptor.Kind, buildChild);
            ApplyProperties(control, element);
        }
        else
        {
            ApplyProperties(control, element);
            ApplyChildren(control, element, descriptor.Kind, buildChild);
        }
        WireEvents(control, element, descriptor.Kind);
        return control;
    }

    private void ApplyChildren(Control control, WclElement element, WclControlKind kind,
        Func<WclElement, Control> buildChild)
    {
        if (kind != WclControlKind.Grid)
        {
            foreach (var childElement in element.Children)
                RejectGridAttachedPropertiesOutsideGrid(childElement, element.TypeName);
        }

        switch (kind)
        {
            case WclControlKind.Grid:
                var grid = (Grid)control;
                ApplyGridDefinitions(grid, element);
                foreach (var childElement in element.Children)
                {
                    var child = buildChild(childElement);
                    Grid.SetRow(child, ReadGridIndex(childElement, "Grid.Row", 0));
                    Grid.SetColumn(child, ReadGridIndex(childElement, "Grid.Column", 0));
                    Grid.SetRowSpan(child, ReadGridIndex(childElement, "Grid.RowSpan", 1));
                    Grid.SetColumnSpan(child, ReadGridIndex(childElement, "Grid.ColumnSpan", 1));
                    grid.Children.Add(child);
                }
                break;

            case WclControlKind.StackPanel:
                var stackPanel = (StackPanel)control;
                foreach (var childElement in element.Children)
                    stackPanel.Children.Add(buildChild(childElement));
                break;

            case WclControlKind.Border:
                if (element.Children.Count > 1)
                    throw new WclException("Border can contain at most one child element.", element.Source);
                if (element.Children.Count == 1)
                    ((Border)control).Child = buildChild(element.Children[0]);
                break;

            case WclControlKind.ContentPresenter:
                if (element.Children.Count > 1)
                    throw new WclException("ContentPresenter can contain only one child element.", element.Source);
                if (element.Children.Count == 1)
                    ((ContentControl)control).Content = buildChild(element.Children[0]);
                break;

            case WclControlKind.ListView:
                var listView = (ListBox)control;
                foreach (var item in ParseRuntimeListViewItems(element))
                {
                    listView.Items.Add(new Wcl.Controls.WclListViewItem
                    {
                        Content = item.Content,
                        IsEnabled = item.IsEnabled
                    });
                }
                break;

            case WclControlKind.ListViewItem:
                if (element.Children.Count != 0)
                    throw new WclException("ListViewItem cannot contain child controls in this WCL subset.", element.Source);
                break;

            case WclControlKind.ItemsControl:
                var itemsControl = (ItemsControl)control;
                foreach (var item in ParseRuntimeItemsControlItems(element))
                    itemsControl.Items.Add(item.Text);
                break;

            case WclControlKind.ComboBox:
                var comboBox = (ComboBox)control;
                if (element.FindProperty("Content") is not null)
                    throw new WclException("ComboBox does not accept a Content attribute; declare ComboBoxItem children.", element.FindProperty("Content")!.Source);
                foreach (var itemElement in element.Children)
                {
                    var itemDescriptor = WclCompatibilityRegistry.Resolve(itemElement);
                    if (itemDescriptor.Kind != WclControlKind.ComboBoxItem)
                        throw new WclException("ComboBox can contain only ComboBoxItem elements in this WCL subset.", itemElement.Source);
                    if (itemElement.Children.Count != 0 || itemElement.PropertyElements.Count != 0 || itemElement.Events.Count != 0 || itemElement.FindProperty("Content") is null)
                        throw new WclException("ComboBoxItem must be a leaf with a Content attribute in this WCL subset.", itemElement.Source);
                    comboBox.Items.Add(buildChild(itemElement));
                }
                break;

            case WclControlKind.ComboBoxItem:
                if (element.Children.Count != 0)
                    throw new WclException("ComboBoxItem cannot contain child controls in this WCL subset.", element.Source);
                break;

            case WclControlKind.Button:
            case WclControlKind.CheckBox:
            case WclControlKind.ScrollViewer:
                if (element.Children.Count > 1)
                    throw new WclException($"{element.TypeName} can contain at most one child element.", element.Source);
                if (element.Children.Count == 1)
                {
                    if (element.FindProperty("Content") is not null)
                        throw new WclException(
                            $"{element.TypeName} Content cannot be set both as an attribute and as a child element.",
                            element.Source);
                    ((ContentControl)control).Content = buildChild(element.Children[0]);
                }
                break;

            case WclControlKind.TextBlock:
            case WclControlKind.TextBox:
                if (element.Children.Count > 0)
                    throw new WclException(
                        $"{element.TypeName} cannot contain child controls in the current WCL subset.",
                        element.Source);
                break;
        }
    }

    private void ApplyProperties(Control control, WclElement element)
    {
        foreach (var property in element.Properties)
        {
            if (control is WclAvaloniaPresenter && property.Name is
                "Width" or "Height" or "Margin" or "HorizontalAlignment" or "VerticalAlignment" or
                "IsEnabled" or "Opacity" or "Visibility")
                continue; // The WCL runtime root owns layout and common framework properties.

            if (property.Name == "Style")
            {
                if (control is WclAvaloniaPresenter) continue;
                throw new WclException("Style is supported only through BuildRuntimeWindow in this WCL subset.", property.Source);
            }
            var value = property.Value.Trim();
            EnsureStaticResourcePropertySupported(property);
            if (TryApplyInputAccessibilityProperty(control, property))
                continue;
            if (property.DynamicResourceReference is not null || property.BindingReference is not null)
                continue; // Runtime FrameworkElement values were materialized by the WCL property pass.

            try
            {
                switch (property.Name)
                {
                    case "Grid.Row" or "Grid.Column" or "Grid.RowSpan" or "Grid.ColumnSpan":
                        // Attached values are applied by the containing Grid, not to the child control.
                        break;
                    case "Title" when control is Window window:
                        window.Title = property.Value;
                        break;
                    case "Content":
                        SetContent(control, property.Value, property.Source);
                        break;
                    case "Width":
                        control.Width = ParseSize(value);
                        break;
                    case "Height":
                        control.Height = ParseSize(value);
                        break;
                    case "MinWidth" when control is Window window:
                        window.MinWidth = ParseSize(value);
                        break;
                    case "MinHeight" when control is Window window:
                        window.MinHeight = ParseSize(value);
                        break;
                    case "IsChecked" when control is CheckBox checkBox:
                        checkBox.IsChecked = bool.Parse(value);
                        break;
                    case "IsThreeState" when control is CheckBox checkBox:
                        checkBox.IsThreeState = bool.Parse(value);
                        break;
                    case "SelectedIndex" when control is ComboBox comboBox:
                        comboBox.SelectedIndex = int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case "SelectedIndex" when control is ListBox listView:
                        listView.SelectedIndex = int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case "HorizontalScrollBarVisibility" when control is global::Avalonia.Controls.ScrollViewer scrollViewer:
                        scrollViewer.HorizontalScrollBarVisibility = Enum.Parse<global::Avalonia.Controls.Primitives.ScrollBarVisibility>(value, true);
                        break;
                    case "VerticalScrollBarVisibility" when control is global::Avalonia.Controls.ScrollViewer scrollViewer:
                        scrollViewer.VerticalScrollBarVisibility = Enum.Parse<global::Avalonia.Controls.Primitives.ScrollBarVisibility>(value, true);
                        break;
                    case "BringIntoViewOnFocusChange" when control is global::Avalonia.Controls.ScrollViewer scrollViewer:
                        scrollViewer.BringIntoViewOnFocusChange = bool.Parse(value);
                        break;
                    case "IsEnabled":
                        control.IsEnabled = bool.Parse(value);
                        break;
                    case "Opacity":
                        control.Opacity = double.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "Visibility":
                        control.IsVisible = Enum.Parse<WclVisibility>(value, ignoreCase: true) == WclVisibility.Visible;
                        break;
                    case "Margin":
                        control.Margin = ParseThicknessProperty(property);
                        break;
                    case "Padding":
                        SetPadding(control, ParseThicknessProperty(property), property.Source);
                        break;
                    case "Background":
                        SetBackground(control, ParseBrushProperty(property), property.Source);
                        break;
                    case "Foreground":
                        SetForeground(control, ParseBrushProperty(property), property.Source);
                        break;
                    case "HorizontalAlignment":
                        control.HorizontalAlignment =
                            Enum.Parse<HorizontalAlignment>(value, ignoreCase: true);
                        break;
                    case "VerticalAlignment":
                        control.VerticalAlignment =
                            Enum.Parse<VerticalAlignment>(value, ignoreCase: true);
                        break;
                    case "Text":
                        SetText(control, property.Value, property.Source);
                        break;
                    case "TextWrapping" when control is TextBlock textBlock:
                        textBlock.TextWrapping = Enum.Parse<global::Avalonia.Media.TextWrapping>(value, ignoreCase: true);
                        break;
                    case "Orientation" when control is StackPanel stackPanel:
                        stackPanel.Orientation = Enum.Parse<Orientation>(value, ignoreCase: true);
                        break;
                    case "Spacing" when control is StackPanel stackPanel:
                        stackPanel.Spacing = ParseSize(value);
                        break;
                    case "RowSpacing" when control is Grid grid:
                        grid.RowSpacing = ParseSize(value);
                        break;
                    case "ColumnSpacing" when control is Grid grid:
                        grid.ColumnSpacing = ParseSize(value);
                        break;
                    case "Orientation" when control is WclAvaloniaPresenter presenter && presenter.RuntimeRoot is WclStackPanel runtimeStack:
                        runtimeStack.Orientation = Enum.Parse<WclOrientation>(value, ignoreCase: true);
                        break;
                    case "Spacing" when control is WclAvaloniaPresenter presenter && presenter.RuntimeRoot is WclStackPanel runtimeStack:
                        runtimeStack.Spacing = ParseSize(value);
                        break;
                    case "RowSpacing" when control is WclAvaloniaPresenter presenter && presenter.RuntimeRoot is WclGrid runtimeGrid:
                        runtimeGrid.RowSpacing = ParseSize(value);
                        break;
                    case "ColumnSpacing" when control is WclAvaloniaPresenter presenter && presenter.RuntimeRoot is WclGrid runtimeGrid:
                        runtimeGrid.ColumnSpacing = ParseSize(value);
                        break;
                    default:
                        throw new WclException(
                            $"The Avalonia backend cannot apply property '{property.Name}' to '{element.TypeName}'.",
                            property.Source);
                }
            }
            catch (WclException)
            {
                throw;
            }
            catch (Exception exception) when (
                exception is FormatException or ArgumentException or OverflowException)
            {
                throw new WclException(
                    $"Invalid value '{property.Value}' for property '{property.Name}'.",
                    property.Source,
                    exception);
            }
        }
    }


    private static void ApplyGridDefinitions(Grid grid, WclElement element)
    {
        var rowDefinitions = element.PropertyElements
            .Where(property => property.Name == "RowDefinitions")
            .ToArray();
        var columnDefinitions = element.PropertyElements
            .Where(property => property.Name == "ColumnDefinitions")
            .ToArray();

        if (rowDefinitions.Length > 1 || columnDefinitions.Length > 1)
            throw new WclException("Grid can declare each definitions collection only once.", element.Source);

        if (rowDefinitions.Length == 1)
        {
            foreach (var definition in rowDefinitions[0].Items)
            {
                if (definition.TypeName != "RowDefinition" || definition.Children.Count != 0 || definition.PropertyElements.Count != 0)
                    throw new WclException("Grid.RowDefinitions may contain only empty RowDefinition elements.", definition.Source);
                var height = definition.FindProperty("Height");
                EnsureOnlyDefinitionProperties(definition, "Height", "MinHeight", "MaxHeight");
                var row = new RowDefinition(ParseGridLength(height?.Value ?? "*", height?.Source ?? definition.Source));
                if (definition.FindProperty("MinHeight") is { } min) row.MinHeight = ParseDefinitionConstraint(min.Value, min.Source);
                if (definition.FindProperty("MaxHeight") is { } max) row.MaxHeight = ParseDefinitionConstraint(max.Value, max.Source);
                grid.RowDefinitions.Add(row);
            }
        }

        if (columnDefinitions.Length == 1)
        {
            foreach (var definition in columnDefinitions[0].Items)
            {
                if (definition.TypeName != "ColumnDefinition" || definition.Children.Count != 0 || definition.PropertyElements.Count != 0)
                    throw new WclException("Grid.ColumnDefinitions may contain only empty ColumnDefinition elements.", definition.Source);
                var width = definition.FindProperty("Width");
                EnsureOnlyDefinitionProperties(definition, "Width", "MinWidth", "MaxWidth");
                var column = new ColumnDefinition(ParseGridLength(width?.Value ?? "*", width?.Source ?? definition.Source));
                if (definition.FindProperty("MinWidth") is { } min) column.MinWidth = ParseDefinitionConstraint(min.Value, min.Source);
                if (definition.FindProperty("MaxWidth") is { } max) column.MaxWidth = ParseDefinitionConstraint(max.Value, max.Source);
                grid.ColumnDefinitions.Add(column);
            }
        }
    }


    private static GridLength ParseGridLength(string value, WclSourceLocation source)
    {
        try
        {
            var parsed = GridLength.Parse(value.Trim());
            if (parsed.Value < 0 || double.IsNaN(parsed.Value) || double.IsInfinity(parsed.Value))
                throw new FormatException("Grid length must be finite and non-negative.");
            return parsed;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException($"Invalid Grid length '{value}'.", source, exception);
        }
    }

    private static int ReadGridIndex(WclElement child, string propertyName, int defaultValue)
    {
        var property = child.FindProperty(propertyName);
        if (property is null)
            return defaultValue;

        if (!int.TryParse(property.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < 0)
            throw new WclException($"'{propertyName}' must be a non-negative integer.", property.Source);
        if (propertyName.EndsWith("Span", StringComparison.Ordinal) && value == 0)
            throw new WclException($"'{propertyName}' must be greater than zero.", property.Source);
        return value;
    }

    private static void RejectGridAttachedPropertiesOutsideGrid(WclElement child, string parentType)
    {
        var attached = child.Properties.FirstOrDefault(property =>
            property.Name is "Grid.Row" or "Grid.Column" or "Grid.RowSpan" or "Grid.ColumnSpan");
        if (attached is not null)
            throw new WclException(
                $"'{attached.Name}' can only be used on a direct child of Grid, not '{parentType}'.",
                attached.Source);
    }

    private void WireEvents(Control control, WclElement element, WclControlKind kind)
    {
        foreach (var xamlEvent in element.Events)
        {
            if (!allowDocumentEvents) continue;
            if (xamlEvent.Name == "Click" && kind == WclControlKind.Button)
            {
                if (eventHandlerResolver is null)
                {
                    throw new WclException(
                        $"Click handler '{xamlEvent.HandlerName}' is retained in the IR, " +
                        "but no code-behind event resolver was supplied.",
                        xamlEvent.Source);
                }

                ((Button)control).Click +=
                    eventHandlerResolver.ResolveClick(xamlEvent.HandlerName, element);
                continue;
            }

            if (kind == WclControlKind.ListView && control is ListBox listView)
            {
                if (xamlEvent.Name != "SelectionChanged")
                    throw new WclException($"The Avalonia backend does not implement ListView event '{xamlEvent.Name}'.", xamlEvent.Source);
                if (eventHandlerResolver is null)
                    throw new WclException($"SelectionChanged handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
                listView.SelectionChanged += eventHandlerResolver.ResolveSelectionChanged(xamlEvent.HandlerName, element);
                continue;
            }

            if (kind == WclControlKind.ComboBox && control is ComboBox comboBox)
            {
                if (xamlEvent.Name != "SelectionChanged")
                    throw new WclException($"The Avalonia backend does not implement ComboBox event '{xamlEvent.Name}'.", xamlEvent.Source);
                if (eventHandlerResolver is null)
                    throw new WclException($"SelectionChanged handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
                comboBox.SelectionChanged += eventHandlerResolver.ResolveSelectionChanged(xamlEvent.HandlerName, element);
                continue;
            }

            if (kind == WclControlKind.CheckBox && control is CheckBox checkBox)
            {
                if (eventHandlerResolver is null)
                    throw new WclException($"{xamlEvent.Name} handler '{xamlEvent.HandlerName}' is retained in the IR, but no code-behind event resolver was supplied.", xamlEvent.Source);
                switch (xamlEvent.Name)
                {
                    case "Click":
                        checkBox.Click += eventHandlerResolver.ResolveClick(xamlEvent.HandlerName, element);
                        break;
                    case "Checked":
                        var checkedHandler = eventHandlerResolver.ResolveChecked(xamlEvent.HandlerName, element);
                        checkBox.AddHandler(ToggleButton.IsCheckedChangedEvent, (sender, args) =>
                        {
                            if (checkBox.IsChecked == true) checkedHandler(sender, args);
                        });
                        break;
                    case "Unchecked":
                        var uncheckedHandler = eventHandlerResolver.ResolveUnchecked(xamlEvent.HandlerName, element);
                        checkBox.AddHandler(ToggleButton.IsCheckedChangedEvent, (sender, args) =>
                        {
                            if (checkBox.IsChecked != true) uncheckedHandler(sender, args);
                        });
                        break;
                    default:
                        throw new WclException($"The Avalonia backend does not implement CheckBox event '{xamlEvent.Name}'.", xamlEvent.Source);
                }
                continue;
            }

            throw new WclException(
                $"The Avalonia backend does not implement event '{xamlEvent.Name}'.",
                xamlEvent.Source);
        }
    }

    private bool TryApplyRuntimeAccessibilityBinding(FrameworkElement runtimeElement, WclProperty property)
    {
        var name = property.Name;
        if (name is not ("Focusable" or "TabIndex" or "AutomationProperties.Name" or
            "AutomationProperties.HelpText" or "AutomationProperties.AutomationId"))
            return false;

        Action<object?> apply = name switch
        {
            "Focusable" => value => runtimeElement.Focusable = value is null ? null : BindingBoolean(value, property),
            "TabIndex" => value => runtimeElement.TabIndex = value is null ? null : BindingInteger(value, property),
            "AutomationProperties.Name" => value => runtimeElement.AutomationName = BindingString(value),
            "AutomationProperties.HelpText" => value => runtimeElement.AutomationHelpText = BindingString(value),
            "AutomationProperties.AutomationId" => value => runtimeElement.AutomationId = BindingString(value),
            _ => throw new InvalidOperationException()
        };

        if (property.BindingReference is { } binding)
        {
            BindRuntimeValue(runtimeElement, property, binding, apply);
            return true;
        }

        if (property.StaticResourceReference is not null || property.DynamicResourceReference is not null ||
            property.TemplateBindingReference is not null)
            return false;

        try
        {
            switch (name)
            {
                case "Focusable": runtimeElement.Focusable = bool.Parse(property.Value); break;
                case "TabIndex": runtimeElement.TabIndex = int.Parse(property.Value, NumberStyles.Integer, CultureInfo.InvariantCulture); break;
                case "AutomationProperties.Name": runtimeElement.AutomationName = property.Value; break;
                case "AutomationProperties.HelpText": runtimeElement.AutomationHelpText = property.Value; break;
                case "AutomationProperties.AutomationId": runtimeElement.AutomationId = property.Value; break;
            }
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException($"Invalid value '{property.Value}' for property '{name}'.", property.Source, exception);
        }
        return true;
    }

    private static string? BindingString(object? value) =>
        value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);

    private static bool TryApplyInputAccessibilityProperty(Control control, WclProperty property)
    {
        if (property.BindingReference is not null || property.StaticResourceReference is not null ||
            property.DynamicResourceReference is not null || property.TemplateBindingReference is not null)
            return false;

        try
        {
            switch (property.Name)
            {
                case "Focusable":
                    control.Focusable = bool.Parse(property.Value);
                    return true;
                case "TabIndex":
                    control.TabIndex = int.Parse(property.Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                    return true;
                case "AutomationProperties.Name":
                    AutomationProperties.SetName(control, property.Value);
                    return true;
                case "AutomationProperties.HelpText":
                    AutomationProperties.SetHelpText(control, property.Value);
                    return true;
                case "AutomationProperties.AutomationId":
                    AutomationProperties.SetAutomationId(control, property.Value);
                    return true;
                default:
                    return false;
            }
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException($"Invalid value '{property.Value}' for property '{property.Name}'.", property.Source, exception);
        }
    }

    private static void SetContent(Control control, string value, WclSourceLocation source)
    {
        switch (control)
        {
            case Window window:
                window.Content = value;
                break;
            case ContentControl contentControl:
                contentControl.Content = value;
                break;
            case TextBlock textBlock:
                textBlock.Text = value;
                break;
            default:
                throw new WclException(
                    $"Content is not valid for '{control.GetType().Name}'.",
                    source);
        }
    }

    private static void SetText(Control control, string value, WclSourceLocation source)
    {
        switch (control)
        {
            case TextBlock textBlock:
                textBlock.Text = value;
                break;
            case TextBox textBox:
                textBox.Text = value;
                break;
            default:
                throw new WclException(
                    $"Text is not valid for '{control.GetType().Name}'.",
                    source);
        }
    }

    private static void SetBackground(Control control, IBrush brush, WclSourceLocation source)
    {
        switch (control)
        {
            case Window window:
                window.Background = brush;
                break;
            case Panel panel:
                panel.Background = brush;
                break;
            case Border border:
                border.Background = brush;
                break;
            case TemplatedControl templatedControl:
                templatedControl.Background = brush;
                break;
            default:
                throw new WclException(
                    $"Background is not implemented for '{control.GetType().Name}'.",
                    source);
        }
    }

    private static void SetForeground(Control control, IBrush brush, WclSourceLocation source)
    {
        switch (control)
        {
            case TextBlock textBlock:
                textBlock.Foreground = brush;
                break;
            case TemplatedControl templatedControl:
                templatedControl.Foreground = brush;
                break;
            default:
                throw new WclException(
                    $"Foreground is not implemented for '{control.GetType().Name}'.",
                    source);
        }
    }

    private static void SetPadding(Control control, Thickness padding, WclSourceLocation source)
    {
        switch (control)
        {
            case Border border:
                border.Padding = padding;
                break;
            case TemplatedControl templatedControl:
                templatedControl.Padding = padding;
                break;
            default:
                throw new WclException(
                    $"Padding is not implemented for '{control.GetType().Name}'.",
                    source);
        }
    }

    private static string ImplicitStyleKey(string targetType) => $"__wcl_implicit_style__:{targetType}";

    private static void ValidateStyleTargetAndProperties(WclStyleDefinition definition)
    {
        var allowed = definition.TargetType switch
        {
            "FrameworkElement" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "Grid" or "StackPanel" or "ContentPresenter" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "Button" or "Border" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Padding", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "TextBox" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Padding", "TextWrapping", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "CheckBox" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "IsChecked", "IsThreeState", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "ComboBox" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "SelectedIndex", "ItemsSource", "DisplayMemberPath", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "ItemsControl" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Focusable", "TabIndex", "ItemsSource", "DisplayMemberPath", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "ListView" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "SelectedIndex", "ItemsSource", "DisplayMemberPath", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "ScrollViewer" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "HorizontalScrollBarVisibility", "VerticalScrollBarVisibility", "BringIntoViewOnFocusChange", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            "TextBlock" => new[] { "Width", "Height", "Margin", "HorizontalAlignment", "VerticalAlignment", "Visibility", "IsEnabled", "Opacity", "Text", "TextWrapping", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
            _ => throw new WclException($"Style TargetType '{definition.TargetType}' is not supported.", definition.Source)
        };
        foreach (var setter in definition.Setters)
        {
            if (!allowed.Contains(setter.Property, StringComparer.Ordinal))
                throw new WclException($"Style Setter property '{setter.Property}' is not supported for TargetType '{definition.TargetType}'.", setter.Source);
        }
    }

    private static WclStyle CreateRuntimeStyle(WclStyleDefinition definition)
    {
        ValidateStyleTargetAndProperties(definition);
        var setters = new List<WclStyleSetter>();
        foreach (var setter in definition.Setters)
        {
            object value;
            try
            {
                value = setter.Property switch
                {
                    "Width" or "Height" => ParseStyleSize(setter.Value),
                    "Margin" or "Padding" => ParseRuntimeThickness(setter.Value, setter.Source),
                    "HorizontalAlignment" => ParseStyleEnum<WclHorizontalAlignment>(setter.Value),
                    "VerticalAlignment" => ParseStyleEnum<WclVerticalAlignment>(setter.Value),
                    "Visibility" => ParseStyleEnum<WclVisibility>(setter.Value),
                    "IsEnabled" => bool.Parse(setter.Value),
                    "IsChecked" or "IsThreeState" => bool.Parse(setter.Value),
                    "SelectedIndex" => int.Parse(setter.Value, NumberStyles.Integer, CultureInfo.InvariantCulture),
                    "HorizontalScrollBarVisibility" or "VerticalScrollBarVisibility" => ParseStyleEnum<WclScrollBarVisibility>(setter.Value),
                    "BringIntoViewOnFocusChange" => bool.Parse(setter.Value),
                    "Opacity" => ParseStyleOpacity(setter.Value),
                    "Focusable" => bool.Parse(setter.Value),
                    "TabIndex" => int.Parse(setter.Value, NumberStyles.Integer, CultureInfo.InvariantCulture),
                    "AutomationProperties.Name" or "AutomationProperties.HelpText" or "AutomationProperties.AutomationId" => setter.Value,
                    "Text" => setter.Value,
                    "TextWrapping" => ParseStyleEnum<WclTextWrapping>(setter.Value),
                    _ => throw new WclException($"Style Setter property '{setter.Property}' is not supported.", setter.Source)
                };
            }
            catch (WclException) { throw; }
            catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
            {
                throw new WclException($"Invalid Style Setter value '{setter.Value}' for '{setter.Property}'.", setter.Source, exception);
            }
            setters.Add(new WclStyleSetter(setter.Property, value, setter.Source.Line, setter.Source.Column));
        }
        return new WclStyle(definition.TargetType, setters, definition.Source.Line, definition.Source.Column);
    }

    private static double ParseStyleSize(string value)
    {
        var size = ParseSize(value.Trim());
        if (!double.IsNaN(size) && !double.IsFinite(size))
            throw new FormatException("Style dimensions must be finite or Auto.");
        return size;
    }

    private static TEnum ParseStyleEnum<TEnum>(string value) where TEnum : struct, Enum
    {
        var parsed = Enum.Parse<TEnum>(value.Trim(), ignoreCase: true);
        if (!Enum.IsDefined(parsed))
            throw new FormatException($"'{value}' is not a defined {typeof(TEnum).Name} value.");
        return parsed;
    }

    private static double ParseStyleOpacity(string value)
    {
        var opacity = double.Parse(value.Trim(), CultureInfo.InvariantCulture);
        if (!double.IsFinite(opacity) || opacity is < 0 or > 1)
            throw new FormatException("Opacity must be finite and between zero and one.");
        return opacity;
    }

    private void ApplyElementStyle(FrameworkElement target, WclElement element)
    {
        WclStyle? style = null;
        var explicitStyle = element.FindProperty("Style");
        if (explicitStyle is not null)
        {
            var key = explicitStyle.StaticResourceReference?.Key
                ?? throw new WclException("Style must use a StaticResource reference in this WCL subset.", explicitStyle.Source);
            foreach (var scope in resourceScopes)
            {
                if (scope.TryGetValue(key, target.ActualTheme, out var resource))
                {
                    style = resource as WclStyle
                        ?? throw new WclException($"Resource '{key}' is not a Style.", explicitStyle.Source);
                    break;
                }
            }
            if (style is null)
                throw new WclException($"Style resource '{key}' was not found.", explicitStyle.Source);
        }
        else
        {
            foreach (var scope in resourceScopes)
            {
                if (!scope.TryGetValue(ImplicitStyleKey(element.TypeName), target.ActualTheme, out var resource)) continue;
                style = resource as WclStyle
                    ?? throw new WclException($"Implicit style resource for '{element.TypeName}' has an invalid value.", element.Source);
                break;
            }
            if (style is null)
            {
                foreach (var scope in resourceScopes)
                {
                    if (!scope.TryGetValue(ImplicitStyleKey("FrameworkElement"), target.ActualTheme, out var resource)) continue;
                    style = resource as WclStyle
                        ?? throw new WclException("Implicit FrameworkElement style has an invalid value.", element.Source);
                    break;
                }
            }
        }

        if (style is null) return;
        var styleSource = new WclSourceLocation(style.SourceLine, style.SourceColumn);
        if (!string.Equals(style.TargetType, element.TypeName, StringComparison.Ordinal) && style.TargetType != "FrameworkElement")
            throw new WclException($"Style TargetType '{style.TargetType}' does not match element type '{element.TypeName}'.", explicitStyle?.Source ?? styleSource);
        foreach (var setter in style.Setters)
            ApplyStyleSetter(target, setter, new WclSourceLocation(setter.SourceLine, setter.SourceColumn));
    }

    private static void ApplyStyleSetter(FrameworkElement target, WclStyleSetter setter, WclSourceLocation source)
    {
        try
        {
            switch (setter.PropertyName)
            {
                case "Width" when setter.Value is double width:
                    target.SetValueFromStyle(FrameworkElement.WidthProperty, setter, width); break;
                case "Height" when setter.Value is double height:
                    target.SetValueFromStyle(FrameworkElement.HeightProperty, setter, height); break;
                case "Margin" when setter.Value is WclThickness margin:
                    target.SetValueFromStyle(FrameworkElement.MarginProperty, setter, margin); break;
                case "HorizontalAlignment" when setter.Value is WclHorizontalAlignment horizontal:
                    target.SetValueFromStyle(FrameworkElement.HorizontalAlignmentProperty, setter, horizontal); break;
                case "VerticalAlignment" when setter.Value is WclVerticalAlignment vertical:
                    target.SetValueFromStyle(FrameworkElement.VerticalAlignmentProperty, setter, vertical); break;
                case "Visibility" when setter.Value is WclVisibility visibility:
                    target.SetValueFromStyle(FrameworkElement.VisibilityProperty, setter, visibility); break;
                case "IsEnabled" when setter.Value is bool enabled:
                    target.SetValueFromStyle(FrameworkElement.IsEnabledProperty, setter, enabled); break;
                case "Opacity" when setter.Value is double opacity:
                    target.SetValueFromStyle(FrameworkElement.OpacityProperty, setter, opacity); break;
                case "Focusable" when setter.Value is bool focusable:
                    target.SetValueFromStyle(FrameworkElement.FocusableProperty, setter, focusable); break;
                case "TabIndex" when setter.Value is int tabIndex:
                    target.SetValueFromStyle(FrameworkElement.TabIndexProperty, setter, tabIndex); break;
                case "AutomationProperties.Name" when setter.Value is string automationName:
                    target.SetValueFromStyle(FrameworkElement.AutomationNameProperty, setter, automationName); break;
                case "AutomationProperties.HelpText" when setter.Value is string automationHelpText:
                    target.SetValueFromStyle(FrameworkElement.AutomationHelpTextProperty, setter, automationHelpText); break;
                case "AutomationProperties.AutomationId" when setter.Value is string automationId:
                    target.SetValueFromStyle(FrameworkElement.AutomationIdProperty, setter, automationId); break;
                case "IsChecked" when setter.Value is bool isChecked && target is Wcl.Runtime.WclCheckBox checkBox:
                    checkBox.SetValueFromStyle(Wcl.Runtime.WclCheckBox.IsCheckedProperty, setter, isChecked); break;
                case "IsThreeState" when setter.Value is bool isThreeState && target is Wcl.Runtime.WclCheckBox checkBox:
                    checkBox.SetValueFromStyle(Wcl.Runtime.WclCheckBox.IsThreeStateProperty, setter, isThreeState); break;
                case "SelectedIndex" when setter.Value is int selectedIndex && target is Wcl.Runtime.WclComboBox comboBox:
                    comboBox.SetValueFromStyle(Wcl.Runtime.WclComboBox.SelectedIndexProperty, setter, selectedIndex); break;
                case "SelectedIndex" when setter.Value is int selectedIndex && target is Wcl.Runtime.WclListView listView:
                    listView.SetValueFromStyle(Wcl.Runtime.WclListView.SelectedIndexProperty, setter, selectedIndex); break;
                case "HorizontalScrollBarVisibility" when setter.Value is WclScrollBarVisibility horizontalVisibility && target is Wcl.Runtime.WclScrollViewer horizontalViewer:
                    horizontalViewer.SetValueFromStyle(Wcl.Runtime.WclScrollViewer.HorizontalScrollBarVisibilityProperty, setter, horizontalVisibility); break;
                case "VerticalScrollBarVisibility" when setter.Value is WclScrollBarVisibility verticalVisibility && target is Wcl.Runtime.WclScrollViewer verticalViewer:
                    verticalViewer.SetValueFromStyle(Wcl.Runtime.WclScrollViewer.VerticalScrollBarVisibilityProperty, setter, verticalVisibility); break;
                case "BringIntoViewOnFocusChange" when setter.Value is bool bringIntoView && target is Wcl.Runtime.WclScrollViewer scrollViewer:
                    scrollViewer.SetValueFromStyle(Wcl.Runtime.WclScrollViewer.BringIntoViewOnFocusChangeProperty, setter, bringIntoView); break;
                case "Padding" when setter.Value is WclThickness padding && target is Wcl.Runtime.WclButton button:
                    button.SetValueFromStyle(WclContentControl.PaddingProperty, setter, padding); break;
                case "Padding" when setter.Value is WclThickness padding && target is Wcl.Runtime.WclTextBox textBox:
                    textBox.SetValueFromStyle(Wcl.Runtime.WclTextBox.PaddingProperty, setter, padding); break;
                case "TextWrapping" when setter.Value is WclTextWrapping wrapping && target is Wcl.Runtime.WclTextBox textBox:
                    textBox.SetValueFromStyle(Wcl.Runtime.WclTextBox.TextWrappingProperty, setter, wrapping); break;
                case "Padding" when setter.Value is WclThickness padding && target is Wcl.Runtime.WclBorder border:
                    border.SetValueFromStyle(WclContentControl.PaddingProperty, setter, padding); break;
                case "Text" when setter.Value is string text && target is WclTextBlock textBlock:
                    textBlock.SetValueFromStyle(WclTextBlock.TextProperty, setter, text); break;
                case "TextWrapping" when setter.Value is WclTextWrapping wrapping && target is WclTextBlock textBlock:
                    textBlock.SetValueFromStyle(WclTextBlock.TextWrappingProperty, setter, wrapping); break;
                default: throw new WclException($"Style Setter '{setter.PropertyName}' cannot be applied to '{target.GetType().Name}'.", source);
            }
        }
        catch (WclException) { throw; }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            throw new WclException($"Invalid Style Setter value for '{setter.PropertyName}'.", source, exception);
        }
    }

    private sealed record ResourceScope(
        WclResourceDictionary Dictionary,
        IReadOnlyList<KeyValuePair<string, object>> Entries);

    private ResourceScope CreateResourceScope(WclElement element)
    {
        var resourceElements = element.PropertyElements
            .Where(property => property.Name == "Resources")
            .ToArray();
        if (resourceElements.Length > 1)
            throw new WclException("An element can declare Resources only once in this WCL subset.", element.Source);

        var dictionary = new WclResourceDictionary();
        var entries = new List<KeyValuePair<string, object>>();
        if (resourceElements.Length == 0)
            return new ResourceScope(dictionary, entries);

        foreach (var resource in resourceElements[0].Items)
        {
            object value;
            switch (resource.TypeName)
            {
                case "Style":
                {
                    var definition = resource.StyleDefinition
                        ?? throw new WclException("Style resource was not parsed into a supported definition.", resource.Source);
                    value = CreateRuntimeStyle(definition);
                    var styleKey = resource.ResourceKey ?? ImplicitStyleKey(definition.TargetType);
                    if (dictionary.TryGetValue(styleKey, out _))
                        throw new WclException($"Duplicate resource key '{styleKey}'.", resource.Source);
                    dictionary.Add(styleKey, value);
                    entries.Add(new KeyValuePair<string, object>(styleKey, value));
                    continue;
                }
                case "SolidColorBrush":
                {
                    if (resource.Children.Count != 0 || resource.PropertyElements.Count != 0)
                        throw new WclException("SolidColorBrush resources cannot contain child or property elements.", resource.Source);

                    var unsupported = resource.Properties.FirstOrDefault(property => property.Name != "Color");
                    if (unsupported is not null)
                        throw new WclException(
                            $"Property '{unsupported.Name}' is not supported on SolidColorBrush resources.",
                            unsupported.Source);

                    var color = resource.FindProperty("Color");
                    if (color is null || string.IsNullOrWhiteSpace(color.Value))
                        throw new WclException("SolidColorBrush resources require a non-empty Color property.", resource.Source);
                    if (color.StaticResourceReference is not null)
                        throw new WclException("A SolidColorBrush Color cannot itself use StaticResource in this subset.", color.Source);

                    _ = ParseBrush(color.Value.Trim(), color.Source);
                    value = new WclSolidColorBrush(color.Value.Trim());
                    break;
                }
                case "Double":
                {
                    if (!string.Equals(resource.NamespaceUri, "http://schemas.microsoft.com/winfx/2006/xaml", StringComparison.Ordinal))
                        throw new WclException("Double resources must use the XAML language namespace (x:Double).", resource.Source);
                    if (resource.Children.Count != 0 || resource.PropertyElements.Count != 0)
                        throw new WclException("Double resources cannot contain child or property elements.", resource.Source);
                    if (resource.Properties.Any(property => property.Name != "Value"))
                        throw new WclException("Double resources support only inline numeric text.", resource.Source);
                    var number = resource.FindProperty("Value");
                    if (number is null || string.IsNullOrWhiteSpace(number.Value))
                        throw new WclException("Double resources require a non-empty numeric value.", resource.Source);
                    if (number.StaticResourceReference is not null)
                        throw new WclException("A Double resource cannot itself use StaticResource in this subset.", number.Source);
                    if (!double.TryParse(number.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
                        !double.IsFinite(parsed) || parsed < 0)
                        throw new WclException($"Invalid Double resource value '{number.Value}'. Values must be finite and non-negative.", number.Source);
                    value = parsed;
                    break;
                }
                case "Thickness":
                {
                    if (resource.Children.Count != 0 || resource.PropertyElements.Count != 0)
                        throw new WclException("Thickness resources cannot contain child or property elements.", resource.Source);

                    var unsupported = resource.Properties.FirstOrDefault(property => property.Name != "Value");
                    if (unsupported is not null)
                        throw new WclException(
                            $"Property '{unsupported.Name}' is not supported on Thickness resources.",
                            unsupported.Source);

                    var thickness = resource.FindProperty("Value");
                    if (thickness is null || string.IsNullOrWhiteSpace(thickness.Value))
                        throw new WclException("Thickness resources require a non-empty text value.", resource.Source);
                    if (thickness.StaticResourceReference is not null)
                        throw new WclException("A Thickness value cannot itself use StaticResource in this subset.", thickness.Source);

                    try
                    {
                        value = ParseRuntimeThickness(thickness.Value.Trim(), thickness.Source);
                    }
                    catch (WclException) { throw; }
                    catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
                    {
                        throw new WclException(
                            $"Invalid Thickness resource value '{thickness.Value}'.",
                            thickness.Source,
                            exception);
                    }
                    if (value is WclThickness parsedThickness && !parsedThickness.IsValid)
                        throw new WclException("Thickness resource values must be valid and non-negative.", thickness.Source);
                    break;
                }
                default:
                    throw new WclException(
                        $"Resource type '{resource.TypeName}' is not supported. The current allow-list contains SolidColorBrush, Thickness and x:Double.",
                        resource.Source);
            }

            try
            {
                dictionary.Add(resource.ResourceKey!, value);
            }
            catch (ArgumentException exception)
            {
                throw new WclException(
                    $"Resource key '{resource.ResourceKey}' is declared more than once in this dictionary.",
                    resource.Source,
                    exception);
            }
            entries.Add(new KeyValuePair<string, object>(resource.ResourceKey!, value));
        }

        return new ResourceScope(dictionary, entries);
    }

    private bool TryQueueDynamicResource(FrameworkElement runtimeElement, WclProperty property)
    {
        if (property.DynamicResourceReference is not { } reference)
            return false;

        var key = reference.Key;
        switch (property.Name)
        {
            case "Background":
            case "Foreground":
            {
                var isBackground = property.Name == "Background";
                pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<WclSolidColorBrush>(key, brush =>
                {
                    var native = WclAvaloniaControlSync.GetNativeContent(runtimeElement)
                        ?? throw new WclException($"No Avalonia control is registered for '{runtimeElement.GetType().Name}'.", property.Source);
                    var parsed = ParseBrush(brush.Color, property.Source);
                    if (isBackground) SetBackground(native, parsed, property.Source);
                    else SetForeground(native, parsed, property.Source);
                }));
                return true;
            }
            case "Padding":
                if (runtimeElement is Wcl.Runtime.WclButton button)
                    pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<WclThickness>(key, value => button.Padding = value));
                else if (runtimeElement is Wcl.Runtime.WclTextBox textBox)
                    pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<WclThickness>(key, value => textBox.Padding = value));
                else if (runtimeElement is WclAvaloniaBorderProxy border)
                    pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<WclThickness>(key, value => border.Padding = value));
                else
                    throw new WclException($"DynamicResource is not supported for Padding on '{runtimeElement.GetType().Name}'.", property.Source);
                return true;
            case "Margin":
                pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<WclThickness>(key, value => runtimeElement.Margin = value));
                return true;
            case "Width":
                pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<double>(key, value => runtimeElement.Width = value));
                return true;
            case "Height":
                pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<double>(key, value => runtimeElement.Height = value));
                return true;
            case "Opacity":
                pendingDynamicResourceBindings.Add(() => runtimeElement.BindDynamicResource<double>(key, value => runtimeElement.Opacity = value));
                return true;
            default:
                throw new WclException(
                    $"DynamicResource is currently supported only for Background, Foreground, Padding, Margin, Width, Height and Opacity, not '{property.Name}'.",
                    property.Source);
        }
    }

    private double ParseDoubleProperty(WclProperty property)
    {
        if (property.StaticResourceReference is null)
        {
            if (!double.TryParse(property.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
                !double.IsFinite(parsed))
                throw new WclException($"Invalid numeric value '{property.Value}' for '{property.Name}'.", property.Source);
            return parsed;
        }

        return ResolveResourceValue(property) is double number
            ? number
            : throw new WclException(
                $"StaticResource '{property.StaticResourceReference.Key}' has a value type that is not Double, but property '{property.Name}' requires Double.",
                property.Source);
    }

    private double ParseSizeProperty(WclProperty property)
    {
        if (property.StaticResourceReference is null)
            return ParseSize(property.Value.Trim());

        return ParseDoubleProperty(property);
    }

    private object ResolveResourceValue(WclProperty property)
    {
        var key = property.StaticResourceReference?.Key
            ?? throw new ArgumentException("The property does not contain a StaticResource reference.", nameof(property));
        foreach (var scope in resourceScopes)
        {
            if (scope.TryGetValue(key, out var value))
                return value!;
        }

        throw new WclException(
            $"StaticResource '{key}' was not found in the current element or any parent resource scope.",
            property.Source);
    }

    private IBrush ParseBrushProperty(WclProperty property)
    {
        if (property.StaticResourceReference is null)
            return ParseBrush(property.Value.Trim(), property.Source);

        var resource = ResolveResourceValue(property);
        if (resource is not WclSolidColorBrush solidColorBrush)
        {
            var actualType = resource.GetType().Name;
            throw new WclException(
                $"StaticResource '{property.StaticResourceReference.Key}' has type '{actualType}', but property '{property.Name}' requires a brush.",
                property.Source);
        }
        return ParseBrush(solidColorBrush.Color, property.Source);
    }

    private WclThickness ParseRuntimeThicknessProperty(WclProperty property)
    {
        if (property.StaticResourceReference is null)
            return ParseRuntimeThickness(property.Value.Trim(), property.Source);

        return ResolveResourceValue(property) is WclThickness thickness
            ? thickness
            : throw new WclException(
                $"StaticResource '{property.StaticResourceReference.Key}' has a value type that is not Thickness, but property '{property.Name}' requires Thickness.",
                property.Source);
    }

    private Thickness ParseThicknessProperty(WclProperty property)
    {
        if (property.StaticResourceReference is null)
            return ParseThickness(property.Value.Trim(), property.Source);

        var thickness = ParseRuntimeThicknessProperty(property);
        return new Thickness(thickness.Left, thickness.Top, thickness.Right, thickness.Bottom);
    }

    private static void EnsureStaticResourcePropertySupported(WclProperty property)
    {
        if (property.StaticResourceReference is not null &&
            property.Name is not ("Background" or "Foreground" or "Padding" or "Margin" or "Width" or "Height" or "Opacity" or "Style"))
        {
            throw new WclException(
                $"StaticResource is currently supported only for Background, Foreground, Padding, Margin, Width, Height and Opacity, or Style, not '{property.Name}'.",
                property.Source);
        }
    }

    private static IBrush ParseBrush(string value, WclSourceLocation source)
    {
        try
        {
            return Brush.Parse(value);
        }
        catch (Exception exception) when (
            exception is FormatException or ArgumentException)
        {
            throw new WclException($"Invalid color or brush '{value}'.", source, exception);
        }
    }

    private static double ParseSize(string value)
    {
        if (string.Equals(value, "Auto", StringComparison.OrdinalIgnoreCase))
            return double.NaN;

        var size = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (size < 0)
            throw new FormatException("Size cannot be negative.");
        return size;
    }

    private static Thickness ParseThickness(string value, WclSourceLocation source)
    {
        var pieces = value.Split(
            new[] { ',', ' ' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var numbers = pieces
            .Select(piece => double.Parse(piece, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();

        return numbers.Length switch
        {
            1 => new Thickness(numbers[0]),
            2 => new Thickness(numbers[0], numbers[1]),
            4 => new Thickness(numbers[0], numbers[1], numbers[2], numbers[3]),
            _ => throw new WclException(
                $"Thickness '{value}' must contain 1, 2, or 4 numbers.",
                source)
        };
    }
}
