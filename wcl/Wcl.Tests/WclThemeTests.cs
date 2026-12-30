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

    [Theory]
    [InlineData(WclThemeVariant.Light, "#FFF3F3F3", "#FF0067C0", "#FF005A9E", "#FF004578")]
    [InlineData(WclThemeVariant.Dark, "#FF202020", "#FF60CDFF", "#FF3A8FBF", "#FF246080")]
    public void PaletteExposesConsistentSemanticTokens(
        WclThemeVariant variant,
        string window,
        string accent,
        string accentHover,
        string accentPressed)
    {
        var palette = WclPalette.For(variant);

        Assert.Equal(window, palette.WindowBackground);
        Assert.Equal(accent, palette.Accent);
        Assert.Equal(accentHover, palette.AccentHover);
        Assert.Equal(accentPressed, palette.AccentPressed);
        Assert.NotEmpty(palette.Surface);
        Assert.NotEmpty(palette.Foreground);
        Assert.NotEmpty(palette.Border);
        Assert.NotEmpty(palette.HoverSurface);
        Assert.NotEmpty(palette.PressedSurface);
        Assert.NotEmpty(palette.DisabledSurface);
        Assert.NotEmpty(palette.DisabledForeground);
        Assert.NotEmpty(palette.Selection);
    }

    [Fact]
    public void MetricsProvideSharedGeometryForBothThemeVariants()
    {
        var metrics = WclMetrics.Default;

        Assert.Equal(32, metrics.ButtonMinHeight);
        Assert.Equal(64, metrics.ButtonMinWidth);
        Assert.Equal(new Thickness(12, 6), metrics.ButtonPadding);
        Assert.Equal(28, metrics.CheckBoxMinHeight);
        Assert.Equal(18, metrics.CheckBoxIndicatorSize);
        Assert.Equal(32, metrics.InputMinHeight);
        Assert.Equal(120, metrics.ComboBoxMinWidth);
        Assert.Equal(new Thickness(10, 6), metrics.InputPadding);
        Assert.Equal(32, metrics.ComboBoxItemMinHeight);
        Assert.Equal(new CornerRadius(4), metrics.ControlCornerRadius);
        Assert.Equal(new CornerRadius(3), metrics.ItemCornerRadius);
        Assert.Equal(new Thickness(1), metrics.BorderThickness);
        Assert.Equal(new Thickness(2), metrics.FocusBorderThickness);
    }

    [Fact]
    public void ApplyPublishesTypedGeometryResources()
    {
        var application = Application.Current!;
        WclTheme.Apply(application, WclThemeVariant.Light);

        Assert.Equal(32d, Assert.IsType<double>(application.Resources["Wcl.ButtonMinHeight"]));
        Assert.Equal(new Thickness(12, 6), Assert.IsType<Thickness>(application.Resources["Wcl.ButtonPadding"]));
        Assert.Equal(new CornerRadius(4), Assert.IsType<CornerRadius>(application.Resources["Wcl.ControlCornerRadius"]));
        Assert.Equal(new Thickness(1), Assert.IsType<Thickness>(application.Resources["Wcl.BorderThickness"]));
        Assert.Equal(new Thickness(2), Assert.IsType<Thickness>(application.Resources["Wcl.FocusBorderThickness"]));
    }

    [Fact]
    public void ListViewAndScrollViewerReceiveWclVisualClassesAndPalette()
    {
        var application = Application.Current!;
        WclTheme.Apply(application, WclThemeVariant.Dark);

        var listView = new WclListView
        {
            Items =
            {
                new WclListViewItem { Content = "First" },
                new WclListViewItem { Content = "Second" }
            },
            SelectedIndex = 1
        };
        var scrollViewer = new WclScrollViewer { Content = "Scrollable" };
        var window = new Window
        {
            Width = 360,
            Height = 240,
            Content = new StackPanel { Children = { listView, scrollViewer } }
        };

        Assert.Contains("wcl-list-view", listView.Classes);
        Assert.Contains("wcl-list-view-item", Assert.IsAssignableFrom<ListBoxItem>(listView.Items[0]).Classes);
        Assert.Contains("wcl-scroll-viewer", scrollViewer.Classes);

        window.Show();
        listView.ApplyTemplate();
        scrollViewer.ApplyTemplate();

        Assert.Equal(new Thickness(1), listView.BorderThickness);
        Assert.Equal(new CornerRadius(4), listView.CornerRadius);
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(application.Resources["Wcl.Surface"]).Color,
            Assert.IsType<SolidColorBrush>(listView.Background).Color);
        Assert.Equal(
            Assert.IsType<SolidColorBrush>(application.Resources["Wcl.Surface"]).Color,
            Assert.IsType<SolidColorBrush>(scrollViewer.Background).Color);

        window.Close();
    }

    [Fact]
    public void PaletteRejectsUnknownThemeVariant()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WclPalette.For((WclThemeVariant)99));
    }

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
