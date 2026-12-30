using Wcl.IR;

namespace Wcl.Compat;

public enum WclControlKind
{
    Window,
    Grid,
    StackPanel,
    Border,
    ContentPresenter,
    TextBlock,
    Button,
    CheckBox,
    ComboBox,
    ComboBoxItem,
    ItemsControl,
    ListView,
    ListViewItem,
    ScrollViewer,
    TextBox,
    MenuFlyoutItem,
    ToggleMenuFlyoutItem,
    RadioMenuFlyoutItem,
    MenuFlyoutSubItem,
    MenuFlyoutSeparator
}

public sealed record WclTypeDescriptor(
    string XamlTypeName,
    string WclTypeName,
    WclControlKind Kind,
    IReadOnlySet<string> SupportedProperties,
    IReadOnlySet<string> SupportedEvents);

/// <summary>Explicit, intentionally incomplete mapping between XAML names and WCL types.</summary>
public static class WclCompatibilityRegistry
{
    private const string PresentationNamespace =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static readonly IReadOnlyDictionary<string, WclTypeDescriptor> Types =
        new Dictionary<string, WclTypeDescriptor>(StringComparer.Ordinal)
        {
            ["Window"] = Create("Window", "WCL.Window", WclControlKind.Window,
                new[] { "Title", "Content", "Width", "Height", "MinWidth", "MinHeight", "Margin", "Background",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["Grid"] = Create("Grid", "WCL.Grid", WclControlKind.Grid,
                new[] { "Style", "Width", "Height", "Margin", "Background", "RowSpacing", "ColumnSpacing",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["StackPanel"] = Create("StackPanel", "WCL.StackPanel", WclControlKind.StackPanel,
                new[] { "Style", "Width", "Height", "Margin", "Background", "Orientation", "Spacing",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["Border"] = Create("Border", "WCL.Border", WclControlKind.Border,
                new[] { "Style", "Width", "Height", "Margin", "Padding", "Background", "Content",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" }),
            ["ContentPresenter"] = Create("ContentPresenter", "WCL.ContentPresenter", WclControlKind.ContentPresenter,
                new[] { "Style", "Width", "Height", "Margin", "Content", "HorizontalAlignment", "VerticalAlignment",
                    "IsEnabled", "Opacity", "Visibility" }),
            ["TextBlock"] = Create("TextBlock", "WCL.TextBlock", WclControlKind.TextBlock,
                new[] { "Style", "Width", "Height", "Margin", "Foreground", "Text", "Content", "TextWrapping",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["Button"] = Create("Button", "WCL.Button", WclControlKind.Button,
                new[] { "Style", "Width", "Height", "Margin", "Padding", "Background", "Foreground", "Content",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility", "Flyout", "Focusable", "TabIndex", "AutomationProperties.Name", "AutomationProperties.HelpText", "AutomationProperties.AutomationId" },
                new[] { "Click" }),
            ["CheckBox"] = Create("CheckBox", "WCL.CheckBox", WclControlKind.CheckBox,
                new[] { "Style", "Width", "Height", "Margin", "Content", "Foreground", "IsChecked", "IsThreeState",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" },
                new[] { "Click", "Checked", "Unchecked" }),
            ["ComboBox"] = Create("ComboBox", "WCL.ComboBox", WclControlKind.ComboBox,
                new[] { "Style", "Width", "Height", "Margin", "Foreground", "SelectedIndex", "ItemsSource", "DisplayMemberPath",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" },
                new[] { "SelectionChanged" }),
            ["ComboBoxItem"] = Create("ComboBoxItem", "WCL.ComboBoxItem", WclControlKind.ComboBoxItem,
                new[] { "Content", "IsEnabled" }),
            ["ItemsControl"] = Create("ItemsControl", "WCL.ItemsControl", WclControlKind.ItemsControl,
                new[] { "Style", "Width", "Height", "Margin", "Foreground", "ItemsSource", "DisplayMemberPath", "HorizontalAlignment",
                    "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["ListView"] = Create("ListView", "WCL.ListView", WclControlKind.ListView,
                new[] { "Style", "Width", "Height", "Margin", "SelectedIndex", "ItemsSource", "DisplayMemberPath", "HorizontalAlignment",
                    "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" },
                new[] { "SelectionChanged" }),
            ["ListViewItem"] = Create("ListViewItem", "WCL.ListViewItem", WclControlKind.ListViewItem,
                new[] { "Content", "IsEnabled" }),
            ["ScrollViewer"] = Create("ScrollViewer", "WCL.ScrollViewer", WclControlKind.ScrollViewer,
                new[] { "Style", "Width", "Height", "Margin", "Content", "HorizontalScrollBarVisibility",
                    "VerticalScrollBarVisibility", "BringIntoViewOnFocusChange", "HorizontalAlignment",
                    "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" }),
            ["MenuFlyoutItem"] = Create("MenuFlyoutItem", "WCL.MenuFlyoutItem", WclControlKind.MenuFlyoutItem,
                new[] { "Text", "Icon", "IsEnabled", "KeyboardAcceleratorTextOverride" }, new[] { "Click" }),
            ["ToggleMenuFlyoutItem"] = Create("ToggleMenuFlyoutItem", "WCL.ToggleMenuFlyoutItem", WclControlKind.ToggleMenuFlyoutItem,
                new[] { "Text", "Icon", "IsEnabled", "IsChecked", "KeyboardAcceleratorTextOverride" }, new[] { "Click" }),
            ["RadioMenuFlyoutItem"] = Create("RadioMenuFlyoutItem", "WCL.RadioMenuFlyoutItem", WclControlKind.RadioMenuFlyoutItem,
                new[] { "Text", "Icon", "IsEnabled", "IsChecked", "GroupName", "KeyboardAcceleratorTextOverride" }, new[] { "Click" }),
            ["MenuFlyoutSubItem"] = Create("MenuFlyoutSubItem", "WCL.MenuFlyoutSubItem", WclControlKind.MenuFlyoutSubItem,
                new[] { "Text", "Icon", "IsEnabled", "KeyboardAcceleratorTextOverride" }),
            ["MenuFlyoutSeparator"] = Create("MenuFlyoutSeparator", "WCL.MenuFlyoutSeparator", WclControlKind.MenuFlyoutSeparator,
                Array.Empty<string>()),
            ["TextBox"] = Create("TextBox", "WCL.TextBox", WclControlKind.TextBox,
                new[] { "Style", "Width", "Height", "Margin", "Padding", "Background", "Foreground", "Text", "TextWrapping", "AcceptsReturn",
                    "HorizontalAlignment", "VerticalAlignment", "IsEnabled", "Opacity", "Visibility" })
        };

    public static IReadOnlyCollection<WclTypeDescriptor> SupportedTypes => Types.Values.ToArray();

    public static WclTypeDescriptor Resolve(WclElement element)
    {
        if (!string.Equals(element.NamespaceUri, PresentationNamespace, StringComparison.Ordinal))
        {
            throw new WclException(
                $"The namespace '{element.NamespaceUri}' is not supported by WCL.",
                element.Source);
        }

        if (!Types.TryGetValue(element.TypeName, out var descriptor))
            throw new WclException($"Unsupported XAML element '{element.TypeName}'.", element.Source);

        foreach (var property in element.Properties)
        {
            if (IsSupportedGridAttachedProperty(property.Name))
                continue;

            if (!descriptor.SupportedProperties.Contains(property.Name))
            {
                throw new WclException(
                    $"Property '{property.Name}' is not supported on '{element.TypeName}'.",
                    property.Source);
            }
        }

        foreach (var propertyElement in element.PropertyElements)
        {
            var isGridDefinitions = descriptor.Kind == WclControlKind.Grid &&
                propertyElement.OwnerType == "Grid" &&
                propertyElement.Name is "RowDefinitions" or "ColumnDefinitions";
            var isResources = propertyElement.OwnerType == element.TypeName &&
                propertyElement.Name == "Resources";
            var isButtonFlyout = descriptor.Kind == WclControlKind.Button &&
                propertyElement.OwnerType == "Button" && propertyElement.Name == "Flyout" &&
                propertyElement.Items.Count > 0;
            var isContentTemplate = (descriptor.Kind is WclControlKind.Button or WclControlKind.ContentPresenter) &&
                propertyElement.OwnerType == element.TypeName &&
                propertyElement.Name == "ContentTemplate" &&
                propertyElement.DataTemplate is not null;
            var isItemTemplate = descriptor.Kind is WclControlKind.ItemsControl or WclControlKind.ListView or WclControlKind.ComboBox &&
                propertyElement.OwnerType == element.TypeName &&
                propertyElement.Name == "ItemTemplate" &&
                propertyElement.DataTemplate is not null;
            var isControlTemplate = descriptor.Kind is WclControlKind.Button or WclControlKind.CheckBox &&
                propertyElement.OwnerType == element.TypeName &&
                propertyElement.Name == "Template" &&
                propertyElement.ControlTemplate is not null;
            var isVisualStateGroups = propertyElement.OwnerType == "VisualStateManager" &&
                propertyElement.Name == "VisualStateGroups" &&
                propertyElement.VisualStateGroups is not null;
            var isMenuKeyboardAccelerators =
                (descriptor.Kind is WclControlKind.MenuFlyoutItem or WclControlKind.ToggleMenuFlyoutItem or
                    WclControlKind.RadioMenuFlyoutItem or WclControlKind.MenuFlyoutSubItem) &&
                propertyElement.OwnerType == element.TypeName &&
                propertyElement.Name == "KeyboardAccelerators";
            if (!isGridDefinitions && !isResources && !isContentTemplate && !isItemTemplate && !isControlTemplate &&
                !isVisualStateGroups && !isButtonFlyout && !isMenuKeyboardAccelerators)
            {
                throw new WclException(
                    $"Property element '{propertyElement.OwnerType}.{propertyElement.Name}' is not supported on '{element.TypeName}'.",
                    propertyElement.Source);
            }
        }

        foreach (var xamlEvent in element.Events)
        {
            if (!descriptor.SupportedEvents.Contains(xamlEvent.Name))
            {
                throw new WclException(
                    $"Event '{xamlEvent.Name}' is not supported on '{element.TypeName}'.",
                    xamlEvent.Source);
            }
        }

        return descriptor;
    }

    private static bool IsSupportedGridAttachedProperty(string name) => name is
        "Grid.Row" or "Grid.Column" or "Grid.RowSpan" or "Grid.ColumnSpan";

    private static WclTypeDescriptor Create(
        string xamlName,
        string wclName,
        WclControlKind kind,
        string[] properties,
        string[]? supportedEvents = null) =>
        new(
            xamlName,
            wclName,
            kind,
            properties.Concat(new[]
            {
                "Focusable",
                "TabIndex",
                "AutomationProperties.Name",
                "AutomationProperties.HelpText",
                "AutomationProperties.AutomationId"
            }).ToHashSet(StringComparer.Ordinal),
            (supportedEvents ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal));
}
