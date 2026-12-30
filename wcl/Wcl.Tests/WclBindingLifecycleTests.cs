using System.ComponentModel;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class WclBindingLifecycleTests
{
    [Fact]
    public void DisposeDetachesEveryObservableSegmentAndStopsUpdates()
    {
        var nested = new ObservableValue("first");
        var source = new ObservablePath(nested);
        var target = new WclTextBlock { DataContext = source };
        var applied = new List<string?>();
        var binding = WclBindingExpression.Bind(target, "Nested.Value", value =>
        {
            var text = value?.ToString();
            applied.Add(text);
            target.Text = text ?? string.Empty;
        });

        Assert.Equal("first", target.Text);
        Assert.Equal(1, source.ActiveSubscriptions);
        Assert.Equal(1, nested.ActiveSubscriptions);

        binding.Dispose();
        binding.Dispose();

        Assert.Equal(0, source.ActiveSubscriptions);
        Assert.Equal(0, nested.ActiveSubscriptions);
        nested.Value = "after-dispose";
        source.Nested = new ObservableValue("replacement");
        target.DataContext = new ObservablePath(new ObservableValue("new-context"));

        Assert.Equal("first", target.Text);
        Assert.Equal(new[] { "first" }, applied);
    }

    [Fact]
    public void ThrowingSubscriptionRemovalDoesNotPreventLaterPathCleanup()
    {
        var nested = new ObservableValue("value");
        var source = new ThrowingRemovePath(nested);
        var target = new WclTextBlock { DataContext = source };
        var binding = WclBindingExpression.Bind(target, "Nested.Value", value =>
            target.Text = value?.ToString() ?? string.Empty);

        Assert.Equal("value", target.Text);
        Assert.Equal(1, nested.ActiveSubscriptions);

        var exception = Record.Exception(binding.Dispose);

        Assert.Null(exception);
        Assert.Equal(0, nested.ActiveSubscriptions);
        binding.Dispose();
    }

    [Fact]
    public void DisposeBindingsRecursivelyReleasesDescendantBindings()
    {
        var root = new TestPanel();
        var child = new WclTextBlock();
        var source = new ObservableValue("attached");
        child.DataContext = source;
        root.AddChild(child);
        _ = WclBindingExpression.Bind(child, "Value", value => child.Text = value?.ToString() ?? string.Empty);

        Assert.Equal("attached", child.Text);
        Assert.Equal(1, source.ActiveSubscriptions);

        root.DisposeBindings();
        Assert.Equal(0, source.ActiveSubscriptions);

        source.Value = "detached";
        Assert.Equal("attached", child.Text);
    }

    [Fact]
    public void DisposeDetachesElementNameAndVisualTreeResolutionSubscriptions()
    {
        var scope = new WclNameScope();
        var source = new WclTextBlock { DataContext = new BindingData("first") };
        scope.Register("Source", source);
        var target = new WclTextBlock();
        var binding = WclBindingExpression.BindElementName(target, scope, "Source", "DataContext.Title",
            value => target.Text = value?.ToString() ?? string.Empty);

        Assert.Equal("first", target.Text);
        binding.Dispose();
        source.DataContext = new BindingData("after-dispose");
        scope.Unregister("Source", source);
        scope.Register("Source", new WclTextBlock { DataContext = new BindingData("replacement") });
        Assert.Equal("first", target.Text);

        var firstGrid = new WclGrid { Opacity = 0.25 };
        var secondGrid = new WclGrid { Opacity = 0.75 };
        var subtree = new TestPanel();
        var relativeTarget = new WclTextBlock();
        subtree.AddChild(relativeTarget);
        firstGrid.AddChild(subtree);
        var relative = WclBindingExpression.BindRelativeSource(relativeTarget, "Grid", 1, "Opacity",
            value => relativeTarget.Text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);

        Assert.Equal("0.25", relativeTarget.Text);
        relative.Dispose();
        firstGrid.RemoveChild(subtree);
        secondGrid.AddChild(subtree);
        secondGrid.Opacity = 0.9;
        Assert.Equal("0.25", relativeTarget.Text);
    }

    [Fact]
    public void ElementNameAndRelativeSourceBindingsApplyRestrictedPropertyPolicy()
    {
        var scope = new WclNameScope();
        var source = new WclTextBlock { DataContext = new BindingData("secret") };
        scope.Register("Source", source);
        var elementTarget = new WclTextBlock();
        _ = WclBindingExpression.BindElementName(elementTarget, scope, "Source", "DataContext.Title",
            value => elementTarget.Text = value?.ToString() ?? string.Empty,
            fallbackValue: "blocked", hasFallbackValue: true,
            propertyAccessPolicy: property => property.Name == "DataContext");

        Assert.Equal("blocked", elementTarget.Text);

        var grid = new WclGrid { Opacity = 0.4 };
        var panel = new TestPanel();
        var relativeTarget = new WclTextBlock();
        panel.AddChild(relativeTarget);
        grid.AddChild(panel);
        _ = WclBindingExpression.BindRelativeSource(relativeTarget, "Grid", 1, "Opacity",
            value => relativeTarget.Text = value?.ToString() ?? string.Empty,
            fallbackValue: "blocked", hasFallbackValue: true,
            propertyAccessPolicy: _ => false);

        Assert.Equal("blocked", relativeTarget.Text);
    }

    [Fact]
    public void FailedVisualContentReplacementKeepsPreviousBindingsAlive()
    {
        var source = new ObservableValue("before");
        var previousVisual = new WclTextBlock { DataContext = source };
        _ = WclBindingExpression.Bind(previousVisual, "Value",
            value => previousVisual.Text = value?.ToString() ?? string.Empty);
        var presenter = new WclContentPresenter { Content = previousVisual };
        var otherParent = new TestPanel();
        var alreadyParentedVisual = new WclTextBlock();
        otherParent.AddChild(alreadyParentedVisual);

        Assert.Equal("before", previousVisual.Text);
        Assert.Equal(1, source.ActiveSubscriptions);
        Assert.Throws<InvalidOperationException>(() => presenter.Content = alreadyParentedVisual);

        Assert.Same(previousVisual, presenter.PresentedContent);
        Assert.Equal(1, source.ActiveSubscriptions);
        source.Value = "after-failed-replacement";
        Assert.Equal("after-failed-replacement", previousVisual.Text);
    }

    [Fact]
    public void ReusingSamePresentedVisualKeepsItsBindingsAlive()
    {
        var source = new ObservableValue("before");
        var visual = new WclTextBlock { DataContext = source };
        var presenter = new WclContentPresenter
        {
            ContentTemplate = new WclDataTemplate(_ => visual)
        };
        _ = WclBindingExpression.Bind(visual, "Value",
            value => visual.Text = value?.ToString() ?? string.Empty);

        Assert.Equal(1, source.ActiveSubscriptions);
        presenter.Content = new object();

        Assert.Same(visual, presenter.PresentedContent);
        Assert.Equal(1, source.ActiveSubscriptions);
        source.Value = "after-reuse";
        Assert.Equal("after-reuse", visual.Text);
    }

    [Fact]
    public void ReplacingDataTemplateContentDisposesBindingsFromPreviousVisual()
    {
        var template = new WclDataTemplate(item =>
        {
            var text = new WclTextBlock { DataContext = item };
            _ = WclBindingExpression.Bind(text, "Value", value => text.Text = value?.ToString() ?? string.Empty);
            return text;
        });
        var presenter = new WclContentPresenter { ContentTemplate = template };
        var first = new ObservableValue("first item");
        var second = new ObservableValue("second item");

        presenter.Content = first;
        var firstVisual = Assert.IsType<WclTextBlock>(presenter.PresentedContent);
        Assert.Equal("first item", firstVisual.Text);
        Assert.Equal(1, first.ActiveSubscriptions);

        presenter.Content = second;
        var secondVisual = Assert.IsType<WclTextBlock>(presenter.PresentedContent);
        Assert.Equal("second item", secondVisual.Text);
        Assert.Equal(0, first.ActiveSubscriptions);
        Assert.Equal(1, second.ActiveSubscriptions);

        first.Value = "detached update";
        Assert.Equal("first item", firstVisual.Text);
        Assert.Equal("second item", secondVisual.Text);
    }

    [Fact]
    public void DisposeDetachesGenericTwoWayTargetValueSubscription()
    {
        var source = new ObservableBoolean(true);
        var target = new WclCheckBox { DataContext = source };
        var binding = WclBindingExpression.Bind(target, "Value",
            value => target.IsChecked = value is true,
            twoWay: true,
            twoWayTargetPropertyName: nameof(WclCheckBox.IsChecked));

        Assert.True(target.IsChecked);
        Assert.Equal(1, source.ActiveSubscriptions);

        target.UpdateIsCheckedFromPlatform(false);
        Assert.False(source.Value);
        Assert.False(target.IsChecked);

        binding.Dispose();
        Assert.Equal(0, source.ActiveSubscriptions);
        target.UpdateIsCheckedFromPlatform(true);
        Assert.False(source.Value);
    }

    [Fact]
    public void OneTimeBindingDoesNotSubscribeToObservableSource()
    {
        var source = new ObservableValue("snapshot");
        var target = new WclTextBlock { DataContext = source };
        var binding = WclBindingExpression.Bind(target, "Value",
            value => target.Text = value?.ToString() ?? string.Empty, oneTime: true);

        Assert.Equal("snapshot", target.Text);
        Assert.Equal(0, source.ActiveSubscriptions);
        source.Value = "later";
        Assert.Equal("snapshot", target.Text);

        binding.Dispose();
    }

    [Fact]
    public void RejectsBindingPathsWithExcessiveDepth()
    {
        var target = new WclTextBlock();
        var path = string.Join('.', Enumerable.Repeat("Value", 33));

        Assert.Throws<ArgumentException>(() =>
            WclBindingExpression.Bind(target, path, _ => { }));
    }

    [Fact]
    public void FailedTwoWayInitializationCleansUpTargetAndSourceSubscriptions()
    {
        var source = new ThrowingGetterModel();
        var target = new WclTextBox { DataContext = source };

        var binding = WclBindingExpression.Bind(target, "Value", value => target.Text = value?.ToString() ?? string.Empty, twoWay: true);

        Assert.Equal(string.Empty, target.Text);
        Assert.Equal(0, source.ActiveSubscriptions);
        var exception = Record.Exception(() => target.UpdateTextFromPlatform("must-not-write"));
        Assert.Null(exception);
        Assert.Equal("initial", source.StoredValue);
        binding.Dispose();
    }

    [Fact]
    public void ThrowingTwoWaySetterDoesNotEscapeTargetInputEvent()
    {
        var source = new ThrowingSetterModel();
        var target = new WclTextBox { DataContext = source };
        using var binding = WclBindingExpression.Bind(target, "Value",
            value => target.Text = value?.ToString() ?? string.Empty, twoWay: true);

        var exception = Record.Exception(() => target.UpdateTextFromPlatform("new value"));

        Assert.Null(exception);
        Assert.Equal("initial", source.StoredValue);
    }

    [Fact]
    public void ThrowingGetterDuringNotificationFallsBackWithoutEscapingEvent()
    {
        var source = new ToggleThrowingGetterModel();
        var target = new WclTextBlock { DataContext = source };
        using var binding = WclBindingExpression.Bind(target, "Value", value => target.Text = value?.ToString() ?? "fallback");
        Assert.Equal("ok", target.Text);
        source.Throw = true;
        var exception = Record.Exception(() => source.NotifyValueChanged());
        Assert.Null(exception);
        Assert.Equal("fallback", target.Text);
    }

    [Fact]
    public void FailedInitialApplyCleansUpSourceSubscription()
    {
        var source = new ObservableValue("initial");
        var target = new WclTextBlock { DataContext = source };

        Assert.Throws<InvalidOperationException>(() =>
            WclBindingExpression.Bind(target, "Value", _ => throw new InvalidOperationException("target apply failed")));

        Assert.Equal(0, source.ActiveSubscriptions);
        source.Value = "after-failure";
    }

    private sealed class ThrowingSetterModel
    {
        public string StoredValue { get; private set; } = "initial";
        public string Value
        {
            get => StoredValue;
            set => throw new InvalidOperationException("setter failed");
        }
    }

    private sealed class ToggleThrowingGetterModel : INotifyPropertyChanged
    {
        public bool Throw { get; set; }
        public string Value => Throw ? throw new InvalidOperationException("getter failed") : "ok";
        public event PropertyChangedEventHandler? PropertyChanged;
        public void NotifyValueChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
    }

    private sealed class ObservableValue(string value) : INotifyPropertyChanged
    {
        private string _value = value;
        private PropertyChangedEventHandler? _propertyChanged;

        public int ActiveSubscriptions { get; private set; }

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                _propertyChanged += value;
                ActiveSubscriptions++;
            }
            remove
            {
                _propertyChanged -= value;
                ActiveSubscriptions--;
            }
        }
    }

    private sealed class ThrowingRemovePath(ObservableValue nested) : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? _propertyChanged;
        public ObservableValue Nested { get; } = nested;
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add => _propertyChanged += value;
            remove => throw new InvalidOperationException("custom event remove failed");
        }
    }

    private sealed class ObservablePath(ObservableValue nested) : INotifyPropertyChanged
    {
        private ObservableValue _nested = nested;
        private PropertyChangedEventHandler? _propertyChanged;

        public int ActiveSubscriptions { get; private set; }

        public ObservableValue Nested
        {
            get => _nested;
            set
            {
                if (ReferenceEquals(_nested, value)) return;
                _nested = value;
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Nested)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                _propertyChanged += value;
                ActiveSubscriptions++;
            }
            remove
            {
                _propertyChanged -= value;
                ActiveSubscriptions--;
            }
        }
    }

    private sealed class ObservableBoolean(bool value) : INotifyPropertyChanged
    {
        private bool _value = value;
        private PropertyChangedEventHandler? _propertyChanged;
        public int ActiveSubscriptions { get; private set; }
        public bool Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { _propertyChanged += value; ActiveSubscriptions++; }
            remove { _propertyChanged -= value; ActiveSubscriptions--; }
        }
    }

    private sealed class ThrowingGetterModel : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? _propertyChanged;
        public int ActiveSubscriptions { get; private set; }
        public string StoredValue { get; private set; } = "initial";
        public string Value
        {
            get => throw new InvalidOperationException("getter failed");
            set => StoredValue = value;
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                _propertyChanged += value;
                ActiveSubscriptions++;
            }
            remove
            {
                _propertyChanged -= value;
                ActiveSubscriptions--;
            }
        }
    }


    [Fact]
    public void RestrictedBindingPolicyOnlyInvokesExplicitlyAllowedProperties()
    {
        var source = new RestrictedBindingModel();
        var target = new WclTextBlock { DataContext = source };
        _ = WclBindingExpression.Bind(target, "Allowed", value => target.Text = value?.ToString() ?? string.Empty,
            propertyAccessPolicy: property => Attribute.IsDefined(property, typeof(WclBindingAccessibleAttribute), inherit: true));

        Assert.Equal("safe", target.Text);
        Assert.Equal(1, source.AllowedReads);

        var deniedTarget = new WclTextBlock { DataContext = source };
        _ = WclBindingExpression.Bind(deniedTarget, "Secret", value => deniedTarget.Text = value?.ToString() ?? "fallback",
            fallbackValue: "blocked", hasFallbackValue: true,
            propertyAccessPolicy: property => Attribute.IsDefined(property, typeof(WclBindingAccessibleAttribute), inherit: true));

        Assert.Equal("blocked", deniedTarget.Text);
        Assert.Equal(0, source.SecretReads);
    }

    [Fact]
    public void ThrowingBindingAccessPolicyFailsClosedWithoutInvokingGetter()
    {
        var source = new RestrictedBindingModel();
        var target = new WclTextBlock { DataContext = source };

        _ = WclBindingExpression.Bind(target, "Allowed",
            value => target.Text = value?.ToString() ?? string.Empty,
            fallbackValue: "policy-denied", hasFallbackValue: true,
            propertyAccessPolicy: _ => throw new InvalidOperationException("policy failed"));

        Assert.Equal("policy-denied", target.Text);
        Assert.Equal(0, source.AllowedReads);
    }

    [Fact]
    public void RestrictedBindingPolicyDoesNotSubscribeBeforeDenyingProperty()
    {
        var source = new RestrictedBindingModel();
        var target = new WclTextBlock { DataContext = source };

        _ = WclBindingExpression.Bind(target, "Secret", _ => { },
            propertyAccessPolicy: property => Attribute.IsDefined(property, typeof(WclBindingAccessibleAttribute), inherit: true));

        Assert.Equal(0, source.PropertyChangedAddCalls);
        Assert.Equal(0, source.SecretReads);
    }

    [Fact]
    public void RestrictedBindingPolicyAlsoBlocksTwoWayWrites()
    {
        var source = new RestrictedBindingModel();
        var target = new WclTextBox { DataContext = source };
        _ = WclBindingExpression.Bind(target, "Secret", _ => { }, twoWay: true,
            propertyAccessPolicy: property => Attribute.IsDefined(property, typeof(WclBindingAccessibleAttribute), inherit: true));

        target.Text = "attempted";
        Assert.Equal("unchanged", source.Secret);
    }

    private sealed class RestrictedBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private System.ComponentModel.PropertyChangedEventHandler? _propertyChanged;
        public int PropertyChangedAddCalls { get; private set; }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged
        {
            add { PropertyChangedAddCalls++; _propertyChanged += value; }
            remove { _propertyChanged -= value; }
        }
        public int AllowedReads { get; private set; }
        public int SecretReads { get; private set; }
        [WclBindingAccessible]
        public string Allowed { get { AllowedReads++; return "safe"; } }
        private string _secret = "unchanged";
        public string Secret { get { SecretReads++; return _secret; } set => _secret = value; }
    }

    private sealed record BindingData(string Title);

    private sealed class TestPanel : WclPanel { }
}
