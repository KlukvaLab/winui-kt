using Avalonia;
using Avalonia.Controls;
using Wcl.Runtime;

namespace Wcl.Avalonia;

/// <summary>
/// Avalonia host for a WCL-owned layout tree. Native Avalonia controls provide leaf
/// measurement and rendering; WCL panels decide the geometry and cell placement.
/// </summary>
public sealed class WclAvaloniaPresenter : Panel
{
    private readonly WclPanel _runtimeRoot;

    internal WclAvaloniaPresenter(WclPanel runtimeRoot, IReadOnlyList<Control> nativeControls)
    {
        _runtimeRoot = runtimeRoot ?? throw new ArgumentNullException(nameof(runtimeRoot));
        _runtimeRoot.LayoutInvalidated += OnRuntimeLayoutInvalidated;
        _runtimeRoot.StateChanged += (_, _) => WclAvaloniaControlSync.Sync(_runtimeRoot, this);
        WclAvaloniaControlSync.Sync(_runtimeRoot, this);
        foreach (var nativeControl in nativeControls)
            Children.Add(nativeControl);
    }

    /// <summary>Gets the backend-neutral layout root rendered by this presenter.</summary>
    public WclPanel RuntimeRoot => _runtimeRoot;

    private void OnRuntimeLayoutInvalidated(object? sender, WclLayoutInvalidatedEventArgs args)
    {
        if (args.Kind == WclLayoutInvalidationKind.Measure)
            InvalidateMeasure();
        else
            InvalidateArrange();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _runtimeRoot.Measure(new WclSize(availableSize.Width, availableSize.Height));
        return new Size(_runtimeRoot.DesiredSize.Width, _runtimeRoot.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _runtimeRoot.Arrange(new WclRect(0, 0, finalSize.Width, finalSize.Height));
        return finalSize;
    }
}

internal sealed class WclAvaloniaElementProxy(Control nativeControl) : FrameworkElement
{
    public Control NativeControl { get; } = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }
}


internal interface IWclAvaloniaRuntimeControl
{
    Control NativeControl { get; }
}

internal sealed class WclAvaloniaButtonProxy : WclButton, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaButtonProxy(Wcl.Controls.WclButton nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        NativeControl.Click += (_, _) => RaiseClick();
        SyncToNative();
    }

    public Wcl.Controls.WclButton NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize) =>
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));

    private void SyncToNative()
    {
        NativeControl.Content = Content;
        NativeControl.Padding = new Thickness(Padding.Left, Padding.Top, Padding.Right, Padding.Bottom);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaTextBoxProxy : WclTextBox, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaTextBoxProxy(Wcl.Controls.WclTextBox nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        NativeControl.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBox.TextProperty)
                UpdateTextFromPlatform(NativeControl.Text);
        };
        SyncToNative();
    }

    public Wcl.Controls.WclTextBox NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize) =>
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));

    private void SyncToNative()
    {
        if (NativeControl.Text != Text) NativeControl.Text = Text;
        NativeControl.Padding = new Thickness(Padding.Left, Padding.Top, Padding.Right, Padding.Bottom);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaTextBlockProxy : WclTextBlock, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaTextBlockProxy(TextBlock nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        SyncToNative();
    }

    public TextBlock NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize) =>
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));

    private void SyncToNative()
    {
        NativeControl.Text = Text;
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal static class WclAvaloniaControlSync
{
    public static void Sync(FrameworkElement source, Control target)
    {
        target.IsEnabled = source.IsEnabled;
        target.Opacity = source.Opacity;
        target.IsVisible = source.Visibility == WclVisibility.Visible;
    }
}
