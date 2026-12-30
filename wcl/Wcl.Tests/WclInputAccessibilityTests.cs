using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Wcl.Avalonia;
using Wcl.IR;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclInputAccessibilityTests
{
    public WclInputAccessibilityTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void RuntimeControlsApplyFocusableTabOrderAndAutomationMetadata()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel Focusable="True" TabIndex="4"
                            AutomationProperties.Name="Main form">
                    <Button Content="Save" Focusable="True" TabIndex="2"
                            AutomationProperties.Name="Save document"
                            AutomationProperties.HelpText="Saves the current document"
                            AutomationProperties.AutomationId="save-document" />
                    <CheckBox Content="Remember me" Focusable="True" TabIndex="0"
                              AutomationProperties.Name="Remember preference" />
                    <TextBox Text="Name" Focusable="True" TabIndex="1"
                             AutomationProperties.Name="Name input" />
                    <TextBlock Text="A label" Focusable="True" TabIndex="3"
                               AutomationProperties.Name="Status label" />
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        Assert.True(presenter.Focusable);
        Assert.Equal(4, presenter.TabIndex);
        Assert.Equal("Main form", AutomationProperties.GetName(presenter));

        var button = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var checkBox = Assert.IsType<Wcl.Controls.WclCheckBox>(presenter.Children[1]);
        var textBox = Assert.IsType<Wcl.Controls.WclTextBox>(presenter.Children[2]);
        var textBlock = Assert.IsType<TextBlock>(presenter.Children[3]);

        Assert.True(button.Focusable);
        Assert.Equal(2, button.TabIndex);
        Assert.Equal("Save document", AutomationProperties.GetName(button));
        Assert.Equal("Saves the current document", AutomationProperties.GetHelpText(button));
        Assert.Equal("save-document", AutomationProperties.GetAutomationId(button));

        Assert.True(checkBox.Focusable);
        Assert.Equal(0, checkBox.TabIndex);
        Assert.Equal("Remember preference", AutomationProperties.GetName(checkBox));

        Assert.True(textBox.Focusable);
        Assert.Equal(1, textBox.TabIndex);
        Assert.Equal("Name input", AutomationProperties.GetName(textBox));

        Assert.True(textBlock.Focusable);
        Assert.Equal(3, textBlock.TabIndex);
        Assert.Equal("Status label", AutomationProperties.GetName(textBlock));
    }

    [Fact]
    public void RuntimeControlsFollowNativeTabAndReverseTabOrderInShownWindow()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <Button Content="Second" TabIndex="2" />
                    <Button Content="First" TabIndex="0" />
                    <Button Content="Third" TabIndex="1" />
                    <Button Content="Disabled" TabIndex="-1" IsEnabled="False" />
                    <Button Content="Not focusable" TabIndex="-2" Focusable="False" />
                </StackPanel>
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var second = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);
        var first = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[1]);
        var third = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[2]);

        window.Show();
        try
        {
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Assert.True(first.IsFocused);

            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Assert.True(third.IsFocused);

            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Assert.True(second.IsFocused);

            window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
            Assert.True(third.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void RuntimeAutomationPropertiesSupportLiveAndOneTimeBindingsOnNativeControls()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel AutomationProperties.Name="{Binding GroupName}">
                    <Button Content="Save"
                            AutomationProperties.Name="{Binding ButtonName}"
                            AutomationProperties.HelpText="{Binding ButtonHelpText}"
                            AutomationProperties.AutomationId="{Binding ButtonId, Mode=OneTime}" />
                </StackPanel>
            </Window>
            """;
        var model = new AutomationMetadataModel
        {
            GroupName = "Initial group",
            ButtonName = "Initial button",
            ButtonHelpText = "Initial help",
            ButtonId = "save-action"
        };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);

        Assert.Equal("Initial group", AutomationProperties.GetName(presenter));
        Assert.Equal("Initial button", AutomationProperties.GetName(button));
        Assert.Equal("Initial help", AutomationProperties.GetHelpText(button));
        Assert.Equal("save-action", AutomationProperties.GetAutomationId(button));

        model.GroupName = "Updated group";
        model.ButtonName = "Updated button";
        model.ButtonHelpText = "Updated help";
        model.ButtonId = "updated-action";

        Assert.Equal("Updated group", AutomationProperties.GetName(presenter));
        Assert.Equal("Updated button", AutomationProperties.GetName(button));
        Assert.Equal("Updated help", AutomationProperties.GetHelpText(button));
        Assert.Equal("save-action", AutomationProperties.GetAutomationId(button));
    }

    [Fact]
    public void RuntimeFocusableAndTabIndexSupportOneWayAndOneTimeBindingsOnRootAndControls()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel Focusable="{Binding RootFocusable}"
                            TabIndex="{Binding RootTabIndex, Mode=OneTime}">
                    <Button Content="Save"
                            Focusable="{Binding ButtonFocusable}"
                            TabIndex="{Binding ButtonTabIndex}" />
                </StackPanel>
            </Window>
            """;
        var model = new FocusMetadataModel
        {
            RootFocusable = false,
            RootTabIndex = 5,
            ButtonFocusable = true,
            ButtonTabIndex = 2
        };
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsType<Wcl.Controls.WclButton>(presenter.Children[0]);

        Assert.False(presenter.Focusable);
        Assert.Equal(5, presenter.TabIndex);
        Assert.True(button.Focusable);
        Assert.Equal(2, button.TabIndex);

        model.RootFocusable = true;
        model.RootTabIndex = 8;
        model.ButtonFocusable = false;
        model.ButtonTabIndex = 4;

        Assert.True(presenter.Focusable);
        Assert.Equal(5, presenter.TabIndex);
        Assert.False(button.Focusable);
        Assert.Equal(4, button.TabIndex);
    }

    [Fact]
    public void RuntimeStyleSetsFocusAndAutomationMetadataWithLocalValuePrecedence()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style x:Key="AccessibleButton" TargetType="Button">
                        <Setter Property="Focusable" Value="True" />
                        <Setter Property="TabIndex" Value="7" />
                        <Setter Property="AutomationProperties.Name" Value="Styled action" />
                        <Setter Property="AutomationProperties.HelpText" Value="Styled help" />
                        <Setter Property="AutomationProperties.AutomationId" Value="styled-action" />
                    </Style>
                </Window.Resources>
                <StackPanel>
                    <Button Style="{StaticResource AccessibleButton}"
                            TabIndex="2" AutomationProperties.Name="Local action" />
                </StackPanel>
            </Window>
            """;
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml));
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var button = Assert.IsType<Wcl.Controls.WclButton>(Assert.Single(presenter.Children));
        var runtime = Assert.IsAssignableFrom<Wcl.Runtime.FrameworkElement>(presenter.RuntimeRoot.VisualChildren[0]);

        Assert.True(runtime.Focusable);
        Assert.Equal(2, runtime.TabIndex);
        Assert.Equal("Local action", runtime.AutomationName);
        Assert.Equal("Styled help", runtime.AutomationHelpText);
        Assert.Equal("styled-action", runtime.AutomationId);
        Assert.True(button.Focusable);
        Assert.Equal(2, button.TabIndex);
        Assert.Equal("Local action", AutomationProperties.GetName(button));
        Assert.Equal("Styled help", AutomationProperties.GetHelpText(button));
        Assert.Equal("styled-action", AutomationProperties.GetAutomationId(button));

        runtime.ClearValue(Wcl.Runtime.FrameworkElement.TabIndexProperty);
        runtime.ClearValue(Wcl.Runtime.FrameworkElement.AutomationNameProperty);
        Assert.Equal(7, runtime.TabIndex);
        Assert.Equal("Styled action", runtime.AutomationName);
        Assert.Equal(7, button.TabIndex);
        Assert.Equal("Styled action", AutomationProperties.GetName(button));
    }

    [Fact]
    public void DirectBuilderAppliesFocusableAndAutomationMetadata()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Content="Continue" Focusable="True" TabIndex="4"
                        AutomationProperties.Name="Continue action"
                        AutomationProperties.AutomationId="continue" />
            </Window>
            """;

        var window = new WclAvaloniaBuilder().BuildWindow(WclXamlParser.Parse(xaml));
        var button = Assert.IsType<Wcl.Controls.WclButton>(window.Content);

        Assert.True(button.Focusable);
        Assert.Equal(4, button.TabIndex);
        Assert.Equal("Continue action", AutomationProperties.GetName(button));
        Assert.Equal("continue", AutomationProperties.GetAutomationId(button));
    }

    private sealed class FocusMetadataModel : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _rootFocusable;
        private int _rootTabIndex;
        private bool _buttonFocusable;
        private int _buttonTabIndex;

        public bool RootFocusable { get => _rootFocusable; set => Set(ref _rootFocusable, value); }
        public int RootTabIndex { get => _rootTabIndex; set => Set(ref _rootTabIndex, value); }
        public bool ButtonFocusable { get => _buttonFocusable; set => Set(ref _buttonFocusable, value); }
        public int ButtonTabIndex { get => _buttonTabIndex; set => Set(ref _buttonTabIndex, value); }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }

    private sealed class AutomationMetadataModel : System.ComponentModel.INotifyPropertyChanged
    {
        private string _groupName = string.Empty;
        private string _buttonName = string.Empty;
        private string _buttonHelpText = string.Empty;
        private string _buttonId = string.Empty;

        public string GroupName { get => _groupName; set => Set(ref _groupName, value); }
        public string ButtonName { get => _buttonName; set => Set(ref _buttonName, value); }
        public string ButtonHelpText { get => _buttonHelpText; set => Set(ref _buttonHelpText, value); }
        public string ButtonId { get => _buttonId; set => Set(ref _buttonId, value); }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        private void Set(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }

    [Fact]
    public void WclButtonAndCheckBoxShowVisibleFocusIndicators()
    {
        Wcl.Theme.WclTheme.Apply(Application.Current!, Wcl.Theme.WclThemeVariant.Light);

        var button = new Wcl.Controls.WclButton { Content = "Focusable", Focusable = true };
        var checkBox = new Wcl.Controls.WclCheckBox { Content = "Toggle", Focusable = true };
        var panel = new StackPanel { Children = { button, checkBox } };
        var window = new Window { Width = 320, Height = 180, Content = panel };
        window.Show();
        button.ApplyTemplate();
        checkBox.ApplyTemplate();

        Assert.True(button.Focus());
        Assert.True(button.IsFocused);
        var buttonSurface = Assert.Single(button.GetVisualDescendants().OfType<Border>());
        Assert.Equal(new Thickness(2), buttonSurface.BorderThickness);

        Assert.True(checkBox.Focus());
        Assert.True(checkBox.IsFocused);
        var indicator = Assert.Single(checkBox.GetVisualDescendants().OfType<Border>());
        Assert.Equal(new Thickness(2), indicator.BorderThickness);

        window.Close();
    }

    [Fact]
    public void FocusableAndTabIndexRejectMalformedLiteralValues()
    {
        const string invalidFocusable = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button Focusable="sometimes" />
            </Window>
            """;
        const string invalidTabIndex = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button TabIndex="first" />
            </Window>
            """;

        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidFocusable)));
        Assert.Throws<WclException>(() => new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(invalidTabIndex)));
    }
}
