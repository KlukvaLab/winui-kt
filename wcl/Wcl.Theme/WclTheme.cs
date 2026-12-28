using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 6))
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

    private sealed record WclPalette(
        string Window,
        string Surface,
        string Foreground,
        string Accent);
}
