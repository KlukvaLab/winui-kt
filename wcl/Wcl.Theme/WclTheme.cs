using Avalonia.Controls.Presenters;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Wcl.Controls;

namespace Wcl.Theme;

public enum WclThemeVariant
{
    Light,
    Dark
}

/// <summary>
/// WCL-owned theme tokens and first-party control templates. Avalonia supplies the
/// rendering and input primitives; WCL supplies its own Button and CheckBox visuals.
/// </summary>
public static class WclTheme
{
    public static void Apply(Application application, WclThemeVariant variant)
    {
        ArgumentNullException.ThrowIfNull(application);

        application.RequestedThemeVariant =
            variant == WclThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;

        var palette = WclPalette.For(variant);
        var metrics = WclMetrics.Default;

        application.Resources["Wcl.WindowBackground"] = new SolidColorBrush(Color.Parse(palette.WindowBackground));
        application.Resources["Wcl.Surface"] = new SolidColorBrush(Color.Parse(palette.Surface));
        application.Resources["Wcl.Foreground"] = new SolidColorBrush(Color.Parse(palette.Foreground));
        application.Resources["Wcl.Accent"] = new SolidColorBrush(Color.Parse(palette.Accent));
        application.Resources["Wcl.Border"] = new SolidColorBrush(Color.Parse(palette.Border));
        application.Resources["Wcl.HoverSurface"] = new SolidColorBrush(Color.Parse(palette.HoverSurface));
        application.Resources["Wcl.PressedSurface"] = new SolidColorBrush(Color.Parse(palette.PressedSurface));
        application.Resources["Wcl.DisabledSurface"] = new SolidColorBrush(Color.Parse(palette.DisabledSurface));
        application.Resources["Wcl.DisabledForeground"] = new SolidColorBrush(Color.Parse(palette.DisabledForeground));
        application.Resources["Wcl.Selection"] = new SolidColorBrush(Color.Parse(palette.Selection));
        application.Resources["Wcl.ButtonMinHeight"] = metrics.ButtonMinHeight;
        application.Resources["Wcl.ButtonMinWidth"] = metrics.ButtonMinWidth;
        application.Resources["Wcl.ButtonPadding"] = metrics.ButtonPadding;
        application.Resources["Wcl.CheckBoxMinHeight"] = metrics.CheckBoxMinHeight;
        application.Resources["Wcl.CheckBoxIndicatorSize"] = metrics.CheckBoxIndicatorSize;
        application.Resources["Wcl.CheckBoxIndicatorCornerRadius"] = metrics.CheckBoxIndicatorCornerRadius;
        application.Resources["Wcl.InputMinHeight"] = metrics.InputMinHeight;
        application.Resources["Wcl.ComboBoxMinWidth"] = metrics.ComboBoxMinWidth;
        application.Resources["Wcl.InputPadding"] = metrics.InputPadding;
        application.Resources["Wcl.ComboBoxItemMinHeight"] = metrics.ComboBoxItemMinHeight;
        application.Resources["Wcl.ComboBoxItemPadding"] = metrics.ComboBoxItemPadding;
        application.Resources["Wcl.ControlCornerRadius"] = metrics.ControlCornerRadius;
        application.Resources["Wcl.ItemCornerRadius"] = metrics.ItemCornerRadius;
        application.Resources["Wcl.BorderThickness"] = metrics.BorderThickness;
        application.Resources["Wcl.FocusBorderThickness"] = metrics.FocusBorderThickness;

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>())
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.ButtonMinHeight),
                new Setter(Layoutable.MinWidthProperty, metrics.ButtonMinWidth),
                new Setter(TemplatedControl.PaddingProperty, metrics.ButtonPadding),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.BorderThickness),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ControlCornerRadius),
                new Setter(TemplatedControl.TemplateProperty, CreateButtonTemplate())
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.AccentHover))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":pressed"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.AccentPressed))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":focus"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.FocusBorderThickness)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>().Class(":disabled"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.DisabledSurface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.DisabledForeground)))
            }
        });

        var checkBoxAccent = new SolidColorBrush(Color.Parse(palette.Accent));
        application.Styles.Add(new Style(selector => selector.OfType<WclCheckBox>())
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.CheckBoxMinHeight),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.TemplateProperty, CreateCheckBoxTemplate(checkBoxAccent, new SolidColorBrush(Color.Parse(palette.Border)), metrics))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<WclCheckBox>().Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.55d) }
        });

        // Keep Avalonia's ComboBox template, popup and item-container behavior.
        // WCL owns the control-level palette and interaction-state values.
        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.InputMinHeight),
                new Setter(Layoutable.MinWidthProperty, metrics.ComboBoxMinWidth),
                new Setter(TemplatedControl.PaddingProperty, metrics.InputPadding),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.BorderThickness),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ControlCornerRadius)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box").Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.HoverSurface))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box").Class(":pressed"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.PressedSurface))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box").Class(":focus"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.FocusBorderThickness)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box").Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.55d) }
        });

        // ComboBox items live in the native popup, but their visual tokens belong to WCL.
        application.Styles.Add(new Style(selector => selector.OfType<TextBlock>().Class("wcl-menu-flyout-icon"))
        {
            Setters =
            {
                new Setter(TextBlock.FontSizeProperty, 16d),
                new Setter(TextBlock.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground)))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<Separator>().Class("wcl-menu-flyout-separator"))
        {
            Setters =
            {
                new Setter(Separator.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(Visual.OpacityProperty, 0.8d),
                new Setter(Layoutable.HeightProperty, 1d),
                new Setter(Layoutable.MarginProperty, new Thickness(8, 4))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBoxItem>().Class("wcl-combo-box-item"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.ComboBoxItemMinHeight),
                new Setter(TemplatedControl.PaddingProperty, metrics.ComboBoxItemPadding),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ItemCornerRadius)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBoxItem>().Class("wcl-combo-box-item").Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.HoverSurface))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBoxItem>().Class("wcl-combo-box-item").Class(":selected"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBoxItem>().Class("wcl-combo-box-item").Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.5d) }
        });

        // ListView keeps Avalonia's virtualization, keyboard navigation and selection model.
        // WCL styles the list surface and its item-container states only.
        application.Styles.Add(new Style(selector => selector.OfType<ListBox>().Class("wcl-list-view"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.BorderThickness),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ControlCornerRadius)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>().Class("wcl-list-view-item"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.ComboBoxItemMinHeight),
                new Setter(TemplatedControl.PaddingProperty, metrics.ComboBoxItemPadding),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ItemCornerRadius)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>().Class("wcl-list-view-item").Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.HoverSurface))) }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>().Class("wcl-list-view-item").Class(":selected"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Selection))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground)))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>().Class("wcl-list-view-item").Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.5d) }
        });

        // The native ScrollViewer template remains intact; these values only set its surface.
        application.Styles.Add(new Style(selector => selector.OfType<ScrollViewer>().Class("wcl-scroll-viewer"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground)))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, metrics.InputMinHeight),
                new Setter(TemplatedControl.PaddingProperty, metrics.InputPadding),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(TemplatedControl.BorderThicknessProperty, metrics.BorderThickness),
                new Setter(TemplatedControl.CornerRadiusProperty, metrics.ControlCornerRadius),
                new Setter(TextBox.CaretBrushProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TextBox.SelectionBrushProperty, new SolidColorBrush(Color.Parse(palette.Selection))),
                new Setter(TextBox.SelectionForegroundBrushProperty, Brushes.White)
            }
        });

        // Keep Avalonia's editing template and its required TextPresenter/ScrollViewer
        // parts, but replace the visual surface with WCL-owned palette values.
        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(Border.BorderThicknessProperty, metrics.BorderThickness),
                new Setter(Border.CornerRadiusProperty, metrics.ControlCornerRadius)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box").Class(":pointerover")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.HoverSurface))),
                new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.AccentHover)))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box").Class(":focus")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters =
            {
                new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(Border.BorderThicknessProperty, metrics.FocusBorderThickness)
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box").Class(":disabled")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.55d) }
        });
    }

    private static FuncControlTemplate<WclCheckBox> CreateCheckBoxTemplate(IBrush accent, IBrush borderBrush, WclMetrics metrics) =>
        new((checkBox, nameScope) =>
        {
            var checkmark = new Avalonia.Controls.Shapes.Path
            {
                Name = "PART_Checkmark",
                Data = Geometry.Parse("M 2,8 L 6,12 L 14,3"),
                Stroke = Brushes.White,
                StrokeThickness = 2,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Margin = new Thickness(1),
                Opacity = 0
            };
            var uncheckedBorder = borderBrush;
            var indicator = new Border
            {
                Name = "PART_Indicator",
                Width = metrics.CheckBoxIndicatorSize,
                Height = metrics.CheckBoxIndicatorSize,
                CornerRadius = metrics.CheckBoxIndicatorCornerRadius,
                BorderThickness = metrics.BorderThickness,
                BorderBrush = uncheckedBorder,
                Background = Brushes.Transparent,
                Child = checkmark
            };

            void UpdateCheckVisual()
            {
                var isChecked = checkBox.IsChecked == true;
                var isIndeterminate = checkBox.IsChecked is null;
                checkmark.Data = isIndeterminate
                    ? Geometry.Parse("M 3,8 L 13,8")
                    : Geometry.Parse("M 2,8 L 6,12 L 14,3");
                checkmark.Opacity = isChecked || isIndeterminate ? 1 : 0;
                indicator.Background = isChecked || isIndeterminate ? accent : Brushes.Transparent;
                indicator.BorderBrush = isChecked || isIndeterminate ? accent : uncheckedBorder;
            }

            checkBox.PropertyChanged += (_, args) =>
            {
                if (args.Property == ToggleButton.IsCheckedProperty)
                    UpdateCheckVisual();
            };
            checkBox.GotFocus += (_, _) =>
            {
                indicator.BorderBrush = accent;
                indicator.BorderThickness = metrics.FocusBorderThickness;
            };
            checkBox.LostFocus += (_, _) =>
            {
                indicator.BorderThickness = metrics.BorderThickness;
                UpdateCheckVisual();
            };
            UpdateCheckVisual();
            var contentPresenter = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentControl.ContentTemplateProperty),
                [!ContentPresenter.ForegroundProperty] = new TemplateBinding(TemplatedControl.ForegroundProperty),
                [!ContentPresenter.HorizontalAlignmentProperty] = new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [!ContentPresenter.VerticalAlignmentProperty] = new TemplateBinding(ContentControl.VerticalContentAlignmentProperty)
            };

            nameScope.Register("PART_Indicator", indicator);
            nameScope.Register("PART_Checkmark", checkmark);
            nameScope.Register("PART_ContentPresenter", contentPresenter);

            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { indicator, contentPresenter }
            };
        });

    private static FuncControlTemplate<WclButton> CreateButtonTemplate() =>
        new((button, _) => new Border
        {
            Name = "PART_Surface",
            [!Border.BackgroundProperty] = new TemplateBinding(TemplatedControl.BackgroundProperty),
            [!Border.BorderBrushProperty] = new TemplateBinding(TemplatedControl.BorderBrushProperty),
            [!Border.BorderThicknessProperty] = new TemplateBinding(TemplatedControl.BorderThicknessProperty),
            [!Border.CornerRadiusProperty] = new TemplateBinding(TemplatedControl.CornerRadiusProperty),
            [!Border.PaddingProperty] = new TemplateBinding(TemplatedControl.PaddingProperty),
            Child = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentControl.ContentTemplateProperty),
                [!ContentPresenter.ForegroundProperty] = new TemplateBinding(TemplatedControl.ForegroundProperty),
                [!ContentPresenter.HorizontalAlignmentProperty] = new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [!ContentPresenter.VerticalAlignmentProperty] = new TemplateBinding(ContentControl.VerticalContentAlignmentProperty),
                RecognizesAccessKey = true
            }
        });

}
