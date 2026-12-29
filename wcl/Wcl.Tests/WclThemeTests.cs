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

    [Fact]
    public void WclComboBoxReceivesWclPaletteAndPreservesSelectionBehavior()
    {
        var application = Application.Current!;
        WclTheme.Apply(application, WclThemeVariant.Light);

        var comboBox = new WclComboBox
        {
            Items =
            {
                new WclComboBoxItem { Content = "First" },
                new WclComboBoxItem { Content = "Second" }
            },
            SelectedIndex = 1
        };
        var window = new Window { Width = 360, Height = 140, Content = comboBox };
        window.Show();
        comboBox.ApplyTemplate();

        Assert.Contains("wcl-combo-box", comboBox.Classes);
        Assert.Equal(1, comboBox.SelectedIndex);
        Assert.Equal(new Thickness(10, 6), comboBox.Padding);
        Assert.Equal(new Thickness(1), comboBox.BorderThickness);
        Assert.Equal(new CornerRadius(4), comboBox.CornerRadius);
        Assert.Equal(32d, comboBox.MinHeight);
        Assert.Equal(120d, comboBox.MinWidth);
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(comboBox.FindResource("Wcl.Surface")).Color,
            Assert.IsType<SolidColorBrush>(comboBox.Background).Color);

        var selectedItem = Assert.IsType<WclComboBoxItem>(comboBox.Items[1]);
        Assert.Contains("wcl-combo-box-item", selectedItem.Classes);
        Assert.Equal(new Thickness(10, 6), selectedItem.Padding);
        Assert.Equal(new CornerRadius(3), selectedItem.CornerRadius);
        comboBox.SelectedIndex = 0;
        Assert.Equal(0, comboBox.SelectedIndex);
        window.Close();
    }

    [Fact]
    public void WclTextBoxReceivesWclEditingPaletteWithoutReplacingNativeEditingTemplate()
    {
        var application = Application.Current!;
        WclTheme.Apply(application, WclThemeVariant.Dark);

        var textBox = new WclTextBox
        {
            Text = "Editable text",
            TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
            SelectionStart = 0,
            SelectionEnd = 8
        };
        var window = new Window { Width = 360, Height = 140, Content = textBox };
        window.Show();
        textBox.ApplyTemplate();

        Assert.Equal("Editable text", textBox.Text);
        Assert.Equal(global::Avalonia.Media.TextWrapping.Wrap, textBox.TextWrapping);
        Assert.Equal(0, textBox.SelectionStart);
        Assert.Equal(8, textBox.SelectionEnd);
        Assert.Equal(new Thickness(10, 6), textBox.Padding);
        Assert.Equal(new Thickness(1), textBox.BorderThickness);
        Assert.Equal(new CornerRadius(4), textBox.CornerRadius);
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(textBox.FindResource("Wcl.Accent")).Color,
            Assert.IsType<SolidColorBrush>(textBox.CaretBrush).Color);
        Assert.NotNull(textBox.SelectionBrush);
        Assert.NotNull(textBox.SelectionForegroundBrush);

        var plainTextBox = new TextBox();
        var plainWindow = new Window { Width = 200, Height = 80, Content = plainTextBox };
        plainWindow.Show();
        Assert.Equal(new Thickness(0), plainTextBox.Padding);
        plainWindow.Close();

        textBox.Text = "Updated while keeping the native TextBox editing pipeline";
        Assert.StartsWith("Updated", textBox.Text);
        window.Close();
    }

}
