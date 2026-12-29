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

        application.Styles.Add(new Style(selector => selector.OfType<WclButton>())
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(Layoutable.MinWidthProperty, 64d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 6)),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4)),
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
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(2))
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
                new Setter(Layoutable.MinHeightProperty, 28d),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.TemplateProperty, CreateCheckBoxTemplate(checkBoxAccent, new SolidColorBrush(Color.Parse(palette.Border))))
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
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(Layoutable.MinWidthProperty, 120d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 6)),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4))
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
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(2))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Class("wcl-combo-box").Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.55d) }
        });

        // ComboBox items live in the native popup, but their visual tokens belong to WCL.
        application.Styles.Add(new Style(selector => selector.OfType<ComboBoxItem>().Class("wcl-combo-box-item"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 6)),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(3))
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

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box"))
        {
            Setters =
            {
                new Setter(Layoutable.MinHeightProperty, 32d),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 6)),
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse(palette.Surface))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse(palette.Foreground))),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Border))),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(4)),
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
                new Setter(Border.BorderThicknessProperty, new Thickness(1)),
                new Setter(Border.CornerRadiusProperty, new CornerRadius(4))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box").Class(":focus")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters =
            {
                new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.Parse(palette.Accent))),
                new Setter(Border.BorderThicknessProperty, new Thickness(2))
            }
        });

        application.Styles.Add(new Style(selector => selector.OfType<TextBox>().Class("wcl-text-box").Class(":disabled")
            .Template().Descendant().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.55d) }
        });
    }

    private static FuncControlTemplate<WclCheckBox> CreateCheckBoxTemplate(IBrush accent, IBrush borderBrush) =>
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
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = uncheckedBorder,
                Background = Brushes.Transparent,
                Child = checkmark
            };

            void UpdateCheckVisual()
            {
                var isChecked = checkBox.IsChecked == true;
                checkmark.Opacity = isChecked ? 1 : 0;
                indicator.Background = isChecked ? accent : Brushes.Transparent;
                indicator.BorderBrush = isChecked ? accent : uncheckedBorder;
            }

            checkBox.PropertyChanged += (_, args) =>
            {
                if (args.Property == ToggleButton.IsCheckedProperty)
                    UpdateCheckVisual();
            };
            checkBox.GotFocus += (_, _) =>
            {
                indicator.BorderBrush = accent;
                indicator.BorderThickness = new Thickness(2);
            };
            checkBox.LostFocus += (_, _) =>
            {
                indicator.BorderThickness = new Thickness(1);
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
