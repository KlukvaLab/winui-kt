using Avalonia;

namespace Wcl.Theme;

/// <summary>Shared geometry and sizing tokens for WCL's baseline controls.</summary>
public sealed record WclMetrics(
    double ButtonMinHeight,
    double ButtonMinWidth,
    Thickness ButtonPadding,
    double CheckBoxMinHeight,
    double CheckBoxIndicatorSize,
    CornerRadius CheckBoxIndicatorCornerRadius,
    double InputMinHeight,
    double ComboBoxMinWidth,
    Thickness InputPadding,
    double ComboBoxItemMinHeight,
    Thickness ComboBoxItemPadding,
    CornerRadius ControlCornerRadius,
    CornerRadius ItemCornerRadius,
    Thickness BorderThickness,
    Thickness FocusBorderThickness)
{
    /// <summary>The initial Fluent-inspired geometry shared by light and dark themes.</summary>
    public static WclMetrics Default { get; } = new(
        ButtonMinHeight: 32,
        ButtonMinWidth: 64,
        ButtonPadding: new Thickness(12, 6),
        CheckBoxMinHeight: 28,
        CheckBoxIndicatorSize: 18,
        CheckBoxIndicatorCornerRadius: new CornerRadius(3),
        InputMinHeight: 32,
        ComboBoxMinWidth: 120,
        InputPadding: new Thickness(10, 6),
        ComboBoxItemMinHeight: 32,
        ComboBoxItemPadding: new Thickness(10, 6),
        ControlCornerRadius: new CornerRadius(4),
        ItemCornerRadius: new CornerRadius(3),
        BorderThickness: new Thickness(1),
        FocusBorderThickness: new Thickness(2));
}
