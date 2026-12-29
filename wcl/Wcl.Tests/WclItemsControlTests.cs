using Avalonia;
using Avalonia.Controls;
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

}
