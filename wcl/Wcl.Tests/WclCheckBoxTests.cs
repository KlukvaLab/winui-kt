using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Parser;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclCheckBoxTests
{
    public WclCheckBoxTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeCheckBoxSynchronizesStateAndRaisesRoutedEvents()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox Content="Accept terms" IsChecked="True"
                              Click="OnClick" Checked="OnChecked" Unchecked="OnUnchecked" />
                </StackPanel>
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        Assert.True(runtime.IsChecked);
        Assert.True(native.IsChecked);
        Assert.Equal("Accept terms", Assert.IsType<TextBlock>(native.Content).Text);

        native.IsChecked = false;
        Assert.False(runtime.IsChecked);
        runtime.IsChecked = true;
        Assert.True(native.IsChecked);

        native.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(new[] { "OnUnchecked", "OnChecked", "OnClick" }, resolver.InvokedHandlers);
    }

    [Fact]
    public void RuntimeCheckBoxSupportsIndeterminateStateAndThreeStateCycling()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox Content="Select all" IsThreeState="True" IsChecked="True" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        Assert.True(runtime.IsThreeState);
        Assert.True(native.IsThreeState);
        Assert.True(runtime.IsChecked);

        native.IsChecked = null;
        Assert.Null(runtime.IsChecked);
        runtime.IsChecked = false;
        Assert.False(native.IsChecked);
        runtime.IsChecked = null;
        Assert.Null(native.IsChecked);
    }

    [Fact]
    public void RuntimeCheckBoxTwoWayBindingPreservesIndeterminateNull()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox IsThreeState="True" IsChecked="{Binding Selected, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;
        var model = new NullableCheckBoxBindingModel { Selected = null };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        Assert.Null(runtime.IsChecked);
        Assert.Null(native.IsChecked);
        native.IsChecked = true;
        Assert.True(model.Selected);
        model.Selected = null;
        Assert.Null(runtime.IsChecked);
        Assert.Null(native.IsChecked);
    }

    [Fact]
    public void RuntimeCheckBoxAcceptsOneWayIsCheckedBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox Content="Bound choice" IsChecked="{Binding Selected}" />
                </StackPanel>
            </Window>
            """;
        var model = new CheckBoxBindingModel();
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        Assert.False(runtime.IsChecked);
        Assert.False(native.IsChecked);
        native.IsChecked = true;
        Assert.False(model.Selected);
        model.Selected = true;
        Assert.True(runtime.IsChecked);
        Assert.True(native.IsChecked);
    }

    [Fact]
    public void DirectBuilderMaterializesCheckBoxContentAndIsChecked()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <CheckBox Content="Direct path" IsChecked="True" />
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var checkBox = Assert.IsType<Wcl.Controls.WclCheckBox>(window.Content);
        Assert.Equal("Direct path", checkBox.Content);
        Assert.True(checkBox.IsChecked);
    }


    [Fact]
    public void RuntimeCheckBoxSynchronizesTwoWayIsCheckedBindingInBothDirections()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox Content="Bound choice" IsChecked="{Binding Selected, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;
        var model = new CheckBoxBindingModel();
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        native.IsChecked = true;
        Assert.True(runtime.IsChecked);
        Assert.True(model.Selected);

        model.Selected = false;
        Assert.False(runtime.IsChecked);
        Assert.False(native.IsChecked);
    }

    [Fact]
    public void RuntimeCheckBoxTwoWayElementNameBindingWritesToNamedElementDataContext()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <StackPanel>
                    <TextBlock x:Name="Source" Text="Binding source" />
                    <CheckBox Content="Bound choice"
                              IsChecked="{Binding DataContext.Selected, ElementName=Source, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;
        var model = new CheckBoxBindingModel();
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(presenter.RuntimeRoot.VisualChildren[1]);
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(presenter.Children[1]);

        native.IsChecked = true;
        Assert.True(runtime.IsChecked);
        Assert.True(model.Selected);

        model.Selected = false;
        Assert.False(native.IsChecked);
    }

    [Fact]
    public void RuntimeCheckBoxTwoWayRelativeSourceBindingWritesToAncestorDataContext()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <CheckBox Content="Bound choice"
                              IsChecked="{Binding DataContext.Selected, Mode=TwoWay, RelativeSource={RelativeSource FindAncestor, AncestorType=Grid}}" />
                </Grid>
            </Window>
            """;
        var model = new CheckBoxBindingModel();
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var gridPresenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(gridPresenter.RuntimeRoot);
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(gridPresenter.Children));
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(grid.VisualChildren));

        native.IsChecked = true;
        Assert.True(runtime.IsChecked);
        Assert.True(model.Selected);

        model.Selected = false;
        Assert.False(native.IsChecked);
    }

    [Fact]
    public void RuntimeCheckBoxTwoWayBindingWritesToReplacementIntermediateObject()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox Content="Bound choice" IsChecked="{Binding Preferences.Enabled, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;
        var original = new ObservablePreferences(true);
        var model = new PreferencesBindingModel(original);
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));
        Assert.True(native.IsChecked);

        var replacement = new ObservablePreferences(false);
        model.Preferences = replacement;
        Assert.False(runtime.IsChecked);
        Assert.False(native.IsChecked);

        native.IsChecked = true;
        Assert.True(replacement.Enabled);
        Assert.True(native.IsChecked);
        Assert.True(runtime.IsChecked);
        Assert.True(original.Enabled);
    }

    [Fact]
    public void RuntimeCheckBoxTwoWayBindingRejectsReadOnlySourceProperty()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <CheckBox IsChecked="{Binding Selected, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), new ReadOnlyCheckBoxModel()));
        Assert.Contains("public writable property", exception.Message);
    }

    [Fact]
    public void RuntimeCheckBoxSupportsIsCheckedStyleSetter()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <StackPanel.Resources>
                        <Style TargetType="CheckBox">
                            <Setter Property="IsChecked" Value="True" />
                        </Style>
                    </StackPanel.Resources>
                    <CheckBox Content="Styled choice" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclCheckBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclCheckBox>(Assert.Single(presenter.Children));

        Assert.True(runtime.IsChecked);
        Assert.True(native.IsChecked);
    }

    [Fact]
    public void DirectBuilderWiresCheckedAndUncheckedHandlers()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <CheckBox Content="Direct events" Checked="OnChecked" Unchecked="OnUnchecked" Click="OnClick" />
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildWindow(WclXamlParser.Parse(xaml));
        var checkBox = Assert.IsType<Wcl.Controls.WclCheckBox>(window.Content);

        checkBox.IsChecked = true;
        checkBox.IsChecked = false;
        checkBox.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(new[] { "OnChecked", "OnUnchecked", "OnClick" }, resolver.InvokedHandlers);
    }

    private sealed class RecordingResolver : IWclEventHandlerResolver
    {
        public List<string> InvokedHandlers { get; } = [];

        public EventHandler<RoutedEventArgs> ResolveClick(string handlerName, WclElement source) =>
            (_, _) => InvokedHandlers.Add(handlerName);

        public EventHandler<RoutedEventArgs> ResolveChecked(string handlerName, WclElement source) =>
            (_, _) => InvokedHandlers.Add(handlerName);

        public EventHandler<RoutedEventArgs> ResolveUnchecked(string handlerName, WclElement source) =>
            (_, _) => InvokedHandlers.Add(handlerName);
    }

    private sealed class PreferencesBindingModel(ObservablePreferences preferences) : INotifyPropertyChanged
    {
        private ObservablePreferences _preferences = preferences;
        public ObservablePreferences Preferences
        {
            get => _preferences;
            set
            {
                if (ReferenceEquals(_preferences, value)) return;
                _preferences = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Preferences)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class ObservablePreferences(bool enabled) : INotifyPropertyChanged
    {
        private bool _enabled = enabled;
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class ReadOnlyCheckBoxModel
    {
        public bool Selected => true;
    }

    private sealed class NullableCheckBoxBindingModel : INotifyPropertyChanged
    {
        private bool? _selected;
        public bool? Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class CheckBoxBindingModel : INotifyPropertyChanged
    {
        private bool _selected;

        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
