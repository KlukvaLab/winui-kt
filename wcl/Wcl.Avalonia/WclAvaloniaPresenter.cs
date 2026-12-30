using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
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
        // The root presenter represents the Window content viewport. Child layout may
        // legitimately overflow (for example, a MinWidth track in a narrow window),
        // but pixels must not escape the window's client area.
        ClipToBounds = true;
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
        // A nested presenter is only the native visual host for a panel already
        // measured by its ancestor's WCL layout tree. Measuring its RuntimeRoot
        // again from Avalonia can overwrite the correct width constraint with a
        // stale native constraint and undo text wrapping after a window resize.
        if (Parent is WclAvaloniaPresenter)
            return availableSize;

        // Avalonia may measure Window content with an infinite constraint before
        // arranging it to the actual client area. WCL Grid must see the viewport
        // width during Measure so Auto rows can measure wrapped text at the width
        // that will actually be arranged. Otherwise the Star row is treated as Auto
        // during Measure and its stale track sizes can consume the lower viewport.
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            var clientSize = window.ClientSize;
            availableSize = new Size(
                double.IsPositiveInfinity(availableSize.Width) && clientSize.Width > 0
                    ? clientSize.Width : availableSize.Width,
                double.IsPositiveInfinity(availableSize.Height) && clientSize.Height > 0
                    ? clientSize.Height : availableSize.Height);
        }

        _runtimeRoot.Measure(new WclSize(availableSize.Width, availableSize.Height));
        return new Size(_runtimeRoot.DesiredSize.Width, _runtimeRoot.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // A nested presenter is a native host for a WCL panel that its parent has
        // already arranged. Keep nested presenters in the same viewport coordinate
        // space as the WCL tree; arranging the runtime root again here would reset
        // its child coordinates and apply the panel's margin a second time.
        if (Parent is not WclAvaloniaPresenter)
            _runtimeRoot.Arrange(new WclRect(0, 0, finalSize.Width, finalSize.Height));

        foreach (var child in _runtimeRoot.VisualChildren.OfType<FrameworkElement>())
        {
            if (WclAvaloniaControlSync.TryGetRegisteredNativeControl(child) is WclAvaloniaPresenter nestedPresenter)
                nestedPresenter.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        }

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



public interface IWclAvaloniaRuntimeControl
{
    /// <summary>Gets the native Avalonia control hosted by this runtime proxy.</summary>
    Control NativeControl { get; }
}

internal sealed class WclAvaloniaButtonProxy : WclButton, IWclAvaloniaRuntimeControl
{
    private bool _isPointerOver;
    private bool _isPressed;
    private bool _isFocused;

    public WclAvaloniaButtonProxy(Wcl.Controls.WclButton nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) =>
        {
            SyncToNative();
            UpdatePlatformVisualStates();
        };
        NativeControl.Click += (_, _) => RaiseClick();
        NativeControl.PropertyChanged += (_, args) =>
        {
            if (args.Property == InputElement.IsEffectivelyEnabledProperty)
                UpdatePlatformVisualStates();
        };
        NativeControl.PointerEntered += (_, _) =>
        {
            _isPointerOver = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerExited += (_, _) =>
        {
            _isPointerOver = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerPressed += (_, _) =>
        {
            if (IsEnabled)
                _isPressed = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerReleased += (_, _) =>
        {
            _isPressed = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerCaptureLost += (_, _) =>
        {
            _isPressed = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.GotFocus += (_, _) =>
        {
            _isFocused = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.LostFocus += (_, _) =>
        {
            _isFocused = false;
            UpdatePlatformVisualStates();
        };
        SyncToNative();
        UpdatePlatformVisualStates();
    }

    public Wcl.Controls.WclButton NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        NativeControl.Content = WclAvaloniaControlSync.GetNativeContent(PresentedContent);
        NativeControl.Padding = new Thickness(Padding.Left, Padding.Top, Padding.Right, Padding.Bottom);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }

    private void UpdatePlatformVisualStates()
    {
        var commonState = !NativeControl.IsEffectivelyEnabled ? "Disabled"
            : _isPressed ? "Pressed"
            : _isPointerOver ? "PointerOver"
            : "Normal";
        WclVisualStateManager.GoToState(this, "CommonStates", commonState);
        WclVisualStateManager.GoToState(this, "FocusStates", _isFocused ? "Focused" : "Unfocused");
    }
}

internal sealed class WclAvaloniaCheckBoxProxy : WclCheckBox, IWclAvaloniaRuntimeControl
{
    private bool _isPointerOver;
    private bool _isPressed;
    private bool _isFocused;

    public WclAvaloniaCheckBoxProxy(global::Wcl.Controls.WclCheckBox nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) =>
        {
            SyncToNative();
            UpdatePlatformVisualStates();
        };
        NativeControl.PropertyChanged += (_, args) =>
        {
            if (args.Property == global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty)
                UpdateIsCheckedFromPlatform(NativeControl.IsChecked);
            else if (args.Property == InputElement.IsEffectivelyEnabledProperty)
                UpdatePlatformVisualStates();
        };
        NativeControl.PointerEntered += (_, _) =>
        {
            _isPointerOver = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerExited += (_, _) =>
        {
            _isPointerOver = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerPressed += (_, _) =>
        {
            if (NativeControl.IsEffectivelyEnabled) _isPressed = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerReleased += (_, _) =>
        {
            _isPressed = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.PointerCaptureLost += (_, _) =>
        {
            _isPressed = false;
            UpdatePlatformVisualStates();
        };
        NativeControl.Click += (_, _) => RaiseClick();
        NativeControl.GotFocus += (_, _) =>
        {
            _isFocused = true;
            UpdatePlatformVisualStates();
        };
        NativeControl.LostFocus += (_, _) =>
        {
            _isFocused = false;
            UpdatePlatformVisualStates();
        };
        SyncToNative();
        UpdatePlatformVisualStates();
    }

    public global::Wcl.Controls.WclCheckBox NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdatePlatformVisualStates();
    }

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void UpdatePlatformVisualStates()
    {
        var commonState = !NativeControl.IsEffectivelyEnabled ? "Disabled"
            : _isPressed ? "Pressed"
            : _isPointerOver ? "PointerOver"
            : "Normal";
        var checkState = IsChecked switch
        {
            true => "Checked",
            null => "Indeterminate",
            _ => "Unchecked"
        };
        WclVisualStateManager.GoToState(this, "CommonStates", commonState);
        WclVisualStateManager.GoToState(this, "FocusStates", _isFocused ? "Focused" : "Unfocused");
        WclVisualStateManager.GoToState(this, "CheckStates", checkState);
    }

    private void SyncToNative()
    {
        NativeControl.IsThreeState = IsThreeState;
        NativeControl.IsChecked = IsChecked;
        NativeControl.Content = WclAvaloniaControlSync.GetNativeContent(PresentedContent);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaComboBoxProxy : Wcl.Runtime.WclComboBox, IWclAvaloniaRuntimeControl
{
    private IReadOnlyList<WclComboBoxItemData>? _nativeItemsSnapshot;
    private WclDataTemplate? _nativeTemplateSnapshot;
    private string? _nativeDisplayMemberPathSnapshot;
    private bool _syncing;
    private int _syncPending;
    private bool _isDetached;

    public WclAvaloniaComboBoxProxy(global::Wcl.Controls.WclComboBox nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        NativeControl.DetachedFromVisualTree += (_, _) => _isDetached = true;
        NativeControl.AttachedToVisualTree += (_, _) =>
        {
            _isDetached = false;
            SyncToNative();
        };
        StateChanged += (_, _) => SyncToNative();
        NativeControl.SelectionChanged += (_, _) =>
        {
            if (!_syncing) UpdateSelectedIndexFromPlatform(NativeControl.SelectedIndex);
        };
        SyncToNative();
    }

    public global::Wcl.Controls.WclComboBox NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        if (_isDetached) return;

        if (!Dispatcher.UIThread.CheckAccess())
        {
            // Coalesce bursts of worker-thread notifications. The callback reads the
            // latest Runtime state on the UI thread rather than capturing stale values.
            if (System.Threading.Interlocked.Exchange(ref _syncPending, 1) == 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    System.Threading.Interlocked.Exchange(ref _syncPending, 0);
                    if (!_isDetached) SyncToNative();
                });
            }
            return;
        }
        _syncing = true;
        try
        {
            if (!ReferenceEquals(_nativeItemsSnapshot, Items))
            {
                NativeControl.Items.Clear();
                if ((ItemTemplate is not null || !string.IsNullOrWhiteSpace(DisplayMemberPath)) && ItemsSource is not null)
                {
                    foreach (var item in SourceItems) NativeControl.Items.Add(item);
                }
                else
                {
                    foreach (var item in Items)
                        NativeControl.Items.Add(new global::Wcl.Controls.WclComboBoxItem { Content = item.Content, IsEnabled = item.IsEnabled });
                }
                _nativeItemsSnapshot = Items;
            }
            if (!ReferenceEquals(_nativeTemplateSnapshot, ItemTemplate) || _nativeDisplayMemberPathSnapshot != DisplayMemberPath)
            {
                NativeControl.ItemTemplate = ItemTemplate is not null
                    ? new FuncDataTemplate<object?>((item, _) =>
                    {
                        var built = ItemTemplate.Build(item);
                        return built is FrameworkElement runtimeElement ? WclAvaloniaControlSync.GetNativeContent(runtimeElement) : null;
                    }, supportsRecycling: false)
                    : string.IsNullOrWhiteSpace(DisplayMemberPath) ? null
                    : new FuncDataTemplate<object?>((_, _) => new TextBlock { [!TextBlock.TextProperty] = new Binding(DisplayMemberPath) }, supportsRecycling: false);
                _nativeTemplateSnapshot = ItemTemplate;
                _nativeDisplayMemberPathSnapshot = DisplayMemberPath;
            }
            NativeControl.SelectedIndex = SelectedIndex;
            WclAvaloniaControlSync.Sync(this, NativeControl);
        }
        finally { _syncing = false; }
    }
}

internal sealed class WclAvaloniaItemsControlProxy : Wcl.Runtime.WclItemsControl, IWclAvaloniaRuntimeControl
{
    private IReadOnlyList<WclItemsControlItem>? _nativeItemsSnapshot;
    private WclDataTemplate? _nativeTemplateSnapshot;
    private string? _nativeDisplayMemberPathSnapshot;
    private int _syncPending;
    private bool _isDetached;

    public WclAvaloniaItemsControlProxy(global::Wcl.Controls.WclItemsControl nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        NativeControl.DetachedFromVisualTree += (_, _) => _isDetached = true;
        NativeControl.AttachedToVisualTree += (_, _) =>
        {
            _isDetached = false;
            SyncToNative();
        };
        StateChanged += (_, _) => SyncToNative();
        SyncToNative();
    }

    public global::Wcl.Controls.WclItemsControl NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        if (_isDetached) return;

        if (!Dispatcher.UIThread.CheckAccess())
        {
            // Coalesce bursts of worker-thread notifications. The callback reads the
            // latest Runtime state on the UI thread rather than capturing stale values.
            if (System.Threading.Interlocked.Exchange(ref _syncPending, 1) == 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    System.Threading.Interlocked.Exchange(ref _syncPending, 0);
                    if (!_isDetached) SyncToNative();
                });
            }
            return;
        }
        if (!ReferenceEquals(_nativeItemsSnapshot, Items))
        {
            NativeControl.Items.Clear();
            if ((ItemTemplate is not null || !string.IsNullOrWhiteSpace(DisplayMemberPath)) && ItemsSource is not null)
            {
                foreach (var item in SourceItems)
                    NativeControl.Items.Add(item);
            }
            else
            {
                foreach (var item in Items)
                    NativeControl.Items.Add(item.Text);
            }
            _nativeItemsSnapshot = Items;
        }
        if (!ReferenceEquals(_nativeTemplateSnapshot, ItemTemplate) ||
            _nativeDisplayMemberPathSnapshot != DisplayMemberPath)
        {
            NativeControl.ItemTemplate = ItemTemplate is not null
                ? new FuncDataTemplate<object?>((item, _) =>
                {
                    var built = ItemTemplate.Build(item);
                    return built is FrameworkElement runtimeElement
                        ? WclAvaloniaControlSync.GetNativeContent(runtimeElement)
                        : null;
                }, supportsRecycling: false)
                : string.IsNullOrWhiteSpace(DisplayMemberPath) ? null
                : new FuncDataTemplate<object?>((_, _) =>
                    new TextBlock { [!TextBlock.TextProperty] = new Binding(DisplayMemberPath) }, supportsRecycling: false);
            _nativeTemplateSnapshot = ItemTemplate;
            _nativeDisplayMemberPathSnapshot = DisplayMemberPath;
        }
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaListViewProxy : Wcl.Runtime.WclListView, IWclAvaloniaRuntimeControl
{
    private IReadOnlyList<WclListViewItemData>? _nativeItemsSnapshot;
    private WclDataTemplate? _nativeTemplateSnapshot;
    private string? _nativeDisplayMemberPathSnapshot;
    private bool _syncing;
    private int _syncPending;
    private bool _isDetached;

    public WclAvaloniaListViewProxy(global::Wcl.Controls.WclListView nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        NativeControl.DetachedFromVisualTree += (_, _) => _isDetached = true;
        NativeControl.AttachedToVisualTree += (_, _) =>
        {
            _isDetached = false;
            SyncToNative();
        };
        StateChanged += (_, _) => SyncToNative();
        NativeControl.SelectionChanged += (_, _) =>
        {
            if (!_syncing)
                UpdateSelectedIndexFromPlatform(NativeControl.SelectedIndex);
        };
        SyncToNative();
    }

    public global::Wcl.Controls.WclListView NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        if (_isDetached) return;

        if (!Dispatcher.UIThread.CheckAccess())
        {
            // Coalesce bursts of worker-thread notifications. The callback reads the
            // latest Runtime state on the UI thread rather than capturing stale values.
            if (System.Threading.Interlocked.Exchange(ref _syncPending, 1) == 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    System.Threading.Interlocked.Exchange(ref _syncPending, 0);
                    if (!_isDetached) SyncToNative();
                });
            }
            return;
        }
        _syncing = true;
        try
        {
            if (!ReferenceEquals(_nativeItemsSnapshot, Items))
            {
                NativeControl.Items.Clear();
                if ((ItemTemplate is not null || !string.IsNullOrWhiteSpace(DisplayMemberPath)) && ItemsSource is not null)
                {
                    foreach (var item in SourceItems) NativeControl.Items.Add(item);
                }
                else
                {
                    foreach (var item in Items)
                        NativeControl.Items.Add(new global::Wcl.Controls.WclListViewItem { Content = item.Content, IsEnabled = item.IsEnabled });
                }
                _nativeItemsSnapshot = Items;
            }

            if (!ReferenceEquals(_nativeTemplateSnapshot, ItemTemplate) || _nativeDisplayMemberPathSnapshot != DisplayMemberPath)
            {
                NativeControl.ItemTemplate = ItemTemplate is not null
                    ? new FuncDataTemplate<object?>((item, _) =>
                    {
                        var built = ItemTemplate.Build(item);
                        return built is FrameworkElement runtimeElement ? WclAvaloniaControlSync.GetNativeContent(runtimeElement) : null;
                    }, supportsRecycling: false)
                    : string.IsNullOrWhiteSpace(DisplayMemberPath) ? null
                    : new FuncDataTemplate<object?>((_, _) => new TextBlock { [!TextBlock.TextProperty] = new Binding(DisplayMemberPath) }, supportsRecycling: false);
                _nativeTemplateSnapshot = ItemTemplate;
                _nativeDisplayMemberPathSnapshot = DisplayMemberPath;
            }
            NativeControl.SelectedIndex = SelectedIndex;
            WclAvaloniaControlSync.Sync(this, NativeControl);
        }
        finally
        {
            _syncing = false;
        }
    }
}

internal sealed class WclAvaloniaScrollViewerProxy : WclScrollViewer, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaScrollViewerProxy(global::Wcl.Controls.WclScrollViewer nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        SyncToNative();
    }

    public global::Wcl.Controls.WclScrollViewer NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private static global::Avalonia.Controls.Primitives.ScrollBarVisibility ToAvaloniaVisibility(WclScrollBarVisibility value) => value switch
    {
        WclScrollBarVisibility.Disabled => global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        WclScrollBarVisibility.Auto => global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        WclScrollBarVisibility.Hidden => global::Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden,
        WclScrollBarVisibility.Visible => global::Avalonia.Controls.Primitives.ScrollBarVisibility.Visible,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private void SyncToNative()
    {
        NativeControl.HorizontalScrollBarVisibility = ToAvaloniaVisibility(HorizontalScrollBarVisibility);
        NativeControl.VerticalScrollBarVisibility = ToAvaloniaVisibility(VerticalScrollBarVisibility);
        NativeControl.BringIntoViewOnFocusChange = BringIntoViewOnFocusChange;
        NativeControl.Content = WclAvaloniaControlSync.GetNativeContent(PresentedContent);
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
        NativeControl.TextWrapping = TextWrapping == WclTextWrapping.Wrap
            ? global::Avalonia.Media.TextWrapping.Wrap
            : global::Avalonia.Media.TextWrapping.NoWrap;
        NativeControl.AcceptsReturn = AcceptsReturn;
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
        NativeControl.TextWrapping = TextWrapping == WclTextWrapping.Wrap
            ? global::Avalonia.Media.TextWrapping.Wrap
            : global::Avalonia.Media.TextWrapping.NoWrap;
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaBorderProxy : WclBorder, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaBorderProxy(Border nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        LayoutInvalidated += (_, args) =>
        {
            if (args.Kind == WclLayoutInvalidationKind.Measure)
                NativeControl.InvalidateMeasure();
            else
                NativeControl.InvalidateArrange();
        };
        SyncToNative();
    }

    public Border NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        NativeControl.Padding = new Thickness(Padding.Left, Padding.Top, Padding.Right, Padding.Bottom);
        NativeControl.Child = WclAvaloniaControlSync.GetNativeContent(PresentedContent);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal sealed class WclAvaloniaContentPresenterProxy : WclContentPresenter, IWclAvaloniaRuntimeControl
{
    public WclAvaloniaContentPresenterProxy(Border nativeControl)
    {
        NativeControl = nativeControl ?? throw new ArgumentNullException(nameof(nativeControl));
        StateChanged += (_, _) => SyncToNative();
        LayoutInvalidated += (_, args) =>
        {
            if (args.Kind == WclLayoutInvalidationKind.Measure)
                NativeControl.InvalidateMeasure();
            else
                NativeControl.InvalidateArrange();
        };
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }

    public Border NativeControl { get; }
    Control IWclAvaloniaRuntimeControl.NativeControl => NativeControl;

    protected override WclSize MeasureOverride(WclSize availableSize)
    {
        NativeControl.Measure(new Size(availableSize.Width, availableSize.Height));
        _ = base.MeasureOverride(availableSize);
        return new WclSize(NativeControl.DesiredSize.Width, NativeControl.DesiredSize.Height);
    }

    protected override void ArrangeOverride(WclSize finalSize)
    {
        base.ArrangeOverride(finalSize);
        NativeControl.Arrange(new Rect(ArrangedRect.X, ArrangedRect.Y, finalSize.Width, finalSize.Height));
    }

    private void SyncToNative()
    {
        NativeControl.Child = WclAvaloniaControlSync.GetNativeContent(PresentedContent);
        WclAvaloniaControlSync.Sync(this, NativeControl);
    }
}

internal static class WclAvaloniaControlSync
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, NativeControlHolder> NativeControls = new();

    public static void RegisterNativeControl(UIElement source, Control target)
    {
        NativeControls.Remove(source);
        NativeControls.Add(source, new NativeControlHolder(target));
    }

    public static Control? TryGetRegisteredNativeControl(UIElement source) =>
        NativeControls.TryGetValue(source, out var holder) ? holder.Control : null;

    public static Control? GetNativeContent(UIElement? source)
    {
        if (source is null)
            return null;
        if (source is IWclAvaloniaRuntimeControl runtimeControl)
            return runtimeControl.NativeControl;
        if (NativeControls.TryGetValue(source, out var holder))
            return holder.Control;

        if (source is WclTextBlock textBlock)
        {
            var nativeText = new TextBlock { Text = textBlock.Text };
            Sync(textBlock, nativeText);
            textBlock.StateChanged += (_, _) =>
            {
                nativeText.Text = textBlock.Text;
                Sync(textBlock, nativeText);
            };
            RegisterNativeControl(textBlock, nativeText);
            return nativeText;
        }

        return null;
    }

    public static void Sync(FrameworkElement source, Control target)
    {
        target.IsEnabled = source.IsEnabled;
        target.Opacity = source.Opacity;
        if (source.Focusable is { } focusable) target.Focusable = focusable;
        else target.ClearValue(InputElement.FocusableProperty);
        if (source.TabIndex is { } tabIndex) target.TabIndex = tabIndex;
        else target.ClearValue(InputElement.TabIndexProperty);
        if (source.AutomationName is { } automationName) AutomationProperties.SetName(target, automationName);
        else target.ClearValue(AutomationProperties.NameProperty);
        if (source.AutomationHelpText is { } automationHelpText) AutomationProperties.SetHelpText(target, automationHelpText);
        else target.ClearValue(AutomationProperties.HelpTextProperty);
        if (source.AutomationId is { } automationId) AutomationProperties.SetAutomationId(target, automationId);
        else target.ClearValue(AutomationProperties.AutomationIdProperty);
        target.IsVisible = source.Visibility == WclVisibility.Visible;
        target.Width = source.Width;
        target.Height = source.Height;
        // WCL Runtime owns Margin and has already incorporated it into ArrangedRect.
        // Copying it to the native control would make Avalonia apply the same inset again.
        target.Margin = default;
        target.HorizontalAlignment = source.HorizontalAlignment switch
        {
            WclHorizontalAlignment.Left => HorizontalAlignment.Left,
            WclHorizontalAlignment.Center => HorizontalAlignment.Center,
            WclHorizontalAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Stretch
        };
        target.VerticalAlignment = source.VerticalAlignment switch
        {
            WclVerticalAlignment.Top => VerticalAlignment.Top,
            WclVerticalAlignment.Center => VerticalAlignment.Center,
            WclVerticalAlignment.Bottom => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Stretch
        };
    }

    private sealed record NativeControlHolder(Control Control);
}
