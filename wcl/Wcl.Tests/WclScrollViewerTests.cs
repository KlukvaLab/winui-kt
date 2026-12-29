using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Parser;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclScrollViewerTests
{
    public WclScrollViewerTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeScrollViewerMaterializesContentAndVisibilitySettings()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ScrollViewer Width="240" Height="120"
                                  HorizontalScrollBarVisibility="Disabled"
                                  VerticalScrollBarVisibility="Hidden"
                                  BringIntoViewOnFocusChange="False">
                        <TextBlock Text="Scrollable content" Height="420" />
                    </ScrollViewer>
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclScrollViewer>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclScrollViewer>(Assert.Single(presenter.Children));

        Assert.Equal(WclScrollBarVisibility.Disabled, runtime.HorizontalScrollBarVisibility);
        Assert.Equal(WclScrollBarVisibility.Hidden, runtime.VerticalScrollBarVisibility);
        Assert.False(runtime.BringIntoViewOnFocusChange);
        Assert.Equal(ScrollBarVisibility.Disabled, native.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Hidden, native.VerticalScrollBarVisibility);
        Assert.False(native.BringIntoViewOnFocusChange);
        Assert.IsType<TextBlock>(native.Content);
        Assert.Equal("Scrollable content", ((TextBlock)native.Content!).Text);
    }

    [Fact]
    public void RuntimeScrollViewerPropertyChangesUpdateNativeControl()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ScrollViewer Content="Content" />
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclScrollViewer>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclScrollViewer>(Assert.Single(presenter.Children));

        runtime.HorizontalScrollBarVisibility = WclScrollBarVisibility.Visible;
        runtime.VerticalScrollBarVisibility = WclScrollBarVisibility.Disabled;
        runtime.BringIntoViewOnFocusChange = false;

        Assert.Equal(ScrollBarVisibility.Visible, native.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, native.VerticalScrollBarVisibility);
        Assert.False(native.BringIntoViewOnFocusChange);
    }

    [Fact]
    public void ScrollViewerSupportsImplicitStyleSetters()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <StackPanel.Resources>
                        <Style TargetType="ScrollViewer">
                            <Setter Property="HorizontalScrollBarVisibility" Value="Visible" />
                            <Setter Property="VerticalScrollBarVisibility" Value="Disabled" />
                            <Setter Property="BringIntoViewOnFocusChange" Value="False" />
                        </Style>
                    </StackPanel.Resources>
                    <ScrollViewer Content="Styled content" />
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtime = Assert.IsAssignableFrom<WclScrollViewer>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var native = Assert.IsType<Wcl.Controls.WclScrollViewer>(Assert.Single(presenter.Children));

        Assert.True(runtime.TryFindResource("__wcl_implicit_style__:ScrollViewer", out var styleResource));
        var runtimeStyle = Assert.IsType<WclStyle>(styleResource);
        Assert.Equal(3, runtimeStyle.Setters.Count);
        Assert.Equal(WclScrollBarVisibility.Visible, Assert.IsType<WclScrollBarVisibility>(runtimeStyle.Setters[0].Value));
        Assert.True(runtime.HasStyleValue(WclScrollViewer.HorizontalScrollBarVisibilityProperty, runtimeStyle.Setters[0]));
        Assert.Equal(WclScrollBarVisibility.Visible, runtime.HorizontalScrollBarVisibility);
        Assert.Equal(WclScrollBarVisibility.Disabled, runtime.VerticalScrollBarVisibility);
        Assert.False(runtime.BringIntoViewOnFocusChange);
        Assert.Equal(ScrollBarVisibility.Visible, native.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, native.VerticalScrollBarVisibility);
    }

    [Fact]
    public void DirectBuilderSupportsScrollViewerContentAndProperties()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ScrollViewer Content="Direct content"
                              HorizontalScrollBarVisibility="Hidden"
                              VerticalScrollBarVisibility="Visible"
                              BringIntoViewOnFocusChange="False" />
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var scrollViewer = Assert.IsType<Wcl.Controls.WclScrollViewer>(window.Content);

        Assert.Equal("Direct content", scrollViewer.Content);
        Assert.Equal(ScrollBarVisibility.Hidden, scrollViewer.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Visible, scrollViewer.VerticalScrollBarVisibility);
        Assert.False(scrollViewer.BringIntoViewOnFocusChange);
    }
    [Fact]
    public void RuntimeScrollViewerRejectsMultipleContentChildren()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ScrollViewer>
                    <TextBlock Text="First" />
                    <TextBlock Text="Second" />
                </ScrollViewer>
            </Window>
            """;

        Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
    }

    [Fact]
    public void RuntimeScrollViewerRejectsContentAttributeCombinedWithChild()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ScrollViewer Content="Attribute content">
                    <TextBlock Text="Child content" />
                </ScrollViewer>
            </Window>
            """;

        Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
    }

}
