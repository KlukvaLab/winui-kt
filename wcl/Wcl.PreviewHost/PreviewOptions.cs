using Wcl.Theme;

namespace Wcl.PreviewHost;

internal sealed record PreviewOptions(string XamlPath, WclThemeVariant Theme)
{
    public static PreviewOptions Parse(IReadOnlyList<string> args)
    {
        string? path = null;
        var theme = WclThemeVariant.Light;

        for (var index = 0; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--xaml":
                    if (++index >= args.Count)
                        throw new ArgumentException("Expected a file path after --xaml.");
                    path = args[index];
                    break;

                case "--theme":
                    if (++index >= args.Count)
                        throw new ArgumentException("Expected light or dark after --theme.");
                    theme = args[index].ToLowerInvariant() switch
                    {
                        "light" => WclThemeVariant.Light,
                        "dark" => WclThemeVariant.Dark,
                        _ => throw new ArgumentException("Theme must be either light or dark.")
                    };
                    break;

                case "--help":
                case "-h":
                    throw new ArgumentException(
                        "Usage: Wcl.PreviewHost [--xaml file.xaml] [--theme light|dark]");

                default:
                    if (args[index].StartsWith("-", StringComparison.Ordinal))
                        throw new ArgumentException($"Unknown option '{args[index]}'.");
                    if (path is not null)
                        throw new ArgumentException("Specify only one XAML file.");
                    path = args[index];
                    break;
            }
        }

        path ??= Path.Combine(AppContext.BaseDirectory, "Samples", "Hello.xaml");
        return new PreviewOptions(Path.GetFullPath(path), theme);
    }
}
