using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Interactivity;
using Wcl.Avalonia;
using Wcl.Controls;
using Wcl.IR;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class AvaloniaBuilderTests
{
    private const string Sample = """
        <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                Title="WCL test" Width="640" Height="360">
            <StackPanel Margin="8">
                <TextBlock Text="Hello from XAML" />
                <Button Content="Click me" Padding="12,6" />
                <TextBox Text="Editable" Width="240" />
            </StackPanel>
        </Window>
        """;

    public AvaloniaBuilderTests(AvaloniaHeadlessFixture fixture)
    {
        _ = fixture;
    }

    [Fact]
    public void BuildsAvaloniaWindowAndNestedControls()
    {
        var document = WclXamlParser.Parse(Sample);
        var window = new WclAvaloniaBuilder().BuildWindow(document);

        Assert.Equal("WCL test", window.Title);
        Assert.Equal(640d, window.Width);
        Assert.Equal(360d, window.Height);

        var panel = Assert.IsType<StackPanel>(window.Content);
        Assert.Equal(3, panel.Children.Count);
        Assert.Equal(new Thickness(8), panel.Margin);

        var text = Assert.IsType<TextBlock>(panel.Children[0]);
        Assert.Equal("Hello from XAML", text.Text);

        var button = Assert.IsType<WclButton>(panel.Children[1]);
        Assert.Equal("Click me", button.Content);
        Assert.Equal(new Thickness(12, 6), button.Padding);
        Assert.Equal(typeof(Button), button.StyleKey);

        var textBox = Assert.IsType<WclTextBox>(panel.Children[2]);
        Assert.Equal("Editable", textBox.Text);
        Assert.Equal(typeof(TextBox), textBox.StyleKey);
        Assert.Equal(240d, textBox.Width);
    }

    [Fact]
    public void ConvertsThicknessColorsAndEnums()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Border Padding="1,2,3,4" Background="#FFFF0000">
                    <StackPanel Orientation="Horizontal" />
                </Border>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var border = Assert.IsType<Border>(window.Content);

        Assert.Equal(new Thickness(1, 2, 3, 4), border.Padding);
        Assert.Equal(Color.Parse("#FFFF0000"), ((ISolidColorBrush)border.Background!).Color);
        Assert.Equal(
            Orientation.Horizontal,
            Assert.IsType<StackPanel>(border.Child).Orientation);
    }

    [Fact]
    public void DoesNotSilentlyIgnoreUnknownProperties()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Opacity="0.5" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("Opacity", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WiresClickHandlerThroughResolver()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Run" Click="OnRun" />
            </Window>
            """;
        var resolver = new RecordingClickResolver();
        var window = new WclAvaloniaBuilder(resolver).BuildWindow(WclXamlParser.Parse(xaml));
        var button = Assert.IsAssignableFrom<Button>(window.Content);

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.True(resolver.WasInvoked);
        Assert.Equal("OnRun", resolver.HandlerName);
    }

    private sealed class RecordingClickResolver : IWclEventHandlerResolver
    {
        public bool WasInvoked { get; private set; }
        public string? HandlerName { get; private set; }

        public EventHandler<RoutedEventArgs> ResolveClick(string handlerName, WclElement source)
        {
            HandlerName = handlerName;
            return (_, _) => WasInvoked = true;
        }
    }

    [Fact]
    public void RequiresResolverForCodeBehindClickHandlers()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Run" Click="OnRun" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("event resolver", exception.Message, StringComparison.Ordinal);
    }
}
