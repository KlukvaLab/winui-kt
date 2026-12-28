using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Theme;

namespace Wcl.PreviewHost;

internal sealed class App : Application
{
    public static WclDocument Document { get; set; } = null!;
    public static WclThemeVariant Theme { get; set; } = WclThemeVariant.Light;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        WclTheme.Apply(this, Theme);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new WclAvaloniaBuilder(new PreviewEventHandlerResolver())
                .BuildRuntimeWindow(Document);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
