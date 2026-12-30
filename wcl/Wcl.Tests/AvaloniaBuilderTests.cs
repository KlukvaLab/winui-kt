using Avalonia.Automation;
using Avalonia.Animation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Threading;
using Wcl.Avalonia;
using Wcl.Controls;
using Wcl.IR;
using Wcl.Parser;
using Wcl.Runtime;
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

    private sealed class TemplateAwareButton : global::Wcl.Runtime.WclButton
    {
        public UIElement? AppliedPart { get; private set; }
        public int ApplyCount { get; private set; }

        protected override void OnApplyTemplate()
        {
            ApplyCount++;
            AppliedPart = GetTemplateChild("PART_ContentPresenter");
        }

        public UIElement? GetTemplatePartForTest(string name) => GetTemplateChild(name);
    }


    [Fact]
    public void RuntimeButtonMaterializesFlyoutMenuItems()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Actions">
                        <Button.Flyout>
                            <MenuFlyoutItem Text="Open" KeyboardAcceleratorTextOverride="Ctrl+O" />
                            <MenuFlyoutItem Text="Unavailable" IsEnabled="False" />
                            <MenuFlyoutItem Text="Settings" Icon="⚙" />
                            <ToggleMenuFlyoutItem Text="Show grid" IsChecked="True" />
                            <ToggleMenuFlyoutItem Text="Snap to grid" IsEnabled="False" />
                            <MenuFlyoutSubItem Text="Export" Icon="⇧">
                                <MenuFlyoutItem Text="As PDF" />
                                <MenuFlyoutSubItem Text="Images">
                                    <MenuFlyoutItem Text="PNG" />
                                    <MenuFlyoutItem Text="SVG" />
                                </MenuFlyoutSubItem>
                                <MenuFlyoutSeparator />
                                <ToggleMenuFlyoutItem Text="Include metadata" IsChecked="True" />
                            </MenuFlyoutSubItem>
                            <MenuFlyoutSeparator />
                        </Button.Flyout>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(
            runtimeButton.GetType().GetProperty("NativeControl")!.GetValue(runtimeButton));
        var flyout = Assert.IsType<Flyout>(nativeButton.Flyout);
        var menu = Assert.IsType<StackPanel>(flyout.Content);
        var items = menu.Children.ToArray();

        Assert.Equal(7, items.Length);
        Assert.Equal("Open", Assert.IsAssignableFrom<MenuItem>(items[0]).Header);
        Assert.NotNull(Assert.IsAssignableFrom<MenuItem>(items[0]).InputGesture);
        Assert.True(Assert.IsAssignableFrom<MenuItem>(items[0]).IsEnabled);
        Assert.Equal("Unavailable", Assert.IsAssignableFrom<MenuItem>(items[1]).Header);
        Assert.False(Assert.IsAssignableFrom<MenuItem>(items[1]).IsEnabled);
        var iconItem = Assert.IsAssignableFrom<MenuItem>(items[2]);
        var iconHeader = Assert.IsType<StackPanel>(iconItem.Header);
        Assert.Equal(2, iconHeader.Children.Count);
        Assert.Equal("⚙", Assert.IsType<TextBlock>(iconHeader.Children[0]).Text);
        Assert.Equal("Settings", Assert.IsType<TextBlock>(iconHeader.Children[1]).Text);
        var checkedItem = Assert.IsType<Wcl.Controls.WclToggleMenuFlyoutItem>(items[3]);
        Assert.Equal(MenuItemToggleType.CheckBox, checkedItem.ToggleType);
        Assert.True(checkedItem.IsChecked);
        var uncheckedItem = Assert.IsType<Wcl.Controls.WclToggleMenuFlyoutItem>(items[4]);
        Assert.False(uncheckedItem.IsChecked);
        Assert.False(uncheckedItem.IsEnabled);
        var exportItem = Assert.IsType<Wcl.Controls.WclMenuFlyoutSubItem>(items[5]);
        var exportHeader = Assert.IsType<StackPanel>(exportItem.Header);
        Assert.Equal("⇧", Assert.IsType<TextBlock>(exportHeader.Children[0]).Text);
        Assert.Equal("Export", Assert.IsType<TextBlock>(exportHeader.Children[1]).Text);
        Assert.Equal(4, exportItem.Items.Count);
        Assert.Equal("As PDF", Assert.IsAssignableFrom<MenuItem>(exportItem.Items[0]).Header);
        var imagesItem = Assert.IsType<Wcl.Controls.WclMenuFlyoutSubItem>(exportItem.Items[1]);
        Assert.Equal(2, imagesItem.Items.Count);
        Assert.Equal("PNG", Assert.IsAssignableFrom<MenuItem>(imagesItem.Items[0]).Header);
        Assert.Equal("SVG", Assert.IsAssignableFrom<MenuItem>(imagesItem.Items[1]).Header);
        Assert.IsType<Wcl.Controls.WclMenuFlyoutSeparator>(exportItem.Items[2]);
        var metadataItem = Assert.IsType<Wcl.Controls.WclToggleMenuFlyoutItem>(exportItem.Items[3]);
        Assert.True(metadataItem.IsChecked);
        Assert.IsType<Wcl.Controls.WclMenuFlyoutSeparator>(items[6]);
    }

    [Fact]
    public void RuntimeWindowDispatchesKeyboardAcceleratorToMenuItem()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Actions">
                        <Button.Flyout>
                            <MenuFlyoutItem Text="Open">
                                <MenuFlyoutItem.KeyboardAccelerators>
                                    <KeyboardAccelerator Key="O" Modifiers="Control" />
                                </MenuFlyoutItem.KeyboardAccelerators>
                            </MenuFlyoutItem>
                            <MenuFlyoutItem Text="Disabled" IsEnabled="False">
                                <MenuFlyoutItem.KeyboardAccelerators>
                                    <KeyboardAccelerator Key="X" Modifiers="Control" />
                                </MenuFlyoutItem.KeyboardAccelerators>
                            </MenuFlyoutItem>
                            <MenuFlyoutSubItem Text="More">
                                <MenuFlyoutItem Text="Save">
                                    <MenuFlyoutItem.KeyboardAccelerators>
                                        <KeyboardAccelerator Key="S" Modifiers="Control, Shift" />
                                    </MenuFlyoutItem.KeyboardAccelerators>
                                </MenuFlyoutItem>
                            </MenuFlyoutSubItem>
                        </Button.Flyout>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(
            runtimeButton.GetType().GetProperty("NativeControl")!.GetValue(runtimeButton));
        var menu = Assert.IsType<StackPanel>(Assert.IsType<Flyout>(nativeButton.Flyout).Content);
        var open = Assert.IsAssignableFrom<MenuItem>(menu.Children[0]);
        var disabled = Assert.IsAssignableFrom<MenuItem>(menu.Children[1]);
        Assert.False(disabled.IsEnabled);
        var submenu = Assert.IsType<Wcl.Controls.WclMenuFlyoutSubItem>(menu.Children[2]);
        Assert.NotNull(open.InputGesture);
        var save = Assert.IsAssignableFrom<MenuItem>(Assert.Single(submenu.Items));
        var openClicks = 0;
        var saveClicks = 0;
        open.Click += (_, _) => openClicks++;
        save.Click += (_, _) => saveClicks++;

        var openArgs = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.O,
            KeyModifiers = KeyModifiers.Control
        };
        window.RaiseEvent(openArgs);
        Assert.True(openArgs.Handled);
        Assert.Equal(1, openClicks);
        Assert.Equal(0, saveClicks);

        var disabledArgs = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.X,
            KeyModifiers = KeyModifiers.Control
        };
        window.RaiseEvent(disabledArgs);
        Assert.False(disabledArgs.Handled);

        var saveArgs = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.S,
            KeyModifiers = KeyModifiers.Control | KeyModifiers.Shift
        };
        window.RaiseEvent(saveArgs);
        Assert.True(saveArgs.Handled);
        Assert.Equal(1, saveClicks);
    }

    [Fact]
    public void RuntimeWindowRejectsDuplicateKeyboardAccelerators()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Actions">
                    <Button.Flyout>
                        <MenuFlyoutItem Text="First">
                            <MenuFlyoutItem.KeyboardAccelerators>
                                <KeyboardAccelerator Key="O" Modifiers="Control" />
                            </MenuFlyoutItem.KeyboardAccelerators>
                        </MenuFlyoutItem>
                        <MenuFlyoutItem Text="Second">
                            <MenuFlyoutItem.KeyboardAccelerators>
                                <KeyboardAccelerator Key="O" Modifiers="Control" />
                            </MenuFlyoutItem.KeyboardAccelerators>
                        </MenuFlyoutItem>
                    </Button.Flyout>
                </Button>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("assigned to more than one menu item", exception.Message);
    }

    [Fact]
    public void RuntimeButtonMaterializesRadioMenuFlyoutItemsWithGroups()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="View">
                        <Button.Flyout>
                            <RadioMenuFlyoutItem Text="List" GroupName="view" IsChecked="True" />
                            <RadioMenuFlyoutItem Text="Details" GroupName="view" />
                            <RadioMenuFlyoutItem Text="Compact" GroupName="density" IsChecked="True" />
                        </Button.Flyout>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(
            runtimeButton.GetType().GetProperty("NativeControl")!.GetValue(runtimeButton));
        var menu = Assert.IsType<StackPanel>(Assert.IsType<Flyout>(nativeButton.Flyout).Content);
        var list = Assert.IsType<Wcl.Controls.WclRadioMenuFlyoutItem>(menu.Children[0]);
        var details = Assert.IsType<Wcl.Controls.WclRadioMenuFlyoutItem>(menu.Children[1]);
        var compact = Assert.IsType<Wcl.Controls.WclRadioMenuFlyoutItem>(menu.Children[2]);

        Assert.Equal(MenuItemToggleType.Radio, list.ToggleType);
        Assert.Equal("view", list.GroupName);
        Assert.True(list.IsChecked);
        Assert.Equal("view", details.GroupName);
        Assert.False(details.IsChecked);
        Assert.Equal("density", compact.GroupName);
        Assert.True(compact.IsChecked);

        details.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.True(details.IsChecked);
        Assert.False(list.IsChecked);
        Assert.True(compact.IsChecked);
    }

    [Fact]
    public void RuntimeBuilderMaterializesVisualStatesAndAppliesTypedSetters()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <Button>
                        <Button.Template>
                            <ControlTemplate>
                                <Border x:Name="Surface">
                                    <VisualStateManager.VisualStateGroups>
                                        <VisualStateGroup x:Name="CommonStates">
                                            <VisualStateGroup.Transitions>
                                                <VisualTransition GeneratedDuration="0:0:0.2" />
                                            </VisualStateGroup.Transitions>
                                            <VisualState x:Name="Normal">
                                                <VisualState.Setters>
                                                    <Setter Target="Label.Text" Value="Ready" />
                                                    <Setter Target="Surface.Opacity" Value="1" />
                                                    <Setter Target="Surface.Width" Value="180" />
                                                    <Setter Target="Surface.Margin" Value="4" />
                                                    <Setter Target="Surface.Padding" Value="8" />
                                                </VisualState.Setters>
                                            </VisualState>
                                            <VisualState x:Name="PointerOver">
                                                <VisualState.Setters>
                                                    <Setter Target="Label.Text" Value="Hovered" />
                                                    <Setter Target="Surface.Opacity" Value="0.6" />
                                                </VisualState.Setters>
                                            </VisualState>
                                        </VisualStateGroup>
                                        <VisualStateGroup x:Name="SizeStates">
                                            <VisualStateGroup.Transitions>
                                                <VisualTransition GeneratedDuration="0:0:0.4" />
                                            </VisualStateGroup.Transitions>
                                            <VisualState x:Name="SizeCompact">
                                                <VisualState.Setters>
                                                    <Setter Target="Surface.Width" Value="90" />
                                                </VisualState.Setters>
                                            </VisualState>
                                            <VisualState x:Name="SizeExpanded">
                                                <VisualState.Setters>
                                                    <Setter Target="Surface.Width" Value="180" />
                                                </VisualState.Setters>
                                            </VisualState>
                                        </VisualStateGroup>
                                    </VisualStateManager.VisualStateGroups>
                                    <TextBlock x:Name="Label" Text="Default" />
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsAssignableFrom<WclControl>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var label = Assert.IsAssignableFrom<WclTextBlock>(button.FindTemplateName("Label"));
        var surface = Assert.IsAssignableFrom<WclBorder>(button.PresentedContent);

        Assert.True(WclVisualStateManager.GoToState(button, "Normal"));
        Assert.Equal("Ready", label.Text);
        Assert.Equal(1d, surface.Opacity);

        var nativeSurface = Assert.IsAssignableFrom<Control>(
            surface.GetType().GetProperty("NativeControl")!.GetValue(surface));
        Assert.Equal(180d, nativeSurface.Width);
        Assert.Equal(default, nativeSurface.Margin);
        Assert.Equal(new Thickness(8), Assert.IsType<Border>(nativeSurface).Padding);

        Assert.True(WclVisualStateManager.GoToState(button, "PointerOver"));
        Assert.Equal("Hovered", label.Text);
        Assert.Equal(0.6d, surface.Opacity);
        var animatedProperties = nativeSurface.Transitions!
            .OfType<TransitionBase>()
            .Select(transition => transition.Property!.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Opacity", animatedProperties);
        Assert.Contains("Width", animatedProperties);
        Assert.Contains("Margin", animatedProperties);
        Assert.Contains("Padding", animatedProperties);

        var widthTransition = nativeSurface.Transitions!.OfType<TransitionBase>()
            .Single(transition => transition.Property == Layoutable.WidthProperty);
        Assert.True(WclVisualStateManager.GoToState(button, "SizeStates", "SizeCompact"));
        Assert.Equal(TimeSpan.FromMilliseconds(400), widthTransition.Duration);
        Assert.Equal(90d, nativeSurface.Width);
        Assert.True(WclVisualStateManager.GoToState(button, "SizeStates", "SizeExpanded"));
        Assert.Equal(TimeSpan.FromMilliseconds(400), widthTransition.Duration);
        Assert.Equal(180d, nativeSurface.Width);
    }

    [Fact]
    public void RuntimeWindowAppliesMinimumWidthAndHeightConstraints()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    Width="800" Height="600" MinWidth="480" MinHeight="320">
                <Grid />
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));

        Assert.Equal(800d, window.Width);
        Assert.Equal(600d, window.Height);
        Assert.Equal(480d, window.MinWidth);
        Assert.Equal(320d, window.MinHeight);
    }

    [Fact]
    public void RuntimeTextBoxAppliesTextWrappingToNativeEditor()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="320" Height="180">
                <Grid>
                    <TextBox Width="220" Height="96" AcceptsReturn="True" TextWrapping="Wrap" Text="A long editable line that should wrap inside the text box instead of extending horizontally." />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeTextBox = Assert.IsAssignableFrom<Wcl.Runtime.WclTextBox>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeTextBox = Assert.IsType<Wcl.Controls.WclTextBox>(runtimeTextBox.GetType().GetProperty("NativeControl")!.GetValue(runtimeTextBox));

        Assert.Equal(WclTextWrapping.Wrap, runtimeTextBox.TextWrapping);
        Assert.Equal(global::Avalonia.Media.TextWrapping.Wrap, nativeTextBox.TextWrapping);
        Assert.True(runtimeTextBox.AcceptsReturn);
        Assert.True(nativeTextBox.AcceptsReturn);
        Assert.Equal(runtimeTextBox.Text, nativeTextBox.Text);
    }

    [Fact]
    public void RuntimeTextBlockWrapsWithinTheAvailableWindowWidthWhenRequested()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="320" Height="240">
                <Grid>
                    <TextBlock TextWrapping="Wrap" Text="A long line of text that should wrap when the available window width becomes smaller." />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeText = Assert.IsType<TextBlock>(runtimeText.GetType().GetProperty("NativeControl")!.GetValue(runtimeText));

        Assert.Equal(WclTextWrapping.Wrap, runtimeText.TextWrapping);
        Assert.Equal(global::Avalonia.Media.TextWrapping.Wrap, nativeText.TextWrapping);

        presenter.Measure(new Size(120, 240));
        var narrowHeight = runtimeText.DesiredSize.Height;
        presenter.Arrange(new Rect(0, 0, 120, 240));

        presenter.Measure(new Size(300, 240));
        var wideHeight = runtimeText.DesiredSize.Height;
        presenter.Arrange(new Rect(0, 0, 300, 240));

        Assert.True(narrowHeight > wideHeight,
            $"Expected wrapped text to need more height at 120px than at 300px; got {narrowHeight} and {wideHeight}.");
    }

    [Fact]
    public void RuntimeBuilderRejectsUnsupportedVisualStateSetterPropertyWithSourceLocation()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <Button>
                        <Button.Template>
                            <ControlTemplate>
                                <Border>
                                    <VisualStateManager.VisualStateGroups>
                                        <VisualStateGroup x:Name="CommonStates">
                                            <VisualState x:Name="Normal">
                                                <VisualState.Setters>
                                                    <Setter Target="Surface.Background" Value="Red" />
                                                </VisualState.Setters>
                                            </VisualState>
                                        </VisualStateGroup>
                                    </VisualStateManager.VisualStateGroups>
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("not supported", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RuntimeBuilderRejectsInvalidVisualStateSetterValuesDuringTemplateMaterialization()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <Button>
                        <Button.Template>
                            <ControlTemplate>
                                <Border x:Name="Surface">
                                    <VisualStateManager.VisualStateGroups>
                                        <VisualStateGroup x:Name="CommonStates">
                                            <VisualState x:Name="Invalid">
                                                <VisualState.Setters>
                                                    <Setter Target="Surface.Opacity" Value="2.5" />
                                                </VisualState.Setters>
                                            </VisualState>
                                        </VisualStateGroup>
                                    </VisualStateManager.VisualStateGroups>
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("Invalid value", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void ButtonDisabledVisualStateTracksInheritedAvaloniaEnabledState()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid IsEnabled="False">
                    <Button>
                        <Button.Template>
                            <ControlTemplate>
                                <Border x:Name="Surface">
                                    <VisualStateManager.VisualStateGroups>
                                        <VisualStateGroup x:Name="CommonStates">
                                            <VisualState x:Name="Normal">
                                                <VisualState.Setters>
                                                    <Setter Target="Label.Text" Value="Normal" />
                                                </VisualState.Setters>
                                            </VisualState>
                                            <VisualState x:Name="Disabled">
                                                <VisualState.Setters>
                                                    <Setter Target="Label.Text" Value="Disabled" />
                                                </VisualState.Setters>
                                            </VisualState>
                                        </VisualStateGroup>
                                    </VisualStateManager.VisualStateGroups>
                                    <TextBlock x:Name="Label" Text="Default" />
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeGrid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var button = Assert.IsAssignableFrom<WclControl>(Assert.Single(runtimeGrid.VisualChildren));
        var label = Assert.IsAssignableFrom<WclTextBlock>(button.FindTemplateName("Label"));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(Assert.Single(presenter.Children));

        Assert.False(nativeButton.IsEffectivelyEnabled);
        Assert.Equal("Disabled", label.Text);

        runtimeGrid.IsEnabled = true;

        Assert.True(nativeButton.IsEffectivelyEnabled);
        Assert.Equal("Normal", label.Text);
    }

    [Fact]
    public void RuntimeBuilderAppliesImplicitStylesAndLocalValuesOverrideStyleSetters()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style TargetType="Button">
                        <Setter Property="Width" Value="180" />
                        <Setter Property="Opacity" Value="0.5" />
                        <Setter Property="Padding" Value="10,6" />
                    </Style>
                    <Style TargetType="TextBlock">
                        <Setter Property="Text" Value="Styled" />
                        <Setter Property="TextWrapping" Value="Wrap" />
                    </Style>
                </Window.Resources>
                <Grid>
                    <Button Width="240" Content="Action" />
                    <TextBlock Text="Local" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(grid.VisualChildren[0]);
        var text = Assert.IsAssignableFrom<WclTextBlock>(grid.VisualChildren[1]);

        Assert.Equal(240, button.Width);
        Assert.Equal(0.5, button.Opacity);
        Assert.Equal(new WclThickness(10, 6, 10, 6), button.Padding);
        Assert.Equal("Local", text.Text);
        Assert.Equal(WclTextWrapping.Wrap, text.TextWrapping);
        Assert.True(button.HasStyleValue(FrameworkElement.OpacityProperty,
            Assert.IsType<WclStyle>(window.Content is WclAvaloniaPresenter p ? p.RuntimeRoot.Resources.Get("__wcl_implicit_style__:Button") : null).Setters[1]));
    }

    [Fact]
    public void RuntimeBuilderAppliesExplicitStyleAndRejectsMismatchedTargetType()
    {
        const string validXaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style x:Key="CompactButton" TargetType="Button">
                        <Setter Property="Height" Value="32" />
                    </Style>
                </Window.Resources>
                <Button Style="{StaticResource CompactButton}" />
            </Window>
            """;
        var validWindow = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(validXaml));
        var validButton = Assert.IsType<Wcl.Controls.WclButton>(validWindow.Content);
        Assert.Equal(32, validButton.Height);

        const string invalidXaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style x:Key="WrongStyle" TargetType="TextBlock">
                        <Setter Property="Text" Value="Wrong" />
                    </Style>
                </Window.Resources>
                <Button Style="{StaticResource WrongStyle}" />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidXaml)));
        Assert.Contains("does not match", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LegacyDirectBuilderRejectsStyleInsteadOfSilentlyIgnoringIt()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Button Style="{StaticResource MissingStyle}" />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("only through BuildRuntimeWindow", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderRejectsUnsupportedStyleSetterForTargetType()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style TargetType="Button">
                        <Setter Property="TextWrapping" Value="Wrap" />
                    </Style>
                </Window.Resources>
                <Button />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("not supported for TargetType 'Button'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderUsesNearestImplicitStyleResourceScope()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style TargetType="Button">
                        <Setter Property="Width" Value="120" />
                    </Style>
                </Window.Resources>
                <Grid>
                    <Grid.Resources>
                        <Style TargetType="Button">
                            <Setter Property="Width" Value="240" />
                        </Style>
                    </Grid.Resources>
                    <Button Content="Nearest style" />
                </Grid>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(Assert.IsType<WclGrid>(presenter.RuntimeRoot).VisualChildren[0]);
        Assert.Equal(240, button.Width);
    }

    [Fact]
    public void RuntimeBuilderRejectsDuplicateImplicitStyleKeys()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style TargetType="Button"><Setter Property="Width" Value="100" /></Style>
                    <Style TargetType="Button"><Setter Property="Width" Value="200" /></Style>
                </Window.Resources>
                <Button />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("Duplicate resource key", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderValidatesStyleSetterValuesEvenWhenStyleIsUnused()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style x:Key="Unused" TargetType="Button">
                        <Setter Property="Width" Value="Infinity" />
                    </Style>
                </Window.Resources>
                <TextBlock Text="No Button uses the style" />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("Style Setter value", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RuntimeBuilderResolvesWindowSolidColorBrushResources()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <SolidColorBrush x:Key="AccentBrush" Color="#336699" />
                </Window.Resources>
                <TextBlock Text="Ready" Foreground="{StaticResource AccentBrush}" />
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var text = Assert.IsType<TextBlock>(window.Content);
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground);
        Assert.Equal(Color.Parse("#336699"), brush.Color);
    }

    [Fact]
    public void RuntimeBuilderResolvesNearestNestedResourceScope()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <SolidColorBrush x:Key="AccentBrush" Color="#112233" />
                </Window.Resources>
                <Grid>
                    <Grid.Resources>
                        <SolidColorBrush x:Key="AccentBrush" Color="#AABBCC" />
                    </Grid.Resources>
                    <TextBlock Text="Nested" Foreground="{StaticResource AccentBrush}" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeGrid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(Assert.Single(runtimeGrid.VisualChildren));
        var nativeText = Assert.IsType<TextBlock>(Assert.Single(presenter.Children));
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(nativeText.Foreground);

        Assert.Equal(Color.Parse("#AABBCC"), brush.Color);
        Assert.True(runtimeGrid.Resources.TryGetValue("AccentBrush", out var resource));
        Assert.IsType<WclSolidColorBrush>(resource);
        Assert.True(runtimeText.TryFindResource("AccentBrush", out var inherited));
        Assert.Equal(resource, inherited);
    }

    [Fact]
    public void RuntimeBuilderReportsMissingStaticResourceAtUseSite()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Foreground="{StaticResource MissingBrush}" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("MissingBrush", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RuntimeBuilderRejectsUnsupportedResourceTypesWithoutActivation()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Object x:Key="Dangerous" />
                </Window.Resources>
                <TextBlock Text="Safe" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("not supported", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SolidColorBrush", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderRejectsStaticResourceOnUnsupportedProperty()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{StaticResource SomeText}" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("only for Background, Foreground, Padding, Margin, Width, Height and Opacity", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderResolvesDoubleResourcesForWidthHeightAndOpacity()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <x:Double x:Key="ControlWidth">240</x:Double>
                    <x:Double x:Key="ControlHeight">48</x:Double>
                    <x:Double x:Key="FadedOpacity">0.65</x:Double>
                </Window.Resources>
                <Grid>
                    <Button Content="Run"
                            Width="{StaticResource ControlWidth}"
                            Height="{StaticResource ControlHeight}"
                            Opacity="{StaticResource FadedOpacity}" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeGrid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(runtimeGrid.VisualChildren[0]);

        Assert.Equal(240, button.Width);
        Assert.Equal(48, button.Height);
        Assert.Equal(0.65, button.Opacity);
        Assert.True(runtimeGrid.Resources.TryGetValue("ControlWidth", out var resource));
        Assert.Equal(240d, Assert.IsType<double>(resource));
    }

    [Fact]
    public void RuntimeBuilderRejectsInvalidDoubleResourceValues()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <x:Double x:Key="BadWidth">NaN</x:Double>
                </Window.Resources>
                <Button Width="{StaticResource BadWidth}" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("finite and non-negative", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderResolvesThicknessResourcesForPaddingAndMargin()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Thickness x:Key="ButtonPadding">8,4</Thickness>
                    <Thickness x:Key="OuterMargin">1,2,3,4</Thickness>
                </Window.Resources>
                <Grid>
                    <Button Content="Padded" Padding="{StaticResource ButtonPadding}" />
                    <TextBlock Text="Margin" Margin="{StaticResource OuterMargin}" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeGrid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(runtimeGrid.VisualChildren[0]);
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(runtimeGrid.VisualChildren[1]);
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var nativeText = Assert.IsType<TextBlock>(presenter.Children[1]);

        Assert.Equal(new WclThickness(8, 4), runtimeButton.Padding);
        Assert.Equal(new Thickness(8, 4), nativeButton.Padding);
        Assert.Equal(new WclThickness(1, 2, 3, 4), runtimeText.Margin);
        // WCL Runtime owns Margin and applies it during its own layout pass; it is not copied to the native child.
        Assert.True(runtimeGrid.Resources.TryGetValue("ButtonPadding", out var resource));
        Assert.Equal(new WclThickness(8, 4), Assert.IsType<WclThickness>(resource));
    }

    [Fact]
    public void RuntimeBuilderRejectsThicknessResourceUsedAsBrush()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Thickness x:Key="Spacing">4</Thickness>
                </Window.Resources>
                <TextBlock Foreground="{StaticResource Spacing}" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("requires a brush", exception.Message, StringComparison.Ordinal);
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

        var button = Assert.IsType<Wcl.Controls.WclButton>(panel.Children[1]);
        Assert.Equal("Click me", button.Content);
        Assert.Equal(new Thickness(12, 6), button.Padding);
        Assert.Equal(typeof(Wcl.Controls.WclButton), button.StyleKey);

        var textBox = Assert.IsType<Wcl.Controls.WclTextBox>(panel.Children[2]);
        Assert.Equal("Editable", textBox.Text);
        Assert.Equal(typeof(TextBox), textBox.StyleKey);
        Assert.Equal(240d, textBox.Width);
    }

    [Fact]
    public void BuildsGridDefinitionsAndAttachedChildPlacement()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="2*" />
                    </Grid.RowDefinitions>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="120" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <TextBlock Text="Header" Grid.Row="0" Grid.Column="0" />
                    <Button Content="Main" Grid.Row="1" Grid.Column="1" Grid.ColumnSpan="1" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var grid = Assert.IsType<Grid>(window.Content);

        Assert.Equal(2, grid.RowDefinitions.Count);
        Assert.True(grid.RowDefinitions[0].Height.IsAuto);
        Assert.True(grid.RowDefinitions[1].Height.IsStar);
        Assert.Equal(2, grid.RowDefinitions[1].Height.Value);
        Assert.Equal(2, grid.ColumnDefinitions.Count);
        Assert.Equal(120, grid.ColumnDefinitions[0].Width.Value);
        Assert.True(grid.ColumnDefinitions[1].Width.IsStar);

        var header = Assert.IsType<TextBlock>(grid.Children[0]);
        Assert.Equal(0, Grid.GetRow(header));
        Assert.Equal(0, Grid.GetColumn(header));
        var main = Assert.IsAssignableFrom<Button>(grid.Children[1]);
        Assert.Equal(1, Grid.GetRow(main));
        Assert.Equal(1, Grid.GetColumn(main));
        Assert.Equal(1, Grid.GetColumnSpan(main));
    }

    [Fact]
    public void RuntimeBuilderUsesWclGridForMeasureAndArrange()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid RowSpacing="5" ColumnSpacing="10">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="30" />
                        <RowDefinition Height="*" MinHeight="40" />
                    </Grid.RowDefinitions>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="100" />
                        <ColumnDefinition Width="*" MinWidth="120" MaxWidth="400" />
                    </Grid.ColumnDefinitions>
                    <TextBlock Text="Header" Grid.Row="0" Grid.Column="0" />
                    <Button Content="Main" Grid.Row="1" Grid.Column="1" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        Assert.True(presenter.ClipToBounds);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        Assert.Equal(5, grid.RowSpacing);
        Assert.Equal(10, grid.ColumnSpacing);
        Assert.Equal(40, grid.RowDefinitions[1].MinHeight);
        Assert.Equal(120, grid.ColumnDefinitions[1].MinWidth);
        Assert.Equal(400, grid.ColumnDefinitions[1].MaxWidth);

        presenter.Measure(new Size(400, 200));
        presenter.Arrange(new Rect(0, 0, 400, 200));

        Assert.Equal(100, grid.ColumnDefinitions[0].ActualWidth);
        Assert.Equal(290, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(30, grid.RowDefinitions[0].ActualHeight);
        Assert.Equal(165, grid.RowDefinitions[1].ActualHeight);
        var header = Assert.IsAssignableFrom<FrameworkElement>(grid.Children[0]);
        var main = Assert.IsAssignableFrom<FrameworkElement>(grid.Children[1]);
        Assert.Equal(new WclRect(0, 0, 100, 30), header.LayoutSlot);
        Assert.Equal(new WclRect(110, 35, 290, 165), main.LayoutSlot);
        Assert.IsType<TextBlock>(presenter.Children[0]);
        Assert.IsAssignableFrom<Button>(presenter.Children[1]);

        // A host resize must trigger a fresh WCL measure/arrange pass, not reuse
        // the Star allocation from the previous 400px-wide pass.
        presenter.Measure(new Size(200, 120));
        presenter.Arrange(new Rect(0, 0, 200, 120));
        Assert.Equal(120, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(85, grid.RowDefinitions[1].ActualHeight);
        Assert.Equal(new WclRect(110, 35, 120, 85), main.LayoutSlot);
        Assert.True(presenter.ClipToBounds);

        // MinWidth is a track constraint, not permission to shrink below 120px.
        // The layout may overflow the viewport, while the root presenter clips pixels.
        presenter.Measure(new Size(80, 80));
        presenter.Arrange(new Rect(0, 0, 80, 80));
        Assert.Equal(120, grid.ColumnDefinitions[1].ActualWidth);
        Assert.Equal(new WclRect(110, 35, 120, 45), main.LayoutSlot);
        Assert.True(main.LayoutSlot.X + main.LayoutSlot.Width > 80);
        Assert.True(presenter.ClipToBounds);
    }

    [Fact]
    public void RuntimeGridMeasuresAutoRowStarColumnTextAtAvailableWidth()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <StackPanel Grid.Row="0" Orientation="Vertical" Spacing="8" Margin="16">
                        <TextBlock Text="Responsive layout" />
                        <TextBlock TextWrapping="Wrap"
                            Text="Resize the window to a narrow width. This paragraph should reflow inside the available Grid column instead of continuing beyond the right edge. The WCL layout tree is measured again when the host size changes." />
                    </StackPanel>
                    <Border Grid.Row="1" Margin="16" Padding="12">
                        <TextBlock TextWrapping="Wrap"
                            Text="The lower region occupies the remaining star-sized row. Its text also wraps to the current available width." />
                    </Border>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var header = Assert.IsType<WclStackPanel>(grid.VisualChildren[0]);
        var heading = Assert.IsAssignableFrom<WclTextBlock>(header.VisualChildren[0]);
        var paragraph = Assert.IsAssignableFrom<WclTextBlock>(header.VisualChildren[1]);
        var lowerRegion = Assert.IsAssignableFrom<WclBorder>(grid.VisualChildren[1]);

        presenter.Measure(new Size(640, 360));
        presenter.Arrange(new Rect(0, 0, 640, 360));
        var wideHeight = grid.RowDefinitions[0].ActualHeight;
        Assert.True(wideHeight > 0);
        Assert.True(heading.LayoutSlot.Height > 0);
        Assert.True(paragraph.LayoutSlot.Height > 0);
        var nativeHeading = Assert.IsType<TextBlock>(heading.GetType().GetProperty("NativeControl")!.GetValue(heading));
        var nativeParagraph = Assert.IsType<TextBlock>(paragraph.GetType().GetProperty("NativeControl")!.GetValue(paragraph));
        var nativeLowerRegion = Assert.IsType<Border>(lowerRegion.GetType().GetProperty("NativeControl")!.GetValue(lowerRegion));
        Assert.True(nativeHeading.Bounds.Height > 0);
        Assert.True(nativeParagraph.Bounds.Height > 0);
        // Compare runtime slots here: native Bounds belong to different presenters
        // unless explicitly transformed into a shared visual coordinate space.
        Assert.True(lowerRegion.LayoutSlot.Y >= header.LayoutSlot.Y + header.LayoutSlot.Height,
            $"Grid children overlap: header={header.LayoutSlot}, lower={lowerRegion.LayoutSlot}.");

        presenter.Measure(new Size(240, 360));
        presenter.Arrange(new Rect(0, 0, 240, 360));
        var narrowHeight = grid.RowDefinitions[0].ActualHeight;

        Assert.True(narrowHeight > wideHeight,
            $"Expected the Auto row to grow when text wraps: wide={wideHeight}, narrow={narrowHeight}.");
        Assert.True(paragraph.DesiredSize.Height > 0);
        Assert.True(lowerRegion.LayoutSlot.Y >= header.LayoutSlot.Y + header.LayoutSlot.Height,
            $"Grid children overlap after resize: header={header.LayoutSlot}, lower={lowerRegion.LayoutSlot}.");
        Assert.Equal(240, grid.LayoutSlot.Width);
    }

    [Fact]
    public void ResponsiveLayoutWindowArrangesNestedPresenterAndKeepsMarginSingleApplied()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Samples", "ResponsiveLayout.xaml");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.ParseFile(path));
        var layoutPasses = 0;
        window.LayoutUpdated += (_, _) => layoutPasses++;

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
            var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
            var stack = Assert.IsType<WclStackPanel>(grid.VisualChildren[0]);
            var nativeStack = Assert.IsType<WclAvaloniaPresenter>(presenter.Children[0]);
            var paragraph = Assert.IsAssignableFrom<WclTextBlock>(stack.VisualChildren[1]);
            var nativeParagraph = Assert.IsType<TextBlock>(nativeStack.Children[1]);
            var lowerRegion = Assert.IsType<Border>(presenter.Children[1]);
            var lowerRuntime = Assert.IsAssignableFrom<WclBorder>(grid.VisualChildren[1]);

            Assert.True(nativeStack.Bounds.Width > 0 && nativeStack.Bounds.Height > 0,
                $"Nested presenter was not arranged: {nativeStack.Bounds}.");
            Assert.Equal(window.ClientSize.Width, nativeStack.Bounds.Width);
            Assert.Equal(window.ClientSize.Height, nativeStack.Bounds.Height);
            Assert.True(nativeParagraph.Bounds.Width > 0 && nativeParagraph.Bounds.Height > 0);
            var paragraphOrigin = nativeParagraph.TranslatePoint(new Point(0, 0), presenter);
            Assert.NotNull(paragraphOrigin);
            Assert.True(lowerRegion.Bounds.Y >= paragraphOrigin!.Value.Y + nativeParagraph.Bounds.Height,
                $"Native controls overlap in presenter coordinates: paragraph={paragraphOrigin.Value}, height={nativeParagraph.Bounds.Height}, lower={lowerRegion.Bounds}.");
            Assert.Equal(default, lowerRegion.Margin);

            var wideParagraphHeight = nativeParagraph.Bounds.Height;
            var previousPasses = layoutPasses;
            window.Width = 240;
            window.Height = 360;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.True(layoutPasses > previousPasses,
                "Changing Window size should schedule another completed layout pass.");
            Assert.Equal(240, window.ClientSize.Width);
            Assert.True(nativeStack.Bounds.Width > 0 && nativeStack.Bounds.Height > 0,
                $"Nested presenter lost its bounds after resize: {nativeStack.Bounds}.");
            Assert.Equal(window.ClientSize.Width, nativeStack.Bounds.Width);
            Assert.Equal(window.ClientSize.Height, nativeStack.Bounds.Height);
            Assert.True(nativeParagraph.Bounds.Height > wideParagraphHeight,
                $"Expected wrapped paragraph height to grow after narrowing: wide={wideParagraphHeight}, narrow={nativeParagraph.Bounds.Height}.");
            Assert.True(paragraph.DesiredSize.Width <= 208,
                $"WCL paragraph should be measured at the narrow viewport width, got {paragraph.DesiredSize.Width}.");
            Assert.True(grid.RowDefinitions[1].ActualHeight > 0,
                "The lower Star row must retain a positive viewport allocation after the Auto row wraps.");
            var narrowParagraphOrigin = nativeParagraph.TranslatePoint(new Point(0, 0), presenter);
            Assert.NotNull(narrowParagraphOrigin);
            Assert.True(lowerRegion.Bounds.Y >= narrowParagraphOrigin!.Value.Y + nativeParagraph.Bounds.Height,
                $"Native controls overlap after resize in presenter coordinates: paragraph={narrowParagraphOrigin.Value}, height={nativeParagraph.Bounds.Height}, lower={lowerRegion.Bounds}.");
            Assert.Equal(default, lowerRegion.Margin);
            Assert.Equal(lowerRuntime.ArrangedRect.X, lowerRegion.Bounds.X);
            Assert.Equal(lowerRuntime.ArrangedRect.Y, lowerRegion.Bounds.Y);
            Assert.Equal(lowerRuntime.ArrangedRect.Width, lowerRegion.Bounds.Width);
            Assert.Equal(lowerRuntime.ArrangedRect.Height, lowerRegion.Bounds.Height);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void RuntimeLayoutInvalidationSchedulesAvaloniaMeasureAgain()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="100" />
                    </Grid.ColumnDefinitions>
                    <Button Content="Before" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var button = Assert.IsAssignableFrom<FrameworkElement>(grid.Children[0]);

        presenter.Measure(new Size(300, 120));
        presenter.Arrange(new Rect(0, 0, 300, 120));
        Assert.True(presenter.IsMeasureValid);
        Assert.True(presenter.IsArrangeValid);

        button.Margin = new WclThickness(8);

        Assert.False(button.IsMeasureValid);
        Assert.False(grid.IsMeasureValid);
        Assert.False(presenter.IsMeasureValid);
    }

    [Fact]
    public void RuntimeTextBlockAndFrameworkStateSynchronizeWithAvalonia()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid IsEnabled="False">
                    <TextBlock Text="Before" IsEnabled="False" Opacity="0.5" Visibility="Hidden" />
                    <Button Content="Run" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        Assert.False(presenter.RuntimeRoot.IsEnabled);
        Assert.False(presenter.IsEnabled);
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeText = Assert.IsType<TextBlock>(presenter.Children[0]);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[1]);
        var nativeButton = Assert.IsAssignableFrom<global::Avalonia.Controls.Button>(presenter.Children[1]);

        Assert.Equal("Before", nativeText.Text);
        Assert.False(nativeText.IsEnabled);
        Assert.Equal(0.5, nativeText.Opacity);
        Assert.False(nativeText.IsVisible);

        runtimeText.Text = "After";
        runtimeText.IsEnabled = true;
        runtimeButton.IsEnabled = false;
        runtimeButton.Opacity = 0.25;

        Assert.Equal("After", nativeText.Text);
        Assert.True(nativeText.IsEnabled);
        Assert.False(nativeButton.IsEnabled);
        Assert.Equal(0.25, nativeButton.Opacity);
    }

    [Fact]
    public void RuntimeBuilderBindsTextBlockToInheritedDataContextAndPropertyChanges()
    {
        const string xaml="""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><StackPanel><TextBlock Text="{Binding Title}" /></StackPanel></Window>""";
        var model=new BindingTestModel("Initial title");var window=new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml),model);
        var presenter=Assert.IsType<WclAvaloniaPresenter>(window.Content);var runtimeText=Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[0]);var nativeText=Assert.IsType<TextBlock>(presenter.Children[0]);
        Assert.Equal("Initial title",runtimeText.Text);Assert.Equal("Initial title",nativeText.Text);model.Title="Updated title";Assert.Equal("Updated title",nativeText.Text);
        presenter.RuntimeRoot.DataContext=new BindingTestModel("Replacement context");Assert.Equal("Replacement context",nativeText.Text);
    }
    [Fact]
    public void RuntimeBuilderTwoWayTextBindingWritesEmptyTextToNullableSourceAsNull()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBox Text="{Binding OptionalNumber, Mode=TwoWay}" />
                </StackPanel>
            </Window>
            """;
        var model = new NullableBindingModel { OptionalNumber = 42 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var textBox = Assert.IsType<Wcl.Controls.WclTextBox>(presenter.Children[0]);

        textBox.Text = string.Empty;
        Assert.Null(model.OptionalNumber);
    }

    [Fact]
    public void RuntimeBuilderOneTimeBindingCapturesInitialDataContextValue()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBlock Text="{Binding Title, Mode=OneTime}" />
                </StackPanel>
            </Window>
            """;
        var model = new BindingTestModel("Initial snapshot");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var target = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[0]);
        var native = Assert.IsType<TextBlock>(presenter.Children[0]);

        Assert.Equal("Initial snapshot", target.Text);
        Assert.Equal("Initial snapshot", native.Text);
        model.Title = "Changed source";
        Assert.Equal("Initial snapshot", target.Text);
        Assert.Equal("Initial snapshot", native.Text);

        presenter.RuntimeRoot.DataContext = new BindingTestModel("Replacement context");
        Assert.Equal("Initial snapshot", target.Text);
        Assert.Equal("Initial snapshot", native.Text);
    }

    [Fact]
    public void RuntimeBuilderOneTimeBindingInsideDataTemplateInitializesAfterParentingIncludingLateContent()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <Button>
                        <Button.ContentTemplate>
                        <DataTemplate>
                            <TextBlock Text="{Binding DisplayName, Mode=OneTime}" />
                        </DataTemplate>
                        </Button.ContentTemplate>
                    </Button>
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);

        button.Content = new CustomerModel("Initial data-template snapshot");
        var nativeText = Assert.IsType<TextBlock>(nativeButton.Content);
        Assert.Equal("Initial data-template snapshot", nativeText.Text);

        ((CustomerModel)button.Content!).DisplayName = "Changed after template creation";
        Assert.Equal("Initial data-template snapshot", nativeText.Text);

        button.Content = new CustomerModel("Late data-template snapshot");
        var lateNativeText = Assert.IsType<TextBlock>(nativeButton.Content);
        Assert.Equal("Late data-template snapshot", lateNativeText.Text);
        ((CustomerModel)button.Content!).DisplayName = "Changed after late template creation";
        Assert.Equal("Late data-template snapshot", lateNativeText.Text);
    }

    [Fact]
    public void RuntimeBuilderOneTimeBindingHonorsFallbackAndTargetNullValues()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBlock Text="{Binding Missing, Mode=OneTime, FallbackValue=Fallback snapshot}" />
                    <TextBlock Text="{Binding NullTitle, Mode=OneTime, TargetNullValue=Null snapshot}" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), new NullBindingModel());
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var first = Assert.IsType<TextBlock>(presenter.Children[0]);
        var second = Assert.IsType<TextBlock>(presenter.Children[1]);

        Assert.Equal("Fallback snapshot", first.Text);
        Assert.Equal("Null snapshot", second.Text);
    }

    [Fact]
    public void RuntimeBuilderOneTimeElementNameBindingResolvesForwardReferenceOnce()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <StackPanel>
                    <TextBlock Text="{Binding Text, Mode=OneTime, ElementName=Source}" />
                    <TextBlock x:Name="Source" Text="Forward source" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var target = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[0]);
        var source = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[1]);

        Assert.Equal("Forward source", target.Text);
        source.Text = "Changed source";
        Assert.Equal("Forward source", target.Text);
    }

    [Fact]
    public void RuntimeBuilderOneTimeRelativeSourceWaitsForVisualTreeAndDoesNotTrackChanges()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid Opacity="0.25">
                    <StackPanel>
                        <TextBlock Text="{Binding Opacity, Mode=OneTime, RelativeSource={RelativeSource FindAncestor, AncestorType=Grid}}" />
                    </StackPanel>
                </Grid>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var gridPresenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(gridPresenter.RuntimeRoot);
        var stackPresenter = Assert.IsType<WclAvaloniaPresenter>(gridPresenter.Children[0]);
        var target = Assert.IsAssignableFrom<WclTextBlock>(stackPresenter.RuntimeRoot.VisualChildren[0]);

        Assert.Equal("0.25", target.Text);
        grid.Opacity = 0.75;
        Assert.Equal("0.25", target.Text);
    }

    [Fact]
    public void RuntimeBuilderTracksNestedBindingPropertiesAndIntermediateReplacement()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Customer.DisplayName}" /></Window>""";
        var model = new NestedBindingModel(new CustomerModel("First"));
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeText = Assert.IsType<TextBlock>(window.Content);
        Assert.Equal("First", nativeText.Text);

        var originalCustomer = model.Customer!;
        originalCustomer.DisplayName = "Updated";
        Assert.Equal("Updated", nativeText.Text);

        model.Customer = new CustomerModel("Replacement");
        Assert.Equal("Replacement", nativeText.Text);
        originalCustomer.DisplayName = "Detached old object";
        Assert.Equal("Replacement", nativeText.Text);
        model.Customer!.DisplayName = "After replacement";
        Assert.Equal("After replacement", nativeText.Text);
    }

    [Fact]
    public void RuntimeBindingHandlesNullIntermediateObjectsAndReattachment()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Customer.DisplayName}" /></Window>""";
        var model = new NestedBindingModel(null);
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeText = Assert.IsType<TextBlock>(window.Content);
        Assert.Equal(string.Empty, nativeText.Text);
        model.Customer = new CustomerModel("Attached later");
        Assert.Equal("Attached later", nativeText.Text);
    }

    private sealed class NestedBindingModel(CustomerModel? customer) : System.ComponentModel.INotifyPropertyChanged
    {
        private CustomerModel? _customer = customer;
        public CustomerModel? Customer
        {
            get => _customer;
            set { if (ReferenceEquals(_customer, value)) return; _customer = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Customer))); }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class CustomerModel(string displayName) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _displayName = displayName;
        public string DisplayName
        {
            get => _displayName;
            set { if (_displayName == value) return; _displayName = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(DisplayName))); }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    [Fact]
    public void RuntimeBuilderResolvesElementNameAndTracksNamedElementChanges()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <StackPanel>
                    <TextBlock Text="{Binding Text, ElementName=Source}" />
                    <TextBlock x:Name="Source" Text="Initial" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var target = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[0]);
        var source = Assert.IsAssignableFrom<WclTextBlock>(presenter.RuntimeRoot.VisualChildren[1]);
        Assert.Equal("Initial", target.Text);
        source.Text = "Changed source";
        Assert.Equal("Changed source", target.Text);
    }

    [Fact]
    public void RuntimeBuilderRejectsElementNameReferenceToWindowRoot()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Name="Root">
                <TextBlock Text="{Binding Name, ElementName=Root}" />
            </Window>
            """;
        var document = WclXamlParser.Parse(xaml);
        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(document));
        Assert.Contains("Window root 'Root'", exception.Message);
    }

    [Fact]
    public void RuntimeBuilderResolvesRelativeSourceAncestorAndTracksItsChanges()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid Opacity="0.25">
                    <StackPanel>
                        <TextBlock Text="{Binding Opacity, RelativeSource={RelativeSource FindAncestor, AncestorType=Grid}}" />
                    </StackPanel>
                </Grid>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var gridPresenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(gridPresenter.RuntimeRoot);
        var stackPresenter = Assert.IsType<WclAvaloniaPresenter>(gridPresenter.Children[0]);
        var target = Assert.IsAssignableFrom<WclTextBlock>(stackPresenter.RuntimeRoot.VisualChildren[0]);
        Assert.Equal("0.25", target.Text);
        grid.Opacity = 0.75;
        Assert.Equal("0.75", target.Text);
    }

    [Fact]
    public void RuntimeBuilderBindsButtonContentAndTracksSourceChanges()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Button Content="{Binding Title}" /></Window>""";
        var model = new BindingTestModel("Initial button content");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(window.Content);
        Assert.Equal("Initial button content", Assert.IsType<TextBlock>(nativeButton.Content).Text);

        model.Title = "Updated button content";
        Assert.Equal("Updated button content", Assert.IsType<TextBlock>(nativeButton.Content).Text);

    }

    [Fact]
    public void RuntimeBuilderBindsBorderContentAndTracksSourceChanges()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Border Content="{Binding Title}" /></Window>""";
        var model = new BindingTestModel("Initial border content");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeBorder = Assert.IsType<Border>(window.Content);
        Assert.Equal("Initial border content", Assert.IsType<TextBlock>(nativeBorder.Child).Text);
        model.Title = "Updated border content";
        Assert.Equal("Updated border content", Assert.IsType<TextBlock>(nativeBorder.Child).Text);
    }

    [Fact]
    public void RuntimeBuilderBindsContentPresenterContent()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><ContentPresenter Content="{Binding Title}" /></Window>""";
        var model = new BindingTestModel("Initial presenter content");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeHost = Assert.IsType<Border>(window.Content);
        Assert.Equal("Initial presenter content", Assert.IsType<TextBlock>(nativeHost.Child).Text);
        model.Title = "Updated presenter content";
        Assert.Equal("Updated presenter content", Assert.IsType<TextBlock>(nativeHost.Child).Text);
    }

    [Fact]
    public void RuntimeBuilderBindsFrameworkPropertiesAndTracksSourceChanges()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Button IsEnabled="{Binding Enabled}" Opacity="{Binding Fade}" Width="{Binding ButtonWidth}" /></Window>""";
        var model = new FrameworkBindingModel { Enabled = false, Fade = 0.4, ButtonWidth = 180 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var button = Assert.IsType<Wcl.Controls.WclButton>(window.Content);
        Assert.False(button.IsEnabled);
        Assert.Equal(0.4, button.Opacity);
        Assert.Equal(180, button.Width);

        model.Enabled = true;
        model.Fade = 0.8;
        model.ButtonWidth = 240;
        Assert.True(button.IsEnabled);
        Assert.Equal(0.8, button.Opacity);
        Assert.Equal(240, button.Width);
    }

    [Fact]
    public void RuntimeBuilderMaterializesFrameworkBindingsForPanelsAndBorder()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><StackPanel Width="{Binding PanelWidth}"><Border Width="{Binding BorderWidth}" /></StackPanel></Window>""";
        var model = new PanelBorderBindingModel { PanelWidth = 320, BorderWidth = 140 };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        Assert.Equal(320, presenter.RuntimeRoot.Width);
        var border = Assert.IsAssignableFrom<Wcl.Runtime.WclBorder>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        Assert.Equal(140, border.Width);

        model.PanelWidth = 400;
        model.BorderWidth = 200;
        Assert.Equal(400, presenter.RuntimeRoot.Width);
        Assert.Equal(200, border.Width);
    }

    [Fact]
    public void RuntimeBuilderMirrorsBoundRootAlignmentToNativeControl()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Border HorizontalAlignment="{Binding Horizontal}" /></Window>""";
        var model = new RootAlignmentBindingModel { Horizontal = WclHorizontalAlignment.Left };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeBorder = Assert.IsType<Border>(window.Content);
        Assert.Equal(global::Avalonia.Layout.HorizontalAlignment.Left, nativeBorder.HorizontalAlignment);

        model.Horizontal = WclHorizontalAlignment.Right;
        Assert.Equal(global::Avalonia.Layout.HorizontalAlignment.Right, nativeBorder.HorizontalAlignment);
    }

    [Fact]
    public void RuntimeBuilderBindsTextBoxTextToDataContext()
    {
        const string xaml="""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBox Text="{Binding Name}" /></Window>""";
        var model=new BindingTestModel("Ignored"){Name="Bound name"};var window=new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml),model);
        Assert.Equal("Bound name",Assert.IsType<Wcl.Controls.WclTextBox>(window.Content).Text);
    }
    [Fact]
    public void RuntimeBuilderSynchronizesTwoWayTextBoxBindingInBothDirections()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBox Text="{Binding Name, Mode=TwoWay}" /></Window>""";
        var model = new TwoWayBindingModel("Initial");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var nativeTextBox = Assert.IsType<Wcl.Controls.WclTextBox>(window.Content);
        Assert.Equal("Initial", nativeTextBox.Text);

        nativeTextBox.Text = "Edited in view";
        Assert.Equal("Edited in view", model.Name);

        model.Name = "Updated in model";
        Assert.Equal("Updated in model", nativeTextBox.Text);
    }

    [Fact]
    public void RuntimeBuilderRejectsTwoWayBindingOnUnsupportedTargets()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Name, Mode=TwoWay}" /></Window>""";
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), new TwoWayBindingModel("Initial")));
        Assert.Contains("Text", exception.Message);
        Assert.Contains("TextBlock", exception.Message);
    }

    [Fact]
    public void RuntimeBuilderIgnoresInvalidIntermediateTwoWayScalarEdits()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBox Text="{Binding Count, Mode=TwoWay}" /></Window>""";
        var model = new NumericTwoWayBindingModel(12);
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var textBox = Assert.IsType<Wcl.Controls.WclTextBox>(window.Content);

        textBox.Text = "";
        Assert.Equal(12, model.Count);
        textBox.Text = "not a number";
        Assert.Equal(12, model.Count);
        textBox.Text = "42";
        Assert.Equal(42, model.Count);
    }

    [Fact]
    public void RuntimeBuilderRejectsTwoWayBindingToReadOnlySourceProperty()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBox Text="{Binding Name, Mode=TwoWay}" /></Window>""";
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), new ReadOnlyTwoWayBindingModel()));
        Assert.Contains("public writable property", exception.Message);
    }

    private sealed class NumericTwoWayBindingModel(int count) : System.ComponentModel.INotifyPropertyChanged
    {
        private int _count = count;
        public int Count
        {
            get => _count;
            set
            {
                if (_count == value) return;
                _count = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Count)));
            }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class ReadOnlyTwoWayBindingModel
    {
        public string Name => "Read only";
    }

    private sealed class TwoWayBindingModel(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _name = name;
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
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class PanelBorderBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private double _panelWidth;
        private double _borderWidth;
        public double PanelWidth { get => _panelWidth; set { if (_panelWidth == value) return; _panelWidth = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(PanelWidth))); } }
        public double BorderWidth { get => _borderWidth; set { if (_borderWidth == value) return; _borderWidth = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(BorderWidth))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class RootAlignmentBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private WclHorizontalAlignment _horizontal;
        public WclHorizontalAlignment Horizontal { get => _horizontal; set { if (_horizontal == value) return; _horizontal = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Horizontal))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class FrameworkBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _enabled;
        private double _fade;
        private double _buttonWidth;
        public bool Enabled { get => _enabled; set { if (_enabled == value) return; _enabled = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Enabled))); } }
        public double Fade { get => _fade; set { if (_fade == value) return; _fade = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Fade))); } }
        public double ButtonWidth { get => _buttonWidth; set { if (_buttonWidth == value) return; _buttonWidth = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(ButtonWidth))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    [Fact]
    public void RuntimeBuilderTracksControlBehaviorBindingsForWrappingAndThreeState()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBlock TextWrapping="{Binding Wrapping}" />
                    <TextBox TextWrapping="{Binding Wrapping}" AcceptsReturn="{Binding AcceptsReturn}" />
                    <CheckBox IsThreeState="{Binding ThreeState}" />
                    <Button Padding="{Binding ButtonPadding}" />
                    <ScrollViewer VerticalScrollBarVisibility="{Binding ScrollBars}" />
                </StackPanel>
            </Window>
            """;
        var model = new ControlBehaviorBindingModel
        {
            Wrapping = WclTextWrapping.NoWrap,
            AcceptsReturn = false,
            ThreeState = false,
            ButtonPadding = new WclThickness(2),
            ScrollBars = WclScrollBarVisibility.Auto
        };

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var root = Assert.IsAssignableFrom<WclStackPanel>(presenter.RuntimeRoot);
        var textBlock = Assert.IsAssignableFrom<WclTextBlock>(root.VisualChildren[0]);
        var textBox = Assert.IsAssignableFrom<Wcl.Runtime.WclTextBox>(root.VisualChildren[1]);
        var checkBox = Assert.IsAssignableFrom<Wcl.Runtime.WclCheckBox>(root.VisualChildren[2]);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(root.VisualChildren[3]);
        var scrollViewer = Assert.IsAssignableFrom<Wcl.Runtime.WclScrollViewer>(root.VisualChildren[4]);
        var nativeText = Assert.IsType<TextBlock>(textBlock.GetType().GetProperty("NativeControl")!.GetValue(textBlock));
        var nativeTextBox = Assert.IsType<Wcl.Controls.WclTextBox>(textBox.GetType().GetProperty("NativeControl")!.GetValue(textBox));
        var nativeCheckBox = Assert.IsType<Wcl.Controls.WclCheckBox>(checkBox.GetType().GetProperty("NativeControl")!.GetValue(checkBox));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(button.GetType().GetProperty("NativeControl")!.GetValue(button));
        var nativeScrollViewer = Assert.IsType<Wcl.Controls.WclScrollViewer>(scrollViewer.GetType().GetProperty("NativeControl")!.GetValue(scrollViewer));

        Assert.Equal(WclTextWrapping.NoWrap, textBlock.TextWrapping);
        Assert.Equal(global::Avalonia.Media.TextWrapping.NoWrap, nativeText.TextWrapping);
        Assert.False(textBox.AcceptsReturn);
        Assert.False(nativeTextBox.AcceptsReturn);
        Assert.False(checkBox.IsThreeState);
        Assert.False(nativeCheckBox.IsThreeState);
        Assert.Equal(new WclThickness(2), button.Padding);
        Assert.Equal(new global::Avalonia.Thickness(2), nativeButton.Padding);
        Assert.Equal(WclScrollBarVisibility.Auto, scrollViewer.VerticalScrollBarVisibility);
        Assert.Equal(global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, nativeScrollViewer.VerticalScrollBarVisibility);

        model.Wrapping = WclTextWrapping.Wrap;
        model.AcceptsReturn = true;
        model.ThreeState = true;
        model.ButtonPadding = new WclThickness(12, 6);
        model.ScrollBars = WclScrollBarVisibility.Hidden;

        Assert.Equal(WclTextWrapping.Wrap, textBlock.TextWrapping);
        Assert.Equal(global::Avalonia.Media.TextWrapping.Wrap, nativeText.TextWrapping);
        Assert.Equal(WclTextWrapping.Wrap, textBox.TextWrapping);
        Assert.Equal(global::Avalonia.Media.TextWrapping.Wrap, nativeTextBox.TextWrapping);
        Assert.True(textBox.AcceptsReturn);
        Assert.True(nativeTextBox.AcceptsReturn);
        Assert.True(checkBox.IsThreeState);
        Assert.True(nativeCheckBox.IsThreeState);
        Assert.Equal(new WclThickness(12, 6), button.Padding);
        Assert.Equal(new global::Avalonia.Thickness(12, 6), nativeButton.Padding);
        Assert.Equal(WclScrollBarVisibility.Hidden, scrollViewer.VerticalScrollBarVisibility);
        Assert.Equal(global::Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, nativeScrollViewer.VerticalScrollBarVisibility);
    }

    private sealed class ControlBehaviorBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private WclTextWrapping _wrapping;
        private bool _acceptsReturn;
        private bool _threeState;
        private WclThickness _buttonPadding;
        private WclScrollBarVisibility _scrollBars;
        public WclThickness ButtonPadding { get => _buttonPadding; set { if (_buttonPadding == value) return; _buttonPadding = value; Changed(); } }
        public WclScrollBarVisibility ScrollBars { get => _scrollBars; set { if (_scrollBars == value) return; _scrollBars = value; Changed(); } }
        public WclTextWrapping Wrapping { get => _wrapping; set { if (_wrapping == value) return; _wrapping = value; Changed(); } }
        public bool AcceptsReturn { get => _acceptsReturn; set { if (_acceptsReturn == value) return; _acceptsReturn = value; Changed(); } }
        public bool ThreeState { get => _threeState; set { if (_threeState == value) return; _threeState = value; Changed(); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        private void Changed([System.Runtime.CompilerServices.CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }

    private sealed class NullableBindingModel : System.ComponentModel.INotifyPropertyChanged
    {
        private int? _optionalNumber;
        public int? OptionalNumber
        {
            get => _optionalNumber;
            set
            {
                if (_optionalNumber == value) return;
                _optionalNumber = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(OptionalNumber)));
            }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class NullBindingModel
    {
        public string? NullTitle => null;
    }

    private sealed class BindingTestModel(string title):System.ComponentModel.INotifyPropertyChanged
    {
        private string _title=title;
        public string Title{get=>_title;set{if(_title==value)return;_title=value;PropertyChanged?.Invoke(this,new System.ComponentModel.PropertyChangedEventArgs(nameof(Title)));}}
        public string Name{get;set;}=title;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }
    [Fact]
    public void RuntimeButtonAppliesControlTemplateAndTemplateBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Original">
                        <Button.Template>
                            <ControlTemplate>
                                <Border Padding="2" Background="#FF336699">
                                    <ContentPresenter Content="{TemplateBinding Content}" />
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var firstBorder = Assert.IsType<Border>(nativeButton.Content);
        var firstContentHost = Assert.IsType<Border>(firstBorder.Child);
        Assert.Equal("Original", Assert.IsType<TextBlock>(firstContentHost.Child).Text);

        button.Content = "Updated";
        var updatedBorder = Assert.IsType<Border>(nativeButton.Content);
        Assert.Same(firstBorder, updatedBorder);
        var updatedContentHost = Assert.IsType<Border>(updatedBorder.Child);
        Assert.Equal("Updated", Assert.IsType<TextBlock>(updatedContentHost.Child).Text);

        button.Template = new WclControlTemplate(parent => new WclTextBlock { Text = $"Replacement: {parent.Content}" });
        Assert.Equal("Replacement: Updated", Assert.IsType<TextBlock>(nativeButton.Content).Text);
        button.Content = "After replacement";
        Assert.Equal("Updated", Assert.IsType<TextBlock>(updatedContentHost.Child).Text);
        Assert.Equal("Replacement: Updated", Assert.IsType<TextBlock>(nativeButton.Content).Text);
    }

    [Fact]
    public void RuntimeCheckBoxAppliesControlTemplateAndTemplateBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <CheckBox Content="Accept" IsChecked="True">
                        <CheckBox.Template>
                            <ControlTemplate>
                                <Border Padding="{TemplateBinding Padding}">
                                    <ContentPresenter Content="{TemplateBinding Content}" />
                                </Border>
                            </ControlTemplate>
                        </CheckBox.Template>
                    </CheckBox>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var checkBox = Assert.IsAssignableFrom<Wcl.Runtime.WclCheckBox>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeCheckBox = Assert.IsType<Wcl.Controls.WclCheckBox>(presenter.Children[0]);
        var templateRoot = Assert.IsType<Border>(nativeCheckBox.Content);
        var contentHost = Assert.IsType<Border>(templateRoot.Child);

        Assert.True(checkBox.IsChecked);
        Assert.Equal("Accept", Assert.IsType<TextBlock>(contentHost.Child).Text);
        checkBox.Content = "Updated";
        Assert.Same(templateRoot, nativeCheckBox.Content);
        Assert.Equal("Updated", Assert.IsType<TextBlock>(contentHost.Child).Text);
    }

    [Fact]
    public void RuntimeCheckBoxAutomaticallyUpdatesCheckStatesForAllThreeValues()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <CheckBox IsThreeState="True">
                        <CheckBox.Template>
                            <ControlTemplate>
                                <Border>
                                    <VisualStateManager.VisualStateGroups>
                                        <VisualStateGroup x:Name="CheckStates">
                                            <VisualState x:Name="Unchecked" />
                                            <VisualState x:Name="Checked" />
                                            <VisualState x:Name="Indeterminate" />
                                        </VisualStateGroup>
                                        <VisualStateGroup x:Name="CommonStates">
                                            <VisualState x:Name="Normal" />
                                            <VisualState x:Name="PointerOver" />
                                            <VisualState x:Name="Pressed" />
                                            <VisualState x:Name="Disabled" />
                                        </VisualStateGroup>
                                        <VisualStateGroup x:Name="FocusStates">
                                            <VisualState x:Name="Unfocused" />
                                            <VisualState x:Name="Focused" />
                                        </VisualStateGroup>
                                    </VisualStateManager.VisualStateGroups>
                                </Border>
                            </ControlTemplate>
                        </CheckBox.Template>
                    </CheckBox>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var checkBox = Assert.IsAssignableFrom<Wcl.Runtime.WclCheckBox>(presenter.RuntimeRoot.VisualChildren[0]);
        var groups = WclVisualStateManager.GetVisualStateGroups(Assert.IsAssignableFrom<Wcl.Runtime.UIElement>(checkBox.PresentedContent));
        var checkStates = Assert.Single(groups.Groups, group => group.Name == "CheckStates");
        var commonStates = Assert.Single(groups.Groups, group => group.Name == "CommonStates");

        Assert.Equal("Normal", commonStates.CurrentState?.Name);
        Assert.Equal("Unchecked", checkStates.CurrentState?.Name);
        checkBox.IsChecked = true;
        Assert.Equal("Checked", checkStates.CurrentState?.Name);
        checkBox.IsChecked = null;
        Assert.Equal("Indeterminate", checkStates.CurrentState?.Name);
        checkBox.IsChecked = false;
        Assert.Equal("Unchecked", checkStates.CurrentState?.Name);
        checkBox.IsEnabled = false;
        Assert.Equal("Disabled", commonStates.CurrentState?.Name);
        checkBox.IsEnabled = true;
        Assert.Equal("Normal", commonStates.CurrentState?.Name);
    }

    [Fact]
    public void RuntimeCheckBoxRejectsVisualChildAlongsideControlTemplate()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <CheckBox>
                        <CheckBox.Template>
                            <ControlTemplate><Border /></ControlTemplate>
                        </CheckBox.Template>
                        <TextBlock Text="Child" />
                    </CheckBox>
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("cannot combine a visual child", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RuntimeButtonTemplateBindsCommonPropertiesAndUpdatesWithoutRebuilding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Initial" Padding="4" IsEnabled="False" Opacity="0.5">
                        <Button.Template>
                            <ControlTemplate>
                                <Border Padding="{TemplateBinding Padding}"
                                        IsEnabled="{TemplateBinding IsEnabled}"
                                        Opacity="{TemplateBinding Opacity}">
                                    <ContentPresenter Content="{TemplateBinding Content}" />
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var button = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var border = Assert.IsAssignableFrom<WclBorder>(runtimeButton.PresentedContent);
        var nativeBorder = Assert.IsType<Border>(button.Content);

        Assert.Equal(new WclThickness(4), border.Padding);
        Assert.False(border.IsEnabled);
        Assert.Equal(0.5, border.Opacity);
        Assert.Equal(new Thickness(4), nativeBorder.Padding);
        Assert.False(nativeBorder.IsEnabled);
        Assert.Equal(0.5, nativeBorder.Opacity);

        runtimeButton.Padding = new WclThickness(9);
        runtimeButton.IsEnabled = true;
        runtimeButton.Opacity = 0.8;

        Assert.Same(border, runtimeButton.PresentedContent);
        Assert.Equal(new WclThickness(9), border.Padding);
        Assert.True(border.IsEnabled);
        Assert.Equal(0.8, border.Opacity);
        Assert.Equal(new Thickness(9), nativeBorder.Padding);
        Assert.True(nativeBorder.IsEnabled);
        Assert.Equal(0.8, nativeBorder.Opacity);
    }

    [Fact]
    public void RuntimeButtonTemplateBindsFocusAndAutomationProperties()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Action" Focusable="False" TabIndex="7"
                            AutomationProperties.Name="Primary action" AutomationProperties.HelpText="Runs the primary action"
                            AutomationProperties.AutomationId="primary-action">
                        <Button.Template>
                            <ControlTemplate>
                                <Border Focusable="{TemplateBinding Focusable}"
                                        TabIndex="{TemplateBinding TabIndex}"
                                        AutomationProperties.Name="{TemplateBinding AutomationProperties.Name}"
                                        AutomationProperties.HelpText="{TemplateBinding AutomationProperties.HelpText}"
                                        AutomationProperties.AutomationId="{TemplateBinding AutomationProperties.AutomationId}" />
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var border = Assert.IsAssignableFrom<WclBorder>(runtimeButton.PresentedContent);
        var nativeBorder = Assert.IsType<Border>(Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]).Content);

        Assert.False(border.Focusable);
        Assert.Equal(7, border.TabIndex);
        Assert.Equal("Primary action", border.AutomationName);
        Assert.Equal("Runs the primary action", border.AutomationHelpText);
        Assert.Equal("primary-action", border.AutomationId);
        Assert.False(nativeBorder.Focusable);
        Assert.Equal(7, nativeBorder.TabIndex);
        Assert.Equal("Primary action", AutomationProperties.GetName(nativeBorder));
        Assert.Equal("Runs the primary action", AutomationProperties.GetHelpText(nativeBorder));
        Assert.Equal("primary-action", AutomationProperties.GetAutomationId(nativeBorder));

        runtimeButton.Focusable = true;
        runtimeButton.TabIndex = 11;
        runtimeButton.AutomationName = "Updated action";
        runtimeButton.AutomationHelpText = "Updated help";
        runtimeButton.AutomationId = "updated-action";

        Assert.True(border.Focusable);
        Assert.Equal(11, border.TabIndex);
        Assert.Equal("Updated action", border.AutomationName);
        Assert.Equal("Updated help", border.AutomationHelpText);
        Assert.Equal("updated-action", border.AutomationId);
        Assert.True(nativeBorder.Focusable);
        Assert.Equal(11, nativeBorder.TabIndex);
        Assert.Equal("Updated action", AutomationProperties.GetName(nativeBorder));
        Assert.Equal("Updated help", AutomationProperties.GetHelpText(nativeBorder));
        Assert.Equal("updated-action", AutomationProperties.GetAutomationId(nativeBorder));
    }

    [Fact]
    public void ControlTemplateCreatesAnIsolatedNamescopePerInstance()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <TextBlock x:Name="Outside" Text="Outside" />
                    <Button x:Name="FirstButton" Content="First">
                        <Button.Template>
                            <ControlTemplate>
                                <Border x:Name="TemplateRoot">
                                    <Grid x:Name="TemplateLayout">
                                        <ContentPresenter x:Name="ContentSlot" Content="{TemplateBinding Content}" />
                                    </Grid>
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                    <Button x:Name="SecondButton" Content="Second">
                        <Button.Template>
                            <ControlTemplate>
                                <Border x:Name="TemplateRoot">
                                    <Grid x:Name="TemplateLayout">
                                        <ContentPresenter x:Name="ContentSlot" Content="{TemplateBinding Content}" />
                                    </Grid>
                                </Border>
                            </ControlTemplate>
                        </Button.Template>
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var first = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[1]);
        var second = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[2]);

        var firstRoot = Assert.IsAssignableFrom<WclBorder>(first.FindTemplateName("TemplateRoot"));
        var firstLayout = Assert.IsType<WclGrid>(first.FindTemplateName("TemplateLayout"));
        var firstContent = Assert.IsAssignableFrom<WclContentPresenter>(first.FindTemplateName("ContentSlot"));
        var secondRoot = Assert.IsAssignableFrom<WclBorder>(second.FindTemplateName("TemplateRoot"));

        Assert.Same(firstRoot, first.PresentedContent);
        Assert.Same(first, firstRoot.Parent);
        Assert.Same(firstLayout, firstContent.Parent);
        Assert.NotSame(firstRoot, secondRoot);
        Assert.Null(first.FindTemplateName("Outside"));
        Assert.Null(first.FindTemplateName("MissingPart"));
        Assert.Equal("FirstButton", first.Name);
        Assert.Equal("SecondButton", second.Name);

        first.Template = new WclControlTemplate(_ => new WclTextBlock { Name = "ReplacementPart", Text = "Replacement" });
        Assert.Null(first.FindTemplateName("TemplateRoot"));
        Assert.NotNull(first.FindTemplateName("ReplacementPart"));
        Assert.Null(first.FindTemplateName("ContentSlot"));
        Assert.NotSame(first.TemplateNameScope, second.TemplateNameScope);
    }

    [Fact]
    public void ControlTemplateRejectsDuplicateNamesWithinOneTemplateScope()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Button>
                    <Button.Template>
                        <ControlTemplate>
                            <Grid>
                                <TextBlock x:Name="Repeated" Text="A" />
                                <TextBlock x:Name="Repeated" Text="B" />
                            </Grid>
                        </ControlTemplate>
                    </Button.Template>
                </Button>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("duplicate name 'Repeated'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ControlTemplateInvokesApplyHookAfterNamescopeIsReadyAndOnReplacementOrClear()
    {
        var button = new TemplateAwareButton();
        var firstPart = new WclTextBlock { Name = "PART_ContentPresenter", Text = "First" };

        button.Template = new WclControlTemplate(_ => firstPart);

        Assert.Equal(1, button.ApplyCount);
        Assert.Same(firstPart, button.AppliedPart);
        Assert.Same(firstPart, button.GetTemplatePartForTest("PART_ContentPresenter"));

        button.Content = "Updated content";
        Assert.Equal(1, button.ApplyCount);

        var secondPart = new WclBorder { Name = "PART_ContentPresenter" };
        button.Template = new WclControlTemplate(_ => secondPart);

        Assert.Equal(2, button.ApplyCount);
        Assert.Same(secondPart, button.AppliedPart);
        Assert.Null(button.FindTemplateName("OldPart"));

        button.Template = null;

        Assert.Equal(3, button.ApplyCount);
        Assert.Null(button.AppliedPart);
        Assert.Null(button.FindTemplateName("PART_ContentPresenter"));
    }

    [Fact]
    public void DirectBuilderRejectsTemplateBindingWithoutRuntimeTemplateContext()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ContentPresenter Content="{TemplateBinding Content}" />
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("TemplateBinding is available only", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeButtonMaterializesContentTemplateAndBindsItsContent()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Hello"><Button.ContentTemplate><DataTemplate><TextBlock Text="{Binding Length}" /></DataTemplate></Button.ContentTemplate></Button>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(window.Content);
        Assert.Equal("5", Assert.IsType<TextBlock>(nativeButton.Content).Text);
    }

    [Fact]
    public void RuntimeContentPresenterMaterializesTemplateWithDataContextAndParentResources()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources><SolidColorBrush x:Key="AccentBrush" Color="#FF336699" /></Window.Resources>
                <Grid><ContentPresenter Content="placeholder"><ContentPresenter.ContentTemplate><DataTemplate><TextBlock Text="{Binding Title}" Foreground="{StaticResource AccentBrush}" /></DataTemplate></ContentPresenter.ContentTemplate></ContentPresenter></Grid>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var contentPresenter = Assert.IsAssignableFrom<WclContentPresenter>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeHost = Assert.IsType<Border>(Assert.Single(presenter.Children));
        var first = new TemplateItem("First"); contentPresenter.Content = first;
        var firstRuntime = Assert.IsAssignableFrom<WclTextBlock>(contentPresenter.PresentedContent);
        var firstNative = Assert.IsType<TextBlock>(nativeHost.Child);
        Assert.Equal("First", firstNative.Text);
        Assert.Equal(Color.Parse("#FF336699"), Assert.IsAssignableFrom<ISolidColorBrush>(firstNative.Foreground).Color);
        var second = new TemplateItem("Second"); contentPresenter.Content = second;
        var secondNative = Assert.IsType<TextBlock>(nativeHost.Child);
        Assert.Equal("Second", secondNative.Text);
        first.Title = "Detached update";
        Assert.Equal("First", firstRuntime.Text);
        Assert.Equal("Second", secondNative.Text);
    }

    private sealed class TemplateItem(string title) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _title = title;
        public string Title { get => _title; set { if (_title == value) return; _title = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Title))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    [Fact]
    public void RuntimeButtonAndTextBoxSynchronizeWithAvaloniaAndRouteClick()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Content="Initial" Padding="3" />
                    <TextBox Text="Before" Padding="2" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeButton = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var runtimeTextBox = Assert.IsAssignableFrom<Wcl.Runtime.WclTextBox>(presenter.RuntimeRoot.VisualChildren[1]);
        var nativeButton = Assert.IsAssignableFrom<global::Avalonia.Controls.Button>(presenter.Children[0]);
        var nativeTextBox = Assert.IsType<Wcl.Controls.WclTextBox>(presenter.Children[1]);

        runtimeButton.Content = "Updated";
        runtimeButton.Padding = new WclThickness(7);
        Assert.Equal("Updated", Assert.IsType<TextBlock>(nativeButton.Content).Text);
        Assert.Equal(new Thickness(7), nativeButton.Padding);

        runtimeTextBox.Text = "Runtime update";
        Assert.Equal("Runtime update", nativeTextBox.Text);
        nativeTextBox.Text = "Platform update";
        Assert.Equal("Platform update", runtimeTextBox.Text);

        WclRoutedEventArgs? routedArgs = null;
        presenter.RuntimeRoot.AddHandler(Wcl.Runtime.WclButton.ClickEvent, (_, args) => routedArgs = args);
        nativeButton.RaiseEvent(new RoutedEventArgs(global::Avalonia.Controls.Button.ClickEvent));
        Assert.NotNull(routedArgs);
        Assert.Same(runtimeButton, routedArgs!.OriginalSource);
    }

    [Fact]
    public void RuntimeBuilderAppliesGridAttachedPropertiesToBorderChildren()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <Border Grid.Row="1" Grid.Column="0" Grid.RowSpan="1" Padding="8">
                        <TextBlock Text="Placed border" />
                    </Border>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        var border = Assert.IsAssignableFrom<WclBorder>(Assert.Single(grid.VisualChildren));

        Assert.Equal(1, border.GetValue(WclGridProperties.RowProperty));
        Assert.Equal(0, border.GetValue(WclGridProperties.ColumnProperty));
        Assert.Equal(1, border.GetValue(WclGridProperties.RowSpanProperty));
    }

    [Fact]
    public void RuntimeBuilderKeepsNestedGridInsideBorderOnWclLayoutPath()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Border Padding="4">
                    <Grid>
                        <Grid.RowDefinitions>
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="*" />
                        </Grid.RowDefinitions>
                        <TextBlock Text="Nested" Grid.Row="0" />
                        <Button Content="Body" Grid.Row="1" />
                    </Grid>
                </Border>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var nativeBorder = Assert.IsType<Border>(window.Content);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(nativeBorder.Child);
        var grid = Assert.IsType<WclGrid>(presenter.RuntimeRoot);
        Assert.Equal(2, grid.RowDefinitions.Count);
        Assert.IsAssignableFrom<WclBorder>(grid.Parent);
        Assert.IsType<TextBlock>(presenter.Children[0]);
        Assert.IsAssignableFrom<Button>(presenter.Children[1]);
    }

    [Fact]
    public void RuntimeBorderOwnsContentAndSynchronizesPaddingAndFrameworkState()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Border Padding="6,4" IsEnabled="False" Opacity="0.75">
                        <TextBlock Text="Inside" />
                    </Border>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var border = Assert.IsAssignableFrom<WclBorder>(Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var nativeBorder = Assert.IsType<Border>(Assert.Single(presenter.Children));
        var child = Assert.IsAssignableFrom<WclTextBlock>(border.Content);
        var nativeText = Assert.IsType<TextBlock>(nativeBorder.Child);

        Assert.Same(border, child.Parent);
        Assert.Equal(new WclThickness(6, 4), border.Padding);
        Assert.Equal(new Thickness(6, 4), nativeBorder.Padding);
        Assert.False(nativeBorder.IsEnabled);
        Assert.Equal(0.75, nativeBorder.Opacity);
        Assert.Equal("Inside", child.Text);

        presenter.Measure(new Size(240, 120));
        presenter.Arrange(new Rect(0, 0, 240, 120));
        Assert.True(border.IsMeasureValid);
        Assert.True(child.IsArrangeValid);

        border.Padding = new WclThickness(9);
        border.IsEnabled = true;
        child.Text = "Updated";

        Assert.Equal(new Thickness(9), nativeBorder.Padding);
        Assert.True(nativeBorder.IsEnabled);
        Assert.Equal("Updated", nativeText.Text);
    }

    [Fact]
    public void RuntimeContentPresenterOwnsContentAndHostsNativeChild()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <ContentPresenter IsEnabled="False">
                        <TextBlock Text="Presented" />
                    </ContentPresenter>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var contentPresenter = Assert.IsAssignableFrom<WclContentPresenter>(
            Assert.Single(presenter.RuntimeRoot.VisualChildren));
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(contentPresenter.Content);
        var nativeHost = Assert.IsType<Border>(Assert.Single(presenter.Children));
        var nativeText = Assert.IsType<TextBlock>(nativeHost.Child);

        Assert.Same(contentPresenter, runtimeText.Parent);
        Assert.Equal("Presented", nativeText.Text);
        Assert.False(nativeHost.IsEnabled);

        presenter.Measure(new Size(240, 120));
        presenter.Arrange(new Rect(0, 0, 240, 120));
        runtimeText.Text = "Updated";
        Assert.Equal("Updated", nativeText.Text);
    }

    [Fact]
    public void RuntimeButtonCanPresentVisualXamlContent()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Padding="8">
                        <TextBlock Text="Nested button content" />
                    </Button>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsAssignableFrom<Wcl.Runtime.WclButton>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeButton = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var runtimeText = Assert.IsAssignableFrom<WclTextBlock>(button.PresentedContent);
        var nativeText = Assert.IsType<TextBlock>(nativeButton.Content);

        Assert.Same(button, runtimeText.Parent);
        Assert.Equal("Nested button content", nativeText.Text);
        runtimeText.Text = "Updated child";
        Assert.Equal("Updated child", nativeText.Text);

        button.ContentTemplate = new WclDataTemplate(value =>
            new WclTextBlock { Text = $"Template: {value}" });
        button.Content = "template data";
        Assert.Equal("Template: template data", Assert.IsType<TextBlock>(nativeButton.Content).Text);
    }

    [Fact]
    public void RuntimeContentPresenterRendersDataContentAndUpdatesIt()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <ContentPresenter Content="Data item" />
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeContent = Assert.IsAssignableFrom<WclContentPresenter>(presenter.RuntimeRoot.VisualChildren[0]);
        var nativeHost = Assert.IsType<Border>(presenter.Children[0]);
        Assert.Equal("Data item", Assert.IsType<TextBlock>(nativeHost.Child).Text);

        runtimeContent.Content = 123;
        Assert.Equal("123", Assert.IsType<TextBlock>(nativeHost.Child).Text);
    }

    [Fact]
    public void RuntimeBuilderUsesWclStackPanelOrientationAndSpacing()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel Orientation="Horizontal" Spacing="12">
                    <TextBlock Text="A" />
                    <Button Content="B" />
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var stack = Assert.IsAssignableFrom<WclStackPanel>(presenter.RuntimeRoot);
        Assert.Equal(WclOrientation.Horizontal, stack.Orientation);
        Assert.Equal(12, stack.Spacing);
    }

    [Fact]
    public void SupportsContentPresenterInDirectAvaloniaBuilder()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ContentPresenter>
                    <TextBlock Text="Direct path" />
                </ContentPresenter>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var contentPresenter = Assert.IsType<ContentControl>(window.Content);
        var child = Assert.IsType<TextBlock>(contentPresenter.Content);

        Assert.Equal("Direct path", child.Text);
    }

    [Fact]
    public void RejectsGridAttachedPropertiesOutsideGrid()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBlock Text="Not in a Grid" Grid.Row="1" />
                </StackPanel>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("direct child of Grid", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsZeroGridSpan()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button Grid.RowSpan="0" />
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("greater than zero", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsInvalidGridDefinitionLength()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="-2*" />
                    </Grid.RowDefinitions>
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("Grid length", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SupportsNestedGridAndRowColumnSpans()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="2*" />
                    </Grid.ColumnDefinitions>
                    <Grid Grid.Row="1" Grid.Column="0" Grid.ColumnSpan="2">
                        <Grid.RowDefinitions>
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="*" />
                        </Grid.RowDefinitions>
                        <TextBlock Text="Nested header" Grid.Row="0" />
                        <Button Content="Nested body" Grid.Row="1" Grid.RowSpan="1" />
                    </Grid>
                </Grid>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var outer = Assert.IsType<Grid>(window.Content);
        var nested = Assert.IsType<Grid>(outer.Children[0]);

        Assert.Equal(1, Grid.GetRow(nested));
        Assert.Equal(0, Grid.GetColumn(nested));
        Assert.Equal(2, Grid.GetColumnSpan(nested));
        Assert.Equal(2, nested.RowDefinitions.Count);
        Assert.Equal(0, Grid.GetRow(nested.Children[0]));
        Assert.Equal(1, Grid.GetRow(nested.Children[1]));
        Assert.Equal(1, Grid.GetRowSpan(nested.Children[1]));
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
                <Button UnknownProperty="0.5" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml)));

        Assert.Contains("UnknownProperty", exception.Message, StringComparison.Ordinal);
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

    [Fact]
    public void BuildUntrustedRuntimeWindowDisablesEventsEvenWhenBuilderHasResolver()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Run" Click="PotentiallyPrivilegedAction" />
            </Window>
            """;
        var resolver = new RecordingClickResolver();
        var builder = new WclAvaloniaBuilder(resolver);

        var window = builder.BuildUntrustedRuntimeWindow(WclXamlParser.Parse(xaml));
        var button = Assert.IsAssignableFrom<Button>(window.Content);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.False(resolver.WasInvoked);
        Assert.Null(resolver.HandlerName);
    }

    [Fact]
    public void BuildUntrustedRuntimeWindowIgnoresDisplayMemberPath()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ItemsControl DisplayMemberPath="Secret.Value" />
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildUntrustedRuntimeWindow(WclXamlParser.Parse(xaml));
        var itemsControl = Assert.IsType<Wcl.Controls.WclItemsControl>(window.Content);

        Assert.Null(itemsControl.ItemTemplate);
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
    public void UntrustedDocumentModeDoesNotResolveOrWireDocumentEvents()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Run" Click="PotentiallyPrivilegedAction" />
            </Window>
            """;
        var resolver = new RecordingClickResolver();
        var window = new WclAvaloniaBuilder(resolver, allowDocumentEvents: false)
            .BuildWindow(WclXamlParser.Parse(xaml));
        var button = Assert.IsAssignableFrom<Button>(window.Content);

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.False(resolver.WasInvoked);
        Assert.Null(resolver.HandlerName);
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

    [Fact]
    public void RuntimeBuilderResolvesApplicationResourcesAsFallbackScope()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid><Border Background="{StaticResource Accent}" /></Grid>
            </Window>
            """;
        var applicationResources = new WclResourceDictionary();
        var accent = new WclSolidColorBrush("#123456");
        applicationResources.Add("Accent", accent);
        applicationResources.Add("Greeting", "Initial");

        var window = new WclAvaloniaBuilder(applicationResources: applicationResources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeRoot = Assert.IsAssignableFrom<FrameworkElement>(Assert.Single(presenter.RuntimeRoot.VisualChildren));

        Assert.True(runtimeRoot.TryFindResource("Accent", out var resolved));
        Assert.Same(accent, resolved);

        var observed = new List<string>();
        using var binding = runtimeRoot.BindDynamicResource<string>("Greeting", observed.Add);
        applicationResources.Set("Greeting", "Updated");
        Assert.Equal(new[] { "Initial", "Updated" }, observed);
    }

    [Fact]
    public void RuntimeBuilderMaterializesDynamicResourceAndTracksApplicationResourceChanges()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <TextBlock Foreground="{DynamicResource Accent}" />
                    <Button Width="{DynamicResource ActionWidth}" />
                </Grid>
            </Window>
            """;
        var applicationResources = new WclResourceDictionary();
        applicationResources.Add("Accent", new WclSolidColorBrush("#123456"));
        applicationResources.Add("ActionWidth", 120d);

        var window = new WclAvaloniaBuilder(applicationResources: applicationResources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var textBlock = Assert.IsType<TextBlock>(presenter.Children[0]);
        var runtimeButton = Assert.IsAssignableFrom<FrameworkElement>(presenter.RuntimeRoot.VisualChildren[1]);
        Assert.Equal(Brush.Parse("#123456"), textBlock.Foreground);
        Assert.Equal(120d, runtimeButton.Width);

        applicationResources.Set("Accent", new WclSolidColorBrush("#ABCDEF"));
        applicationResources.Set("ActionWidth", 240d);

        Assert.Equal(Brush.Parse("#ABCDEF"), textBlock.Foreground);
        Assert.Equal(240d, runtimeButton.Width);

        window.Show();
        window.Close();
        applicationResources.Set("Accent", new WclSolidColorBrush("#FEDCBA"));
        Assert.Equal(Brush.Parse("#ABCDEF"), textBlock.Foreground);
    }



    [Fact]
    public void RuntimeBuilderUsesApplicationThemeAndRefreshesDynamicResourcesWhenThemeChanges()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <TextBlock Foreground="{DynamicResource Accent}" />
                </Grid>
            </Window>
            """;
        var light = new WclResourceDictionary();
        light.Add("Accent", new WclSolidColorBrush("#EEEEEE"));
        var dark = new WclResourceDictionary();
        dark.Add("Accent", new WclSolidColorBrush("#222222"));
        var applicationResources = new WclResourceDictionary();
        applicationResources.SetThemeDictionary(WclTheme.Light, light);
        applicationResources.SetThemeDictionary(WclTheme.Dark, dark);

        var window = new WclAvaloniaBuilder(applicationResources: applicationResources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml), applicationTheme: WclTheme.Dark);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var textBlock = Assert.IsType<TextBlock>(presenter.Children[0]);
        var runtimeRoot = presenter.RuntimeRoot;

        Assert.Equal(WclTheme.Dark, runtimeRoot.ActualTheme);
        Assert.Equal(Brush.Parse("#222222"), textBlock.Foreground);

        runtimeRoot.RequestedTheme = WclTheme.Light;
        Assert.Equal(WclTheme.Light, runtimeRoot.ActualTheme);
        Assert.Equal(Brush.Parse("#EEEEEE"), textBlock.Foreground);

        runtimeRoot.RequestedTheme = WclTheme.Dark;
        Assert.Equal(Brush.Parse("#222222"), textBlock.Foreground);
    }

    [Fact]
    public void RuntimeBuilderAppliesDynamicBackgroundToRuntimePanels()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid Background="{DynamicResource Surface}">
                    <StackPanel Background="{DynamicResource Surface}" />
                </Grid>
            </Window>
            """;
        var resources = new WclResourceDictionary();
        resources.Add("Surface", new WclSolidColorBrush("#123456"));
        var window = new WclAvaloniaBuilder(applicationResources: resources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var rootPresenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var nestedPresenter = Assert.IsType<WclAvaloniaPresenter>(Assert.Single(rootPresenter.Children));
        Assert.Equal(Brush.Parse("#123456"), rootPresenter.Background);
        Assert.Equal(Brush.Parse("#123456"), nestedPresenter.Background);

        resources.Set("Surface", new WclSolidColorBrush("#ABCDEF"));
        Assert.Equal(Brush.Parse("#ABCDEF"), rootPresenter.Background);
        Assert.Equal(Brush.Parse("#ABCDEF"), nestedPresenter.Background);
    }

    [Fact]
    public void RuntimeBuilderRejectsDynamicResourceOnWindowRootExplicitly()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    Width="{DynamicResource WindowWidth}" />
            """;
        var exception = Assert.Throws<WclException>(() =>
            new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml)));
        Assert.Contains("not supported on the Window root", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderPrefersWindowResourcesOverApplicationResources()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <SolidColorBrush x:Key="Accent" Color="#ABCDEF" />
                </Window.Resources>
                <Grid><TextBlock Text="Window resource" /></Grid>
            </Window>
            """;
        var applicationResources = new WclResourceDictionary();
        var applicationAccent = new WclSolidColorBrush("#123456");
        applicationResources.Add("Accent", applicationAccent);

        var window = new WclAvaloniaBuilder(applicationResources: applicationResources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeRoot = Assert.IsAssignableFrom<FrameworkElement>(Assert.Single(presenter.RuntimeRoot.VisualChildren));

        Assert.True(runtimeRoot.TryFindResource("Accent", out var resolved));
        Assert.Equal(new WclSolidColorBrush("#ABCDEF"), resolved);
    }

    [Fact]
    public void RuntimeBuilderRejectsDeepIrBeforeRecursiveMaterialization()
    {
        var child = CreateElement("TextBlock");
        for (var depth = 0; depth < 130; depth++)
            child = CreateElement("StackPanel", new[] { child });
        var document = new WclDocument(CreateElement("Window", new[] { child }), "manual", string.Empty);

        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(document));

        Assert.Contains("nesting cannot exceed 128", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DirectBuilderRejectsOversizedIrBeforeCreatingNativeControls()
    {
        var children = Enumerable.Range(0, 100_001).Select(_ => CreateElement("TextBlock")).ToArray();
        var document = new WclDocument(CreateElement("Window", new[] { CreateElement("StackPanel", children) }), "manual", string.Empty);

        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildWindow(document));

        Assert.Contains("more than 100000 element occurrences", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderRejectsCyclicIrGraph()
    {
        var children = new List<WclElement>();
        var cyclic = CreateElement("StackPanel", children);
        children.Add(cyclic);
        var document = new WclDocument(CreateElement("Window", new[] { cyclic }), "manual", string.Empty);

        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(document));

        Assert.Contains("contains a cycle", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeBuilderCountsTemplateVisualRootsInItsTreeBudget()
    {
        var templateRoot = CreateElement("TextBlock");
        for (var depth = 0; depth < 130; depth++)
            templateRoot = CreateElement("StackPanel", new[] { templateRoot });
        var button = CreateElement("Button") with
        {
            PropertyElements = new[]
            {
                new WclPropertyElement("Button", "ContentTemplate", Array.Empty<WclElement>(), WclSourceLocation.Unknown)
                {
                    DataTemplate = new WclDataTemplateDefinition(new[] { templateRoot }, WclSourceLocation.Unknown)
                }
            }
        };
        var document = new WclDocument(CreateElement("Window", new[] { button }), "manual", string.Empty);

        var exception = Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(document));

        Assert.Contains("nesting cannot exceed 128", exception.Message, StringComparison.Ordinal);
    }

    private static WclElement CreateElement(string typeName, IReadOnlyList<WclElement>? children = null) =>
        new(typeName, "http://schemas.microsoft.com/winfx/2006/xaml/presentation", null,
            Array.Empty<WclProperty>(), Array.Empty<WclEvent>(), children ?? Array.Empty<WclElement>(), WclSourceLocation.Unknown);

    [Fact]
    public void RuntimeWindowCloseDisposesBindingsAndDetachesApplicationResources()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid />
            </Window>
            """;
        var applicationResources = new WclResourceDictionary();
        applicationResources.Add("Greeting", "Initial");
        var window = new WclAvaloniaBuilder(applicationResources: applicationResources)
            .BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var runtimeRoot = presenter.RuntimeRoot;
        var observed = new List<string>();
        runtimeRoot.BindDynamicResource<string>("Greeting", observed.Add);

        window.Show();
        window.Close();
        applicationResources.Set("Greeting", "After close");

        Assert.Equal(new[] { "Initial" }, observed);
    }

}
