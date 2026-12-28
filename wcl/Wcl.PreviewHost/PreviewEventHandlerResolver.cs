using Avalonia.Controls;
using Avalonia.Interactivity;
using Wcl.Avalonia;
using Wcl.IR;

namespace Wcl.PreviewHost;

/// <summary>
/// Tiny code-behind substitute for the standalone sample. This is intentionally
/// PreviewHost-only; application event binding belongs to the future Designer/runtime layer.
/// </summary>
internal sealed class PreviewEventHandlerResolver : IWclEventHandlerResolver
{
    public EventHandler<RoutedEventArgs> ResolveClick(string handlerName, WclElement source)
    {
        if (handlerName != "OnDemoButtonClick")
        {
            throw new WclException(
                $"PreviewHost does not define the Click handler '{handlerName}'.",
                source.Source);
        }

        return (sender, _) =>
        {
            if (sender is Button button)
                button.Content = "Clicked!";
        };
    }
}
