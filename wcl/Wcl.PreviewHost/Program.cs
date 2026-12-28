using Avalonia;
using Wcl.IR;
using Wcl.Parser;

namespace Wcl.PreviewHost;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            var options = PreviewOptions.Parse(args);
            var document = WclXamlParser.ParseFile(options.XamlPath);

            App.Document = document;
            App.Theme = options.Theme;

            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(Array.Empty<string>());
        }
        catch (WclException exception)
        {
            Console.Error.WriteLine($"WCL: {exception.Message}");
            return 2;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Preview Host failed: {exception}");
            return 1;
        }
    }

    private static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
