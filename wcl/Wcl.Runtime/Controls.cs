namespace Wcl.Runtime;

/// <summary>Backend-neutral button state and routed Click event.</summary>
public class WclButton : WclContentControl
{
    /// <summary>Raised after the platform backend reports an activation.</summary>
    public static readonly WclRoutedEvent ClickEvent =
        WclRoutedEvent.Register<WclButton>("Click", WclRoutingStrategy.Bubble);

    /// <summary>Raises the WCL Click event.</summary>
    public void RaiseClick() => RaiseEvent(new WclRoutedEventArgs(ClickEvent));
}

/// <summary>Backend-neutral editable text state.</summary>
public class WclTextBox : FrameworkElement
{
    public static readonly DependencyProperty<string> TextProperty =
        DependencyProperty<string>.Register<WclTextBox>(
            nameof(Text), new PropertyMetadata<string>(string.Empty, propertyChanged: OnTextChanged));

    public static readonly DependencyProperty<WclThickness> PaddingProperty =
        DependencyProperty<WclThickness>.Register<WclTextBox>(
            nameof(Padding), new PropertyMetadata<WclThickness>(default, value => value.IsValid, OnPaddingChanged));

    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value ?? string.Empty); }
    public WclThickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }
    public void UpdateTextFromPlatform(string? text) => Text = text ?? string.Empty;

    private static void OnTextChanged(DependencyObject target, string oldValue, string newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.NotifyStateChanged();
    }

    private static void OnPaddingChanged(DependencyObject target, WclThickness oldValue, WclThickness newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.NotifyStateChanged();
    }
}

/// <summary>Backend-neutral text display state.</summary>
public class WclTextBlock : FrameworkElement
{
    public static readonly DependencyProperty<string> TextProperty =
        DependencyProperty<string>.Register<WclTextBlock>(
            nameof(Text), new PropertyMetadata<string>(string.Empty, propertyChanged: OnTextChanged));

    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value ?? string.Empty); }

    private static void OnTextChanged(DependencyObject target, string oldValue, string newValue)
    {
        var textBlock = (WclTextBlock)target;
        textBlock.InvalidateMeasure();
        textBlock.NotifyStateChanged();
    }
}
