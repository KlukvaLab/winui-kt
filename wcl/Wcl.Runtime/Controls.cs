namespace Wcl.Runtime;

/// <summary>Backend-neutral button state and routed Click event.</summary>
public class WclButton : FrameworkElement
{
    /// <summary>Dependency property backing <see cref="Content"/>.</summary>
    public static readonly DependencyProperty<string> ContentProperty =
        DependencyProperty<string>.Register<WclButton>(
            nameof(Content), new PropertyMetadata<string>(string.Empty, propertyChanged: OnContentChanged));

    /// <summary>Dependency property backing <see cref="Padding"/>.</summary>
    public static readonly DependencyProperty<WclThickness> PaddingProperty =
        DependencyProperty<WclThickness>.Register<WclButton>(
            nameof(Padding), new PropertyMetadata<WclThickness>(default, value => value.IsValid, OnPaddingChanged));

    /// <summary>Raised after the platform backend reports an activation.</summary>
    public static readonly WclRoutedEvent ClickEvent =
        WclRoutedEvent.Register<WclButton>("Click", WclRoutingStrategy.Bubble);

    /// <summary>Raised when a runtime property changes and a backend should refresh its view.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Gets or sets the button's textual content.</summary>
    public string Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value ?? string.Empty); }

    /// <summary>Gets or sets inner padding.</summary>
    public WclThickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    /// <summary>Raises the WCL Click event.</summary>
    public void RaiseClick() => RaiseEvent(new WclRoutedEventArgs(ClickEvent));

    private static void OnContentChanged(DependencyObject target, string oldValue, string newValue)
    {
        var button = (WclButton)target;
        button.InvalidateMeasure();
        button.StateChanged?.Invoke(target, EventArgs.Empty);
    }

    private static void OnPaddingChanged(DependencyObject target, WclThickness oldValue, WclThickness newValue)
    {
        var button = (WclButton)target;
        button.InvalidateMeasure();
        button.StateChanged?.Invoke(target, EventArgs.Empty);
    }
}

/// <summary>Backend-neutral editable text state.</summary>
public class WclTextBox : FrameworkElement
{
    /// <summary>Dependency property backing <see cref="Text"/>.</summary>
    public static readonly DependencyProperty<string> TextProperty =
        DependencyProperty<string>.Register<WclTextBox>(
            nameof(Text), new PropertyMetadata<string>(string.Empty, propertyChanged: OnTextChanged));

    /// <summary>Dependency property backing <see cref="Padding"/>.</summary>
    public static readonly DependencyProperty<WclThickness> PaddingProperty =
        DependencyProperty<WclThickness>.Register<WclTextBox>(
            nameof(Padding), new PropertyMetadata<WclThickness>(default, value => value.IsValid, OnPaddingChanged));

    /// <summary>Raised when runtime text or padding changes and a backend should refresh its view.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Gets or sets the editable text.</summary>
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value ?? string.Empty); }

    /// <summary>Gets or sets inner padding.</summary>
    public WclThickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    /// <summary>Updates text from a platform editing event without requiring backend-specific state.</summary>
    public void UpdateTextFromPlatform(string? text) => Text = text ?? string.Empty;

    private static void OnTextChanged(DependencyObject target, string oldValue, string newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.StateChanged?.Invoke(target, EventArgs.Empty);
    }

    private static void OnPaddingChanged(DependencyObject target, WclThickness oldValue, WclThickness newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.StateChanged?.Invoke(target, EventArgs.Empty);
    }
}
