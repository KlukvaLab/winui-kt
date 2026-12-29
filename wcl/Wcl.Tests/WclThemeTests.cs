using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Avalonia.Media;
using Wcl.Controls;
using Wcl.Theme;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclThemeTests
{
    public WclThemeTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void WclButtonUsesWclTemplateAndBindsItsContentAndSurfaceProperties()
    {
        var application = Application.Current!;
        WclTheme.Apply(application, WclThemeVariant.Light);

        var button = new WclButton { Content = "Run", Padding = new Thickness(20, 10) };
        var window = new Window { Width = 320, Height = 160, Content = button };
        window.Show();
        button.ApplyTemplate();

        Assert.NotNull(button.Template);
        var surface = Assert.Single(button.GetVisualDescendants().OfType<Border>());
        var presenter = Assert.Single(button.GetVisualDescendants().OfType<ContentPresenter>());
        Assert.Equal("Run", presenter.Content);
        Assert.Equal(new Thickness(20, 10), surface.Padding);
        Assert.Equal(button.Background, surface.Background);

        button.Content = "Updated";
        button.Padding = new Thickness(8);
        Assert.Equal("Updated", presenter.Content);
        Assert.Equal(new Thickness(8), surface.Padding);

        window.Close();

        var checkBox = new WclCheckBox { Content = "Remember selection" };
        var checkBoxWindow = new Window { Width = 320, Height = 120, Content = checkBox };
        checkBoxWindow.Show();
        checkBox.ApplyTemplate();

        Assert.NotNull(checkBox.Template);
        var indicator = Assert.Single(checkBox.GetVisualDescendants().OfType<Border>());
        var checkmark = Assert.Single(checkBox.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>());
        var contentPresenter = Assert.Single(checkBox.GetVisualDescendants().OfType<ContentPresenter>());
        Assert.Equal("Remember selection", contentPresenter.Content);
        Assert.Equal(0d, checkmark.Opacity);

        checkBox.IsChecked = true;
        Assert.Equal(1d, checkmark.Opacity);
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(checkBox.FindResource("Wcl.Accent")).Color,
            Assert.IsType<SolidColorBrush>(indicator.Background).Color);
        checkBox.IsChecked = false;
        Assert.Equal(0d, checkmark.Opacity);
        checkBox.IsEnabled = false;
        Assert.Equal(0.55d, checkBox.Opacity);

        checkBoxWindow.Close();
    }

}
