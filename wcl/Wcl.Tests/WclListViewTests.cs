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
public sealed class WclListViewTests
{
    public WclListViewTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeListViewSupportsObservableItemsSourceAndDisplayMemberPath()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel><ListView ItemsSource="{Binding Entries}" DisplayMemberPath="Name" /></StackPanel>
            </Window>
            """;
        var model = new DynamicListViewModel();
        model.Entries.Add(new ListViewPerson("Ada"));
        model.Entries.Add(new ListViewPerson("Grace"));
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));

        Assert.Equal(2, runtime.Items.Count);
        runtime.SelectedIndex = 1;
        Assert.Equal("Grace", runtime.SelectedItem!.Content);
        Assert.Same(model.Entries[1], runtime.SelectedSourceItem);
        Assert.Equal(2, native.Items.Count);
        Assert.Same(model.Entries[0], native.Items[0]);
        Assert.Equal(1, native.SelectedIndex);

        native.SelectedIndex = 0;
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Same(model.Entries[0], runtime.SelectedSourceItem);

        var selectedSourceItem = runtime.SelectedSourceItem;
        model.Entries.Insert(0, new ListViewPerson("Inserted"));
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Same(selectedSourceItem, runtime.SelectedSourceItem);
        Assert.Equal(1, native.SelectedIndex);

        model.Entries.Move(1, 0);
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Same(selectedSourceItem, runtime.SelectedSourceItem);
        Assert.Equal(0, native.SelectedIndex);

        model.Entries.RemoveAt(0);
        Assert.Equal(-1, runtime.SelectedIndex);
        Assert.Equal(-1, native.SelectedIndex);

        model.Entries.Add(new ListViewPerson("Linus"));
        Assert.Equal(3, runtime.Items.Count);
        Assert.Equal(3, native.Items.Count);
        Assert.Equal("Linus", runtime.Items[2].Content);
    }

    [Fact]
    public void RuntimeListViewItemTemplateBindsAgainstOriginalSourceObjects()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ListView ItemsSource="{Binding Entries}">
                        <ListView.ItemTemplate>
                            <DataTemplate><TextBlock Text="{Binding Name}" /></DataTemplate>
                        </ListView.ItemTemplate>
                    </ListView>
                </StackPanel>
            </Window>
            """;
        var model = new DynamicListViewModel();
        model.Entries.Add(new ListViewPerson("Ada"));
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));
        Assert.Single(native.Items);
        Assert.Same(model.Entries[0], native.Items[0]);
        var visual = Assert.IsType<TextBlock>(native.ItemTemplate!.Build(native.Items[0]));
        Assert.Equal("Ada", visual.Text);
    }

    [Fact]
    public void RuntimeListViewMaterializesStaticItemsAndSelectedIndex()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ListView SelectedIndex="1">
                        <ListViewItem Content="First" />
                        <ListViewItem Content="Second" />
                        <ListViewItem Content="Unavailable" IsEnabled="False" />
                    </ListView>
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));

        Assert.Equal(3, runtime.Items.Count);
        Assert.Equal("Second", runtime.SelectedItem!.Content);
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(3, native.Items.Count);
        Assert.Equal(1, native.SelectedIndex);
        Assert.Equal("First", Assert.IsAssignableFrom<ListBoxItem>(native.Items[0]).Content);
        Assert.False(Assert.IsAssignableFrom<ListBoxItem>(native.Items[2]).IsEnabled);
        Assert.Equal(typeof(ListBox), native.StyleKey);
    }

    [Fact]
    public void NativeAndRuntimeSelectionChangesStaySynchronizedAndRaiseRoutedEvent()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ListView SelectedIndex="0" SelectionChanged="OnSelectionChanged">
                        <ListViewItem Content="Alpha" />
                        <ListViewItem Content="Beta" />
                    </ListView>
                </StackPanel>
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));
        var changes = new List<WclListViewSelectionChangedEventArgs>();
        runtime.AddHandler(WclListView.SelectionChangedEvent,
            (_, args) => changes.Add(Assert.IsType<WclListViewSelectionChangedEventArgs>(args)));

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
    public void RuntimeListViewSupportsOneWaySelectedIndexBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ListView SelectedIndex="{Binding SelectedIndex}">
                        <ListViewItem Content="A" />
                        <ListViewItem Content="B" />
                    </ListView>
                </StackPanel>
            </Window>
            """;
        var model = new ListViewBindingModel { SelectedIndex = 1 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));

        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, native.SelectedIndex);
        model.SelectedIndex = 0;
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Equal(0, native.SelectedIndex);
    }

    [Fact]
    public void RuntimeListViewSynchronizesTwoWaySelectedIndexBindingInBothDirections()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ListView SelectedIndex="{Binding SelectedIndex, Mode=TwoWay}">
                        <ListViewItem Content="A" />
                        <ListViewItem Content="B" />
                    </ListView>
                </StackPanel>
            </Window>
            """;
        var model = new ListViewBindingModel { SelectedIndex = 0 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));

        native.SelectedIndex = 1;
        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, model.SelectedIndex);

        model.SelectedIndex = 0;
        Assert.Equal(0, runtime.SelectedIndex);
        Assert.Equal(0, native.SelectedIndex);
    }

    [Fact]
    public void RuntimeListViewSupportsImplicitSelectedIndexStyleSetter()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <StackPanel.Resources>
                        <Style TargetType="ListView">
                            <Setter Property="SelectedIndex" Value="1" />
                        </Style>
                    </StackPanel.Resources>
                    <ListView>
                        <ListViewItem Content="First" />
                        <ListViewItem Content="Second" />
                    </ListView>
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclListView>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclListView>(Assert.Single(presenter.Children));

        Assert.Equal(1, runtime.SelectedIndex);
        Assert.Equal(1, native.SelectedIndex);
    }

    [Fact]
    public void DirectBuilderSupportsListViewItemsAndSelectionChanged()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView SelectedIndex="0" SelectionChanged="OnSelectionChanged">
                    <ListViewItem Content="North" />
                    <ListViewItem Content="South" />
                </ListView>
            </Window>
            """;
        var resolver = new RecordingResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildWindow(WclXamlParser.Parse(xaml));
        var listView = Assert.IsType<Wcl.Controls.WclListView>(window.Content);

        Assert.Equal(2, listView.Items.Count);
        Assert.Equal(0, listView.SelectedIndex);
        Assert.Equal("North", Assert.IsAssignableFrom<ListBoxItem>(listView.Items[0]).Content);
        listView.SelectedIndex = 1;
        Assert.Contains("OnSelectionChanged", resolver.InvokedHandlers);
    }

    [Fact]
    public void RuntimeListViewRejectsInvalidItemsAndSelection()
    {
        const string invalidType = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView><TextBlock Text="Not an item" /></ListView>
            </Window>
            """;
        const string missingContent = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView><ListViewItem /></ListView>
            </Window>
            """;
        const string invalidSelection = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView SelectedIndex="2"><ListViewItem Content="Only" /></ListView>
            </Window>
            """;

        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidType)));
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

    private sealed record ListViewPerson(string Name);

    private sealed class DynamicListViewModel
    {
        public System.Collections.ObjectModel.ObservableCollection<ListViewPerson> Entries { get; } = new();
    }

    private sealed class ListViewBindingModel : INotifyPropertyChanged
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
