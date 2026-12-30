using System.Reflection;

namespace Wcl.Runtime;

/// <summary>Backend-neutral base for controls whose visual tree is supplied by a ControlTemplate.</summary>
public class WclControl : WclContentControl
{
    public static readonly DependencyProperty<WclControlTemplate?> TemplateProperty =
        DependencyProperty<WclControlTemplate?>.Register<WclControl>(
            nameof(Template), new PropertyMetadata<WclControlTemplate?>(null, propertyChanged: OnTemplateChanged));

    public WclControlTemplate? Template { get => GetValue(TemplateProperty); set => SetValue(TemplateProperty, value); }

    private WclNameScope _templateNameScope = new();
    private IReadOnlyList<WclTemplatePartValidationIssue> _templatePartValidationIssues =
        Array.Empty<WclTemplatePartValidationIssue>();
    private IReadOnlyList<WclRuntimeDiagnostic> _templateDiagnostics =
        Array.Empty<WclRuntimeDiagnostic>();

    /// <summary>Gets the isolated namescope for the currently instantiated ControlTemplate.</summary>
    public WclNameScope TemplateNameScope => _templateNameScope;

    /// <summary>Finds a named element in the current template instance, or null when absent.</summary>
    public UIElement? FindTemplateName(string name) => _templateNameScope.FindName(name);

    /// <summary>Gets the validation issues found in the current template instance.</summary>
    public IReadOnlyList<WclTemplatePartValidationIssue> TemplatePartValidationIssues =>
        _templatePartValidationIssues;

    /// <summary>Gets stable runtime diagnostics for the currently applied template.</summary>
    public IReadOnlyList<WclRuntimeDiagnostic> TemplateDiagnostics => _templateDiagnostics;

    /// <summary>Raised after the diagnostic snapshot for the current template changes.</summary>
    public event EventHandler? TemplateDiagnosticsChanged;

    /// <summary>Gets a named child from the currently applied ControlTemplate.</summary>
    protected UIElement? GetTemplateChild(string childName) => _templateNameScope.FindName(childName);

    /// <summary>Gets a named child as the requested UIElement type.</summary>
    protected T? GetTemplateChild<T>(string childName) where T : UIElement =>
        GetTemplateChild(childName) as T;

    /// <summary>Called after a ControlTemplate has been instantiated and its namescope is ready.</summary>
    protected virtual void OnApplyTemplate() { }

    protected override UIElement? CreatePresentedContent()
    {
        if (Template is null)
        {
            _templateNameScope = new WclNameScope();
            return base.CreatePresentedContent();
        }

        var root = Template.Build(this);
        _templateNameScope = WclNameScope.CreateFromVisualTree(root);
        return root;
    }

    protected override void OnContentChanged()
    {
        if (Template is null)
        {
            base.OnContentChanged();
            return;
        }
        InvalidateMeasure();
        NotifyStateChanged();
    }

    private void ValidateTemplateParts()
    {
        if (Template is null)
        {
            SetTemplateDiagnostics(Array.Empty<WclTemplatePartValidationIssue>());
            return;
        }

        var issues = new List<WclTemplatePartValidationIssue>();
        foreach (var contract in GetType().GetCustomAttributes<WclTemplatePartAttribute>(inherit: true))
        {
            var part = GetTemplateChild(contract.Name);
            if (part is null)
            {
                if (contract.IsRequired)
                {
                    issues.Add(new WclTemplatePartValidationIssue(
                        contract.Name, contract.Type, null, WclTemplatePartValidationIssueKind.MissingRequired));
                }
                continue;
            }

            if (!contract.Type.IsInstanceOfType(part))
            {
                issues.Add(new WclTemplatePartValidationIssue(
                    contract.Name, contract.Type, part.GetType(), WclTemplatePartValidationIssueKind.TypeMismatch));
            }
        }

        SetTemplateDiagnostics(issues);
    }

    private void SetTemplateDiagnostics(IReadOnlyList<WclTemplatePartValidationIssue> issues)
    {
        _templatePartValidationIssues = Array.AsReadOnly(issues.ToArray());
        _templateDiagnostics = Array.AsReadOnly(issues.Select(issue => issue.ToDiagnostic()).ToArray());
        TemplateDiagnosticsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void OnTemplateChanged(DependencyObject target, WclControlTemplate? oldValue, WclControlTemplate? newValue)
    {
        var control = (WclControl)target;
        control.RefreshPresentedContent();
        control.ValidateTemplateParts();
        control.OnApplyTemplate();
    }
}

/// <summary>Backend-neutral button state and routed Click event.</summary>
public class WclButton : WclControl
{
    /// <summary>Raised after the platform backend reports an activation.</summary>
    public static readonly WclRoutedEvent ClickEvent =
        WclRoutedEvent.Register<WclButton>("Click", WclRoutingStrategy.Bubble);

    /// <summary>Raises the WCL Click event.</summary>
    public void RaiseClick() => RaiseEvent(new WclRoutedEventArgs(ClickEvent));
}

/// <summary>Backend-neutral two-state checkbox with routed state-change events.</summary>
public class WclCheckBox : WclControl
{
    public static readonly WclRoutedEvent ClickEvent =
        WclRoutedEvent.Register<WclCheckBox>("Click", WclRoutingStrategy.Bubble);

    public void RaiseClick() => RaiseEvent(new WclRoutedEventArgs(ClickEvent));

    public static readonly DependencyProperty<bool?> IsCheckedProperty =
        DependencyProperty<bool?>.Register<WclCheckBox>(
            nameof(IsChecked), new PropertyMetadata<bool?>(false, propertyChanged: OnIsCheckedChanged));

    public static readonly DependencyProperty<bool> IsThreeStateProperty =
        DependencyProperty<bool>.Register<WclCheckBox>(nameof(IsThreeState),
            new PropertyMetadata<bool>(false, propertyChanged: OnIsThreeStateChanged));

    public static readonly WclRoutedEvent CheckedEvent =
        WclRoutedEvent.Register<WclCheckBox>("Checked", WclRoutingStrategy.Bubble);
    public static readonly WclRoutedEvent UncheckedEvent =
        WclRoutedEvent.Register<WclCheckBox>("Unchecked", WclRoutingStrategy.Bubble);

    /// <summary>Gets or sets the checked state; null represents indeterminate.</summary>
    public bool? IsChecked { get => GetValue(IsCheckedProperty); set => SetValue(IsCheckedProperty, value); }

    /// <summary>Gets or sets whether user interaction cycles through the indeterminate state.</summary>
    public bool IsThreeState { get => GetValue(IsThreeStateProperty); set => SetValue(IsThreeStateProperty, value); }

    public void UpdateIsCheckedFromPlatform(bool? value)
    {
        if (IsChecked == value) return;
        IsChecked = value;
        NotifyBindingTargetValueChanged(nameof(IsChecked), value);
    }

    private static void OnIsCheckedChanged(DependencyObject target, bool? oldValue, bool? newValue)
    {
        var checkBox = (WclCheckBox)target;
        if (newValue == true)
            checkBox.RaiseEvent(new WclRoutedEventArgs(CheckedEvent));
        else if (newValue == false)
            checkBox.RaiseEvent(new WclRoutedEventArgs(UncheckedEvent));
        checkBox.NotifyStateChanged();
    }

    private static void OnIsThreeStateChanged(DependencyObject target, bool oldValue, bool newValue) =>
        ((WclCheckBox)target).NotifyStateChanged();
}

/// <summary>One static item in the initial WCL ListView subset.</summary>
public sealed record WclListViewItemData(string Content, bool IsEnabled = true);

/// <summary>Event arguments for a WCL ListView selection change.</summary>
public sealed class WclListViewSelectionChangedEventArgs : WclRoutedEventArgs
{
    public WclListViewSelectionChangedEventArgs(
        int oldSelectedIndex,
        int newSelectedIndex,
        WclListViewItemData? oldSelectedItem,
        WclListViewItemData? newSelectedItem)
        : base(WclListView.SelectionChangedEvent)
    {
        OldSelectedIndex = oldSelectedIndex;
        NewSelectedIndex = newSelectedIndex;
        OldSelectedItem = oldSelectedItem;
        NewSelectedItem = newSelectedItem;
    }

    public int OldSelectedIndex { get; }
    public int NewSelectedIndex { get; }
    public WclListViewItemData? OldSelectedItem { get; }
    public WclListViewItemData? NewSelectedItem { get; }
}

/// <summary>Backend-neutral ListView with static items and single index selection.</summary>
public class WclListView : WclControl
{
    public static readonly DependencyProperty<int> SelectedIndexProperty =
        DependencyProperty<int>.Register<WclListView>(
            nameof(SelectedIndex), new PropertyMetadata<int>(-1, value => value >= -1, OnSelectedIndexChanged));

    public static readonly WclRoutedEvent SelectionChangedEvent =
        WclRoutedEvent.Register<WclListView>("SelectionChanged", WclRoutingStrategy.Bubble);

    private IReadOnlyList<WclListViewItemData> _items = Array.AsReadOnly(Array.Empty<WclListViewItemData>());
    private System.Collections.Specialized.INotifyCollectionChanged? _observedSource;
    private System.Collections.IEnumerable? _itemsSource;
    private WclDataTemplate? _itemTemplate;
    private string _displayMemberPath = string.Empty;
    private IReadOnlyList<object?> _sourceItems = Array.Empty<object?>();

    public WclDataTemplate? ItemTemplate
    {
        get => _itemTemplate;
        set { if (ReferenceEquals(_itemTemplate, value)) return; _itemTemplate = value; NotifyStateChanged(); }
    }

    public string DisplayMemberPath
    {
        get => _displayMemberPath;
        set { value ??= string.Empty; if (_displayMemberPath == value) return; _displayMemberPath = value; RefreshItemsSource(); }
    }

    public IReadOnlyList<object?> SourceItems => _sourceItems;

    public System.Collections.IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            if (ReferenceEquals(_itemsSource, value)) return;
            if (_observedSource is not null) _observedSource.CollectionChanged -= OnSourceCollectionChanged;
            _itemsSource = value;
            _observedSource = value as System.Collections.Specialized.INotifyCollectionChanged;
            if (_observedSource is not null) _observedSource.CollectionChanged += OnSourceCollectionChanged;
            RefreshItemsSource();
        }
    }

    /// <summary>Gets the immutable snapshot of the ListView's static items.</summary>
    public IReadOnlyList<WclListViewItemData> Items => _items;

    /// <summary>Gets or sets the selected item index, or -1 when no item is selected.</summary>
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }

    /// <summary>Updates the selection from native user interaction and notifies TwoWay bindings.</summary>
    public void UpdateSelectedIndexFromPlatform(int value)
    {
        if (SelectedIndex == value) return;
        SelectedIndex = value;
        NotifyBindingTargetValueChanged(nameof(SelectedIndex), value);
    }

    /// <summary>Gets the selected item, or null when no item is selected.</summary>
    public WclListViewItemData? SelectedItem =>
        SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex] : null;

    /// <summary>Gets the original ItemsSource object at the selected index, or the static item when no source is active.</summary>
    public object? SelectedSourceItem =>
        SelectedIndex >= 0 && SelectedIndex < _sourceItems.Count ? _sourceItems[SelectedIndex] : null;

    /// <summary>Replaces all static items while retaining a valid selected index.</summary>
    public void SetItems(IEnumerable<WclListViewItemData> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemsSource = null;
        var oldIndex = SelectedIndex;
        var oldItem = SelectedItem;
        var replacement = items.ToArray();
        if (replacement.Any(item => item is null))
            throw new ArgumentException("ListView items cannot contain null entries.", nameof(items));

        if (oldIndex >= replacement.Length)
            SelectedIndex = -1;

        _sourceItems = replacement.Cast<object?>().ToArray();
        _items = Array.AsReadOnly(replacement);
        if (oldIndex >= 0 && oldIndex < replacement.Length && !Equals(oldItem, SelectedItem))
            RaiseSelectionChanged(oldIndex, oldIndex, oldItem, SelectedItem);

        NotifyStateChanged();
    }

    private void OnSourceCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args) => RefreshItemsSource();

    private void RefreshItemsSource()
    {
        if (_itemsSource is null)
        {
            _sourceItems = Array.Empty<object?>();
            _items = Array.AsReadOnly(Array.Empty<WclListViewItemData>());
            if (SelectedIndex >= 0) SelectedIndex = -1;
            NotifyStateChanged();
            return;
        }
        var sourceItems = _itemsSource.Cast<object?>().ToArray();
        var replacement = sourceItems.Select(item => new WclListViewItemData(ResolveDisplayValue(item), item is not null)).ToArray();
        if (SelectedIndex >= replacement.Length) SelectedIndex = -1;
        _sourceItems = sourceItems;
        _items = Array.AsReadOnly(replacement);
        NotifyStateChanged();
    }

    private string ResolveDisplayValue(object? item)
    {
        if (item is null) return string.Empty;
        if (string.IsNullOrWhiteSpace(DisplayMemberPath)) return item.ToString() ?? string.Empty;
        object? value = item;
        foreach (var segment in DisplayMemberPath.Split('.'))
            value = value?.GetType().GetProperty(segment)?.GetValue(value);
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static void OnSelectedIndexChanged(DependencyObject target, int oldValue, int newValue)
    {
        var listView = (WclListView)target;
        if (newValue >= listView.Items.Count)
            throw new ArgumentOutOfRangeException(nameof(newValue), newValue,
                "SelectedIndex must be -1 or refer to an existing ListView item.");
        listView.RaiseSelectionChanged(oldValue, newValue,
            listView.GetItem(oldValue), listView.GetItem(newValue));
        listView.NotifyStateChanged();
    }

    private WclListViewItemData? GetItem(int index) =>
        index >= 0 && index < _items.Count ? _items[index] : null;

    private void RaiseSelectionChanged(int oldIndex, int newIndex,
        WclListViewItemData? oldItem, WclListViewItemData? newItem) =>
        RaiseEvent(new WclListViewSelectionChangedEventArgs(oldIndex, newIndex, oldItem, newItem));
}

/// <summary>One static text item in the initial WCL ItemsControl subset.</summary>
public sealed record WclItemsControlItem(string Text);

/// <summary>Backend-neutral ItemsControl with a static list of text items.</summary>
public class WclItemsControl : WclControl
{
    private IReadOnlyList<WclItemsControlItem> _items = Array.AsReadOnly(Array.Empty<WclItemsControlItem>());
    private System.Collections.Specialized.INotifyCollectionChanged? _observedSource;
    private System.Collections.IEnumerable? _itemsSource;
    private WclDataTemplate? _itemTemplate;
    private string _displayMemberPath = string.Empty;

    /// <summary>Gets or sets the template used to materialize each source item.</summary>
    public WclDataTemplate? ItemTemplate
    {
        get => _itemTemplate;
        set { if (ReferenceEquals(_itemTemplate, value)) return; _itemTemplate = value; NotifyStateChanged(); }
    }

    /// <summary>Gets or sets the property path used to display source items when no ItemTemplate is set.</summary>
    public string DisplayMemberPath
    {
        get => _displayMemberPath;
        set { value ??= string.Empty; if (_displayMemberPath == value) return; _displayMemberPath = value; NotifyStateChanged(); }
    }

    /// <summary>Gets the current source objects without converting them to display text.</summary>
    public IReadOnlyList<object?> SourceItems => _itemsSource?.Cast<object?>().ToArray() ?? Array.Empty<object?>();

    /// <summary>Gets the immutable snapshot of the currently presented text items.</summary>
    public IReadOnlyList<WclItemsControlItem> Items => _items;

    /// <summary>Gets or sets the enumerable source. Observable collections are tracked for changes.</summary>
    public System.Collections.IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            if (ReferenceEquals(_itemsSource, value)) return;
            if (_observedSource is not null) _observedSource.CollectionChanged -= OnSourceCollectionChanged;
            _itemsSource = value;
            _observedSource = value as System.Collections.Specialized.INotifyCollectionChanged;
            if (_observedSource is not null) _observedSource.CollectionChanged += OnSourceCollectionChanged;
            RefreshItemsSource();
        }
    }

    /// <summary>Replaces all static text items and clears any bound source.</summary>
    public void SetItems(IEnumerable<WclItemsControlItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemsSource = null;
        SetSnapshot(items);
    }

    private void OnSourceCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args) => RefreshItemsSource();

    private void RefreshItemsSource() => SetSnapshot(_itemsSource is null
        ? Array.Empty<WclItemsControlItem>()
        : _itemsSource.Cast<object?>().Select(item => new WclItemsControlItem(item?.ToString() ?? string.Empty)));

    private void SetSnapshot(IEnumerable<WclItemsControlItem> items)
    {
        var replacement = items.ToArray();
        if (replacement.Any(item => item is null))
            throw new ArgumentException("ItemsControl items cannot contain null entries.", nameof(items));
        _items = Array.AsReadOnly(replacement);
        NotifyStateChanged();
    }
}

/// <summary>One static item in the initial WCL ComboBox subset.</summary>
public sealed record WclComboBoxItemData(string Content, bool IsEnabled = true);

/// <summary>Event arguments describing a ComboBox selection change.</summary>
public sealed class WclSelectionChangedEventArgs : WclRoutedEventArgs
{
    public WclSelectionChangedEventArgs(
        int oldSelectedIndex,
        int newSelectedIndex,
        WclComboBoxItemData? oldSelectedItem,
        WclComboBoxItemData? newSelectedItem)
        : base(WclComboBox.SelectionChangedEvent)
    {
        OldSelectedIndex = oldSelectedIndex;
        NewSelectedIndex = newSelectedIndex;
        OldSelectedItem = oldSelectedItem;
        NewSelectedItem = newSelectedItem;
    }

    public int OldSelectedIndex { get; }
    public int NewSelectedIndex { get; }
    public WclComboBoxItemData? OldSelectedItem { get; }
    public WclComboBoxItemData? NewSelectedItem { get; }
}

/// <summary>Backend-neutral ComboBox with a static item collection and index-based selection.</summary>
public class WclComboBox : WclControl
{
    public static readonly DependencyProperty<int> SelectedIndexProperty =
        DependencyProperty<int>.Register<WclComboBox>(
            nameof(SelectedIndex), new PropertyMetadata<int>(-1, value => value >= -1, OnSelectedIndexChanged));

    public static readonly WclRoutedEvent SelectionChangedEvent =
        WclRoutedEvent.Register<WclComboBox>("SelectionChanged", WclRoutingStrategy.Bubble);

    private IReadOnlyList<WclComboBoxItemData> _items = Array.AsReadOnly(Array.Empty<WclComboBoxItemData>());
    private System.Collections.Specialized.INotifyCollectionChanged? _observedSource;
    private System.Collections.IEnumerable? _itemsSource;
    private WclDataTemplate? _itemTemplate;
    private string _displayMemberPath = string.Empty;
    private IReadOnlyList<object?> _sourceItems = Array.Empty<object?>();

    public WclDataTemplate? ItemTemplate
    {
        get => _itemTemplate;
        set { if (ReferenceEquals(_itemTemplate, value)) return; _itemTemplate = value; NotifyStateChanged(); }
    }

    public string DisplayMemberPath
    {
        get => _displayMemberPath;
        set { value ??= string.Empty; if (_displayMemberPath == value) return; _displayMemberPath = value; RefreshItemsSource(); }
    }

    public IReadOnlyList<object?> SourceItems => _sourceItems;

    public System.Collections.IEnumerable? ItemsSource
    {
        get => _itemsSource;
        set
        {
            if (ReferenceEquals(_itemsSource, value)) return;
            if (_observedSource is not null) _observedSource.CollectionChanged -= OnSourceCollectionChanged;
            _itemsSource = value;
            _observedSource = value as System.Collections.Specialized.INotifyCollectionChanged;
            if (_observedSource is not null) _observedSource.CollectionChanged += OnSourceCollectionChanged;
            RefreshItemsSource();
        }
    }

    /// <summary>Gets the immutable display snapshot of ComboBox items.</summary>
    public IReadOnlyList<WclComboBoxItemData> Items => _items;

    /// <summary>Gets or sets the zero-based selected item index, or -1 when no item is selected.</summary>
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }

    /// <summary>Updates the selection from native user interaction and notifies TwoWay bindings.</summary>
    public void UpdateSelectedIndexFromPlatform(int value)
    {
        if (SelectedIndex == value) return;
        SelectedIndex = value;
        NotifyBindingTargetValueChanged(nameof(SelectedIndex), value);
    }

    /// <summary>Gets the selected display item, or null when no item is selected.</summary>
    public WclComboBoxItemData? SelectedItem =>
        SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex] : null;

    /// <summary>Gets the original ItemsSource object at the selected index.</summary>
    public object? SelectedSourceItem =>
        SelectedIndex >= 0 && SelectedIndex < _sourceItems.Count ? _sourceItems[SelectedIndex] : null;

    /// <summary>Replaces all static items while preserving a still-valid selected index.</summary>
    public void SetItems(IEnumerable<WclComboBoxItemData> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemsSource = null;
        var oldIndex = SelectedIndex;
        var oldItem = SelectedItem;
        var replacement = items.ToArray();
        if (replacement.Any(item => item is null))
            throw new ArgumentException("ComboBox items cannot contain null entries.", nameof(items));
        if (oldIndex >= replacement.Length) SelectedIndex = -1;
        _sourceItems = replacement.Cast<object?>().ToArray();
        _items = Array.AsReadOnly(replacement);
        if (oldIndex >= 0 && oldIndex < replacement.Length && !Equals(oldItem, SelectedItem))
            RaiseSelectionChanged(oldIndex, oldIndex, oldItem, SelectedItem);
        NotifyStateChanged();
    }

    private void OnSourceCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args) => RefreshItemsSource();

    private void RefreshItemsSource()
    {
        if (_itemsSource is null)
        {
            _sourceItems = Array.Empty<object?>();
            _items = Array.AsReadOnly(Array.Empty<WclComboBoxItemData>());
            if (SelectedIndex >= 0) SelectedIndex = -1;
            NotifyStateChanged();
            return;
        }
        var sourceItems = _itemsSource.Cast<object?>().ToArray();
        var replacement = sourceItems.Select(item => new WclComboBoxItemData(ResolveDisplayValue(item), item is not null)).ToArray();
        if (SelectedIndex >= replacement.Length) SelectedIndex = -1;
        _sourceItems = sourceItems;
        _items = Array.AsReadOnly(replacement);
        NotifyStateChanged();
    }

    private string ResolveDisplayValue(object? item)
    {
        if (item is null) return string.Empty;
        if (string.IsNullOrWhiteSpace(DisplayMemberPath)) return item.ToString() ?? string.Empty;
        object? value = item;
        foreach (var segment in DisplayMemberPath.Split('.'))
            value = value?.GetType().GetProperty(segment)?.GetValue(value);
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static void OnSelectedIndexChanged(DependencyObject target, int oldValue, int newValue)
    {
        var comboBox = (WclComboBox)target;
        if (newValue >= comboBox.Items.Count)
            throw new ArgumentOutOfRangeException(nameof(newValue), newValue,
                "SelectedIndex must be -1 or refer to an existing ComboBox item.");
        comboBox.RaiseSelectionChanged(oldValue, newValue,
            comboBox.GetItem(oldValue), comboBox.GetItem(newValue));
        comboBox.NotifyStateChanged();
    }

    private WclComboBoxItemData? GetItem(int index) =>
        index >= 0 && index < _items.Count ? _items[index] : null;

    private void RaiseSelectionChanged(int oldIndex, int newIndex,
        WclComboBoxItemData? oldItem, WclComboBoxItemData? newItem) =>
        RaiseEvent(new WclSelectionChangedEventArgs(oldIndex, newIndex, oldItem, newItem));
}

/// <summary>Scrollbar visibility policy exposed by the initial WCL ScrollViewer subset.</summary>
public enum WclScrollBarVisibility
{
    Disabled,
    Auto,
    Hidden,
    Visible
}

/// <summary>Backend-neutral content container with scroll-bar visibility settings.</summary>
public class WclScrollViewer : WclContentControl
{
    public static readonly DependencyProperty<WclScrollBarVisibility> HorizontalScrollBarVisibilityProperty =
        DependencyProperty<WclScrollBarVisibility>.Register<WclScrollViewer>(
            nameof(HorizontalScrollBarVisibility), new PropertyMetadata<WclScrollBarVisibility>(
                WclScrollBarVisibility.Auto, Enum.IsDefined, OnScrollPropertyChanged));

    public static readonly DependencyProperty<WclScrollBarVisibility> VerticalScrollBarVisibilityProperty =
        DependencyProperty<WclScrollBarVisibility>.Register<WclScrollViewer>(
            nameof(VerticalScrollBarVisibility), new PropertyMetadata<WclScrollBarVisibility>(
                WclScrollBarVisibility.Auto, Enum.IsDefined, OnScrollPropertyChanged));

    public static readonly DependencyProperty<bool> BringIntoViewOnFocusChangeProperty =
        DependencyProperty<bool>.Register<WclScrollViewer>(
            nameof(BringIntoViewOnFocusChange), new PropertyMetadata<bool>(true, propertyChanged: OnScrollPropertyChanged));

    /// <summary>Gets or sets the horizontal scrollbar visibility. Defaults to Auto.</summary>
    public WclScrollBarVisibility HorizontalScrollBarVisibility
    {
        get => GetValue(HorizontalScrollBarVisibilityProperty);
        set => SetValue(HorizontalScrollBarVisibilityProperty, value);
    }

    /// <summary>Gets or sets the vertical scrollbar visibility. Defaults to Auto.</summary>
    public WclScrollBarVisibility VerticalScrollBarVisibility
    {
        get => GetValue(VerticalScrollBarVisibilityProperty);
        set => SetValue(VerticalScrollBarVisibilityProperty, value);
    }

    /// <summary>Gets or sets whether the viewport scrolls to focused content. Defaults to true.</summary>
    public bool BringIntoViewOnFocusChange
    {
        get => GetValue(BringIntoViewOnFocusChangeProperty);
        set => SetValue(BringIntoViewOnFocusChangeProperty, value);
    }

    private static void OnScrollPropertyChanged<T>(DependencyObject target, T oldValue, T newValue) =>
        ((WclScrollViewer)target).NotifyStateChanged();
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

    /// <summary>Dependency property backing <see cref="TextWrapping"/>.</summary>
    public static readonly DependencyProperty<WclTextWrapping> TextWrappingProperty =
        DependencyProperty<WclTextWrapping>.Register<WclTextBox>(
            nameof(TextWrapping), new PropertyMetadata<WclTextWrapping>(WclTextWrapping.NoWrap,
                value => Enum.IsDefined(value), OnTextWrappingChanged));

    /// <summary>Dependency property backing <see cref="AcceptsReturn"/>.</summary>
    public static readonly DependencyProperty<bool> AcceptsReturnProperty =
        DependencyProperty<bool>.Register<WclTextBox>(
            nameof(AcceptsReturn), new PropertyMetadata<bool>(false, propertyChanged: OnAcceptsReturnChanged));

    /// <summary>Gets or sets the editable text.</summary>
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value ?? string.Empty); }
    /// <summary>Gets or sets inner padding.</summary>
    public WclThickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }
    /// <summary>Gets or sets whether text wraps at the available line width.</summary>
    public WclTextWrapping TextWrapping { get => GetValue(TextWrappingProperty); set => SetValue(TextWrappingProperty, value); }
    /// <summary>Gets or sets whether the editor accepts newline characters.</summary>
    public bool AcceptsReturn { get => GetValue(AcceptsReturnProperty); set => SetValue(AcceptsReturnProperty, value); }

    /// <summary>Updates text from a platform editing event without requiring backend-specific state.</summary>
    public event EventHandler? TextEdited;

    public void UpdateTextFromPlatform(string? text)
    {
        var normalized = text ?? string.Empty;
        if (string.Equals(Text, normalized, StringComparison.Ordinal)) return;
        Text = normalized;
        NotifyBindingTargetValueChanged(nameof(Text), normalized);
        TextEdited?.Invoke(this, EventArgs.Empty);
    }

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

    private static void OnTextWrappingChanged(DependencyObject target, WclTextWrapping oldValue, WclTextWrapping newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.NotifyStateChanged();
    }

    private static void OnAcceptsReturnChanged(DependencyObject target, bool oldValue, bool newValue)
    {
        var textBox = (WclTextBox)target;
        textBox.InvalidateMeasure();
        textBox.NotifyStateChanged();
    }
}

/// <summary>Controls whether a text block wraps text at its available line width.</summary>
public enum WclTextWrapping
{
    /// <summary>Keep text on a single line and allow it to extend beyond the available width.</summary>
    NoWrap,
    /// <summary>Wrap text at the available line width.</summary>
    Wrap
}

/// <summary>Backend-neutral text display control.</summary>
public class WclTextBlock : FrameworkElement
{
    /// <summary>Dependency property backing <see cref="Text"/>.</summary>
    public static readonly DependencyProperty<string> TextProperty =
        DependencyProperty<string>.Register<WclTextBlock>(
            nameof(Text), new PropertyMetadata<string>(string.Empty, propertyChanged: OnTextChanged));

    /// <summary>Dependency property backing <see cref="TextWrapping"/>.</summary>
    public static readonly DependencyProperty<WclTextWrapping> TextWrappingProperty =
        DependencyProperty<WclTextWrapping>.Register<WclTextBlock>(
            nameof(TextWrapping), new PropertyMetadata<WclTextWrapping>(WclTextWrapping.NoWrap,
                value => Enum.IsDefined(value), OnTextWrappingChanged));

    /// <summary>Gets or sets the displayed text.</summary>
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value ?? string.Empty); }

    /// <summary>Gets or sets whether text wraps at the available line width. Defaults to NoWrap.</summary>
    public WclTextWrapping TextWrapping { get => GetValue(TextWrappingProperty); set => SetValue(TextWrappingProperty, value); }

    private static void OnTextChanged(DependencyObject target, string oldValue, string newValue)
    {
        var textBlock = (WclTextBlock)target;
        textBlock.InvalidateMeasure();
        textBlock.NotifyStateChanged();
    }

    private static void OnTextWrappingChanged(DependencyObject target, WclTextWrapping oldValue, WclTextWrapping newValue)
    {
        var textBlock = (WclTextBlock)target;
        textBlock.InvalidateMeasure();
        textBlock.NotifyStateChanged();
    }
}
