using Avalonia;
using Avalonia.Controls;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Parser;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclItemsControlTests
{
    public WclItemsControlTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeItemsControlMaterializesStaticTextItems()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl>
                    <TextBlock Text="First item" />
                    <TextBlock Text="Second item" />
                    <TextBlock Text="Third item" />
                </ItemsControl>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        Assert.Equal(3, native.Items.Count);
        Assert.Equal("First item", native.Items[0]);
        Assert.Equal("Second item", native.Items[1]);
        Assert.Equal("Third item", native.Items[2]);
        Assert.Equal(typeof(ItemsControl), native.StyleKey);
    }

    [Fact]
    public void DirectBuilderMaterializesStaticTextItems()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl>
                    <TextBlock Text="One" />
                    <TextBlock Text="Two" />
                </ItemsControl>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        Assert.Equal(2, native.Items.Count);
        Assert.Equal("One", native.Items[0]);
        Assert.Equal("Two", native.Items[1]);
    }

    [Fact]
    public void RuntimeItemsControlTracksObservableItemsSourceBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl ItemsSource="{Binding Entries}" />
            </Window>
            """;
        var model = new ItemsSourceModel();
        model.Entries.Add("Alpha");
        model.Entries.Add("Beta");

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        Assert.Equal(new[] { "Alpha", "Beta" }, native.Items.Cast<string>());

        model.Entries.Add("Gamma");
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, native.Items.Cast<string>());
        model.Entries.RemoveAt(0);
        Assert.Equal(new[] { "Beta", "Gamma" }, native.Items.Cast<string>());

        model.Entries = new ObservableCollection<string> { "Replacement" };
        Assert.Equal(new[] { "Replacement" }, native.Items.Cast<string>());
        model.Entries.Add("After replacement");
        Assert.Equal(new[] { "Replacement", "After replacement" }, native.Items.Cast<string>());
    }

    [Fact]
    public void ItemsControlItemTemplateBindsAgainstEachSourceObject()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl ItemsSource="{Binding Entries}">
                    <ItemsControl.ItemTemplate>
                        <DataTemplate>
                            <TextBlock Text="{Binding Name}" />
                        </DataTemplate>
                    </ItemsControl.ItemTemplate>
                </ItemsControl>
            </Window>
            """;
        var model = new ItemTemplateModel();
        model.Entries.Add(new ItemTemplatePerson("Ada"));
        model.Entries.Add(new ItemTemplatePerson("Grace"));

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        Assert.Equal(2, native.Items.Count);
        Assert.IsType<ItemTemplatePerson>(native.Items[0]);
        Assert.NotNull(native.ItemTemplate);
        var firstVisual = Assert.IsType<global::Avalonia.Controls.TextBlock>(native.ItemTemplate!.Build(native.Items[0]));
        Assert.Equal("Ada", firstVisual.Text);

        model.Entries.Add(new ItemTemplatePerson("Katherine"));
        Assert.Equal(3, native.Items.Count);
        var thirdVisual = Assert.IsType<global::Avalonia.Controls.TextBlock>(native.ItemTemplate.Build(native.Items[2]));
        Assert.Equal("Katherine", thirdVisual.Text);
    }

    [Fact]
    public void ItemsControlDisplayMemberPathCreatesNativeTextTemplate()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl ItemsSource="{Binding Entries}" DisplayMemberPath="Name" />
            </Window>
            """;
        var model = new ItemTemplateModel();
        model.Entries.Add(new ItemTemplatePerson("Ada"));
        model.Entries.Add(new ItemTemplatePerson("Grace"));

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        Assert.Equal(2, native.Items.Count);
        Assert.IsType<ItemTemplatePerson>(native.Items[0]);
        var visual = Assert.IsType<global::Avalonia.Controls.TextBlock>(native.ItemTemplate!.Build(native.Items[0]));
        Assert.NotNull(visual);
    }

    [Fact]
    public void ItemsControlDataTemplateSupportsMultipleRootElements()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl ItemsSource="{Binding Entries}">
                    <ItemsControl.ItemTemplate>
                        <DataTemplate>
                            <TextBlock Text="{Binding Name}" />
                            <TextBlock Text="{Binding Description}" />
                        </DataTemplate>
                    </ItemsControl.ItemTemplate>
                </ItemsControl>
            </Window>
            """;
        var model = new ItemTemplateModel();
        model.Entries.Add(new ItemTemplatePerson("Ada", "Mathematician"));

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var native = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);
        var itemVisual = Assert.IsType<WclAvaloniaPresenter>(native.ItemTemplate!.Build(native.Items[0]));
        var panel = Assert.IsType<WclStackPanel>(itemVisual.RuntimeRoot);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal("Ada", Assert.IsAssignableFrom<WclTextBlock>(panel.Children[0]).Text);
        Assert.Equal("Mathematician", Assert.IsAssignableFrom<WclTextBlock>(panel.Children[1]).Text);
    }

    private sealed class ItemTemplateModel
    {
        public ObservableCollection<ItemTemplatePerson> Entries { get; } = new();
    }

    private sealed record ItemTemplatePerson(string Name, string Description = "");

    private sealed class ItemsSourceModel : INotifyPropertyChanged
    {
        private ObservableCollection<string> _entries = new();
        public ObservableCollection<string> Entries
        {
            get => _entries;
            set { if (ReferenceEquals(_entries, value)) return; _entries = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Entries))); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    [Fact]
    public void RuntimeItemsControlRejectsNonTextItemsAndUnsupportedItemProperties()
    {
        const string invalidType = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl><Button Content="Not text" /></ItemsControl>
            </Window>
            """;
        const string invalidProperty = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl><TextBlock Text="Text" Width="100" /></ItemsControl>
            </Window>
            """;
        const string binding = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl><TextBlock Text="{Binding Label}" /></ItemsControl>
            </Window>
            """;

        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidType)));
        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidProperty)));
        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(binding)));
    }

    [Fact]
    public void RuntimeItemsControlStoresAnImmutableItemSnapshot()
    {
        var runtime = new WclItemsControl();
        runtime.SetItems(new[]
        {
            new WclItemsControlItem("First"),
            new WclItemsControlItem("Second")
        });

        Assert.Equal(new[] { "First", "Second" }, runtime.Items.Select(item => item.Text));
        var mutableView = Assert.IsAssignableFrom<IList<WclItemsControlItem>>(runtime.Items);
        Assert.Throws<NotSupportedException>(() => mutableView.Add(new WclItemsControlItem("Third")));
    }


    [Fact]
    public void ItemsControlRefreshesDisplayMemberPathWhenSourceItemChanges()
    {
        var item = new MutableItem("before");
        var control = new WclItemsControl { DisplayMemberPath = "Name", ItemsSource = new[] { item } };

        Assert.Equal("before", Assert.Single(control.Items).Text);
        item.Name = "after";
        Assert.Equal("after", Assert.Single(control.Items).Text);
    }

    private sealed class MutableItem(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _name = name;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public string Name
        {
            get => _name;
            set
            {
                if (_name == value) return;
                _name = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Name)));
            }
        }
        public override string ToString() => Name;
    }
}
