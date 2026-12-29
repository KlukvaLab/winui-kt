using Avalonia.Controls.Presenters;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Wcl.Controls;

namespace Wcl.Theme;

public enum WclThemeVariant
{
    Light,
    Dark
}

/// <summary>
/// Small WCL-owned theme layer. Avalonia Fluent supplies the baseline control templates
/// and interaction states; WCL adds a few stable tokens and sizing defaults.
/// </summary>
public static class WclTheme
{
    public static void Apply(Application application, WclThemeVariant variant)
    {
        ArgumentNullException.ThrowIfNull(application);

        application.RequestedThemeVariant =
            variant == WclThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;

        var palette = variant == WclThemeVariant.Dark
            ? new WclPalette("#FF202020", "#FF2B2B2B", "#FFF4F4F4", "#FF60CDFF")
            : new WclPalette("#FFF3F3F3", "#FFFFFFFF", "#FF1A1A1A", "#FF0067C0");

        application.Resources["Wcl.WindowBackground"] = new SolidColorBrush(Color.Parse(palette.Window));
        application.Resources["Wcl.Surface"] = new SolidColorBrush(Color.Parse(palette.Surface));
        application.Resources["Wcl.Foreground"] = new SolidColorBrush(Color.Parse(palette.Foreground));
        application.Resources["Wcl.Accent"] = new SolidColorBrush(Color.Parse(palette.Accent));

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>())
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(Layoutable.MinWidthProperty, 64d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 6)),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4)),
                new Setter(TemplatedControl.TemplateProperty, CreateButtonTemplate())
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(variant == WclThemeVariant.Dark ? "#FF3A8FBF" : "#FF005A9E"))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":pressed"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(variant == WclThemeVariant.Dark ? "#FF246080" : "#FF004578"))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":disabled"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(variant == WclThemeVariant.Dark ? "#FF3A3A3A" : "#FFE0E0E0"))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(variant == WclThemeVariant.Dark ? "#FF888888" : "#FF8A8A8A")))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclTextBox>())
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 6))
            }
        });
    }

    private static FuncControlTemplate<WclButton> CreateButtonTemplate() =>
        new((button, _) => new Border
        {
            Name = "PART_Surface",
            [!Border.BackgroundProperty] = new TemplateBinding(TemplatedControl.BackgroundProperty),
            [!Border.BorderBrushProperty] = new TemplateBinding(TemplatedControl.BorderBrushProperty),
            [!Border.BorderThicknessProperty] = new TemplateBinding(TemplatedControl.BorderThicknessProperty),
            [!Border.CornerRadiusProperty] = new TemplateBinding(TemplatedControl.CornerRadiusProperty),
            [!Border.PaddingProperty] = new TemplateBinding(TemplatedControl.PaddingProperty),
            Child = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentControl.ContentTemplateProperty),
                [!ContentPresenter.ForegroundProperty] = new TemplateBinding(TemplatedControl.ForegroundProperty),
                [!ContentPresenter.HorizontalAlignmentProperty] = new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [!ContentPresenter.VerticalAlignmentProperty] = new TemplateBinding(ContentControl.VerticalContentAlignmentProperty),
                RecognizesAccessKey = true
            }
        });

    private sealed record WclPalette(
        string Window,
        string Surface,
        string Foreground,
        string Accent);
}
