using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class RuntimeControlTests
{
    [Fact]
    public void ButtonAndTextBoxExposeBackendNeutralDependencyProperties()
    {
        var button = new WclButton();
        var textBox = new WclTextBox();
        var buttonChanges = 0;
        var textChanges = 0;
        button.StateChanged += (_, _) => buttonChanges++;
        textBox.StateChanged += (_, _) => textChanges++;

        button.Content = "Run";
        button.Padding = new WclThickness(4);
        textBox.Text = "Initial";
        textBox.Padding = new WclThickness(2);
        textBox.UpdateTextFromPlatform("Edited");

        Assert.Equal("Run", button.Content);
        Assert.Equal(new WclThickness(4), button.Padding);
        Assert.Equal("Edited", textBox.Text);
        Assert.Equal(new WclThickness(2), textBox.Padding);
        Assert.Equal(2, buttonChanges);
        Assert.Equal(3, textChanges);
    }

    [Fact]
    public void ButtonClickBubblesToAnyUiElementAncestor()
    {
        var root = new WclStackPanel();
        var button = new WclButton();
        root.AddChild(button);
        WclRoutedEventArgs? received = null;
        root.AddHandler(WclButton.ClickEvent, (_, args) => received = args);

        button.RaiseClick();

        Assert.NotNull(received);
        Assert.Same(button, received!.OriginalSource);
        Assert.Same(root, received.Source);
    }
}
