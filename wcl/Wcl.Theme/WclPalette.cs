namespace Wcl.Theme;

/// <summary>Semantic color tokens shared by WCL control styles.</summary>
public sealed record WclPalette(
    string WindowBackground,
    string Surface,
    string Foreground,
    string Accent,
    string AccentHover,
    string AccentPressed,
    string Border,
    string HoverSurface,
    string PressedSurface,
    string DisabledSurface,
    string DisabledForeground,
    string Selection)
{
    public static WclPalette For(WclThemeVariant variant) => variant switch
    {
        WclThemeVariant.Light => new(
            "#FFF3F3F3", "#FFFFFFFF", "#FF1A1A1A", "#FF0067C0",
            "#FF005A9E", "#FF004578", "#FF8A8A8A", "#FFF8F8F8", "#FFE5E5E5", "#FFE0E0E0",
            "#FF8A8A8A", "#800067C0"),
        WclThemeVariant.Dark => new(
            "#FF202020", "#FF2B2B2B", "#FFF4F4F4", "#FF60CDFF",
            "#FF3A8FBF", "#FF246080", "#FF666666", "#FF353535", "#FF404040", "#FF3A3A3A",
            "#FF888888", "#8060CDFF"),
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
}
