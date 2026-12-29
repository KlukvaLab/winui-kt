using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Parser;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclComboBoxTests
{
    public WclComboBoxTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeComboBoxMaterializesStaticItemsAndSelectedIndex()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ComboBox SelectedIndex="1">
                        <ComboBoxItem Content="First" />
                        <ComboBoxItem Content="Second" />
                        <ComboBoxItem Content="Unavailable" IsEnabled="False" />
                    </ComboBox>
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclComboBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclComboBox>(Assert.Single(presenter.Children));

        Assert.Equal(3, runtime.Items.Count);
        Assert.Equal("Second", runtime.SelectedItem!.Content);
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(3, native.Items.Count);
        Assert.Equal(1, native.SelectedIndex);
        Assert.Equal("First", Assert.IsAssignableFrom<ComboBoxItem>(native.Items[0]).Content);
        Assert.False(Assert.IsAssignableFrom<ComboBoxItem>(native.Items[2]).IsEnabled);
    }

    [Fact]
    public void NativeAndRuntimeSelectionChangesStaySynchronizedAndRaiseRoutedEvent()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ComboBox SelectedIndex="0" SelectionChanged="OnSelectionChanged">
                        <ComboBoxItem Content="Alpha" />
                        <ComboBoxItem Content="Beta" />
                    </ComboBox>
                </StackPanel>
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclComboBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclComboBox>(Assert.Single(presenter.Children));
        var changes = new List<WclSelectionChangedEventArgs>();
        runtime.AddHandler(WclComboBox.SelectionChangedEvent,
            (_, args) => changes.Add(Assert.IsType<WclSelectionChangedEventArgs>(args)));

        native.SelectedIndex = 1;
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal("Beta", runtime.SelectedItem!.Content);
        Assert.Contains("OnSelectionChanged", resolver.InvokedHandlers);

        runtime.SelectedIndex = -1;
        Assert.Equal(-1, native.SelectedIndex);
        Assert.Null(runtime.SelectedItem);

        Assert.Equal(2, changes.Count);
        Assert.Equal(0, changes[0].OldSelectedIndex);
        Assert.Equal(1, changes[0].NewSelectedIndex);
        Assert.Equal("Alpha", changes[0].OldSelectedItem!.Content);
        Assert.Equal("Beta", changes[0].NewSelectedItem!.Content);
        Assert.Equal(1, changes[1].OldSelectedIndex);
        Assert.Equal(-1, changes[1].NewSelectedIndex);
    }

    [Fact]
    public void RuntimeComboBoxSupportsOneWaySelectedIndexBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ComboBox SelectedIndex="{Binding SelectedIndex}">
                        <ComboBoxItem Content="A" />
                        <ComboBoxItem Content="B" />
                    </ComboBox>
                </StackPanel>
            </Window>
            """;
        var model = new ComboBoxBindingModel { SelectedIndex = 1 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclComboBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclComboBox>(Assert.Single(presenter.Children));

        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, native.SelectedIndex);
        model.SelectedIndex = 0;
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Equal(0, native.SelectedIndex);
    }

    [Fact]
    public void RuntimeComboBoxSynchronizesTwoWaySelectedIndexBindingInBothDirections()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ComboBox SelectedIndex="{Binding SelectedIndex, Mode=TwoWay}">
                        <ComboBoxItem Content="A" />
                        <ComboBoxItem Content="B" />
                    </ComboBox>
                </StackPanel>
            </Window>
            """;
        var model = new ComboBoxBindingModel { SelectedIndex = 0 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclComboBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclComboBox>(Assert.Single(presenter.Children));

        native.SelectedIndex = 1;
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, model.SelectedIndex);

        model.SelectedIndex = 0;
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Equal(0, native.SelectedIndex);
    }

    [Fact]
    public void RuntimeComboBoxSupportsImplicitSelectedIndexStyleSetter()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <StackPanel.Resources>
                        <Style TargetType="ComboBox">
                            <Setter Property="SelectedIndex" Value="1" />
                        </Style>
                    </StackPanel.Resources>
                    <ComboBox>
                        <ComboBoxItem Content="First" />
                        <ComboBoxItem Content="Second" />
                    </ComboBox>
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclComboBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclComboBox>(Assert.Single(presenter.Children));

        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, native.SelectedIndex);
    }

    [Fact]
    public void DirectBuilderSupportsComboBoxItemsAndSelectionChanged()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ComboBox SelectedIndex="0" SelectionChanged="OnSelectionChanged">
                    <ComboBoxItem Content="North" />
                    <ComboBoxItem Content="South" />
                </ComboBox>
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildWindow(WclXamlParser.Parse(xaml));
        var comboBox = Assert.IsType<Wcl.Controls.WclComboBox>(window.Content);

        Assert.Equal(2, comboBox.Items.Count);
        Assert.Equal(0, comboBox.SelectedIndex);
        comboBox.SelectedIndex = 1;
        Assert.Contains("OnSelectionChanged", resolver.InvokedHandlers);
    }

    [Fact]
    public void RuntimeComboBoxRejectsInvalidItemsAndSelection()
    {
        const string invalidItem = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ComboBox><TextBlock Text="Not an item" /></ComboBox>
            </Window>
            """;
        const string missingContent = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ComboBox><ComboBoxItem /></ComboBox>
            </Window>
            """;
        const string invalidSelection = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ComboBox SelectedIndex="2"><ComboBoxItem Content="Only" /></ComboBox>
            </Window>
            """;

        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidItem)));
        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(missingContent)));
        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidSelection)));
    }

    private sealed class RecordingResolver : IWclEventHandlerResolver
    {
        public List<string> InvokedHandlers { get; } = [];

        public EventHandler<RoutedEventArgs> ResolveClick(string handlerName, WclElement source) =>
            (_, _) => InvokedHandlers.Add(handlerName);

        public EventHandler<RoutedEventArgs> ResolveSelectionChanged(string handlerName, WclElement source) =>
            (_, _) => InvokedHandlers.Add(handlerName);
    }

    private sealed class ComboBoxBindingModel : INotifyPropertyChanged
    {
        private int _selectedIndex = -1;

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (_selectedIndex == value) return;
                _selectedIndex = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedIndex)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
