using Wcl.Compat;
using Wcl.IR;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

public sealed class VisualStateParserTests
{
    private const string Prefix = """
        <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
            <Button>
                <Button.Template>
                    <ControlTemplate>
                        <Border>
                            <VisualStateManager.VisualStateGroups>
                                <VisualStateGroup x:Name="CommonStates">
                                    <VisualState x:Name="Normal" />
                                    <VisualState x:Name="PointerOver">
                                        <VisualState.Setters>
                                            <Setter Target="Surface.Opacity" Value="0.75" />
                                        </VisualState.Setters>
                                    </VisualState>
                                </VisualStateGroup>
                            </VisualStateManager.VisualStateGroups>
                        </Border>
                    </ControlTemplate>
                </Button.Template>
            </Button>
        </Window>
        """;

    [Fact]
    public void ParsesVisualStateGroupsAndLiteralSettersIntoBackendNeutralIr()
    {
        var document = WclXamlParser.Parse(Prefix);
        var button = document.Root.Children[0];
        var template = Assert.Single(button.PropertyElements).ControlTemplate!;
        var root = template.VisualRoot;
        var definition = Assert.IsType<WclVisualStateGroupsDefinition>(root.VisualStateGroups);

        var group = Assert.Single(definition.Groups);
        Assert.Equal("CommonStates", group.Name);
        Assert.Collection(group.States,
            state => Assert.Equal("Normal", state.Name),
            state =>
            {
                Assert.Equal("PointerOver", state.Name);
                var setter = Assert.Single(state.Setters);
                Assert.Equal("Surface.Opacity", setter.Target);
                Assert.Equal("0.75", setter.Value);
                Assert.True(setter.Source.Line > 0);
            });
    }

    [Fact]
    public void CompatibilityRegistryAcceptsVisualStateGroupsOnTemplateVisualRoot()
    {
        var root = WclXamlParser.Parse(Prefix).Root.Children[0]
            .PropertyElements.Single().ControlTemplate!.VisualRoot;

        var descriptor = WclCompatibilityRegistry.Resolve(root);

        Assert.Equal(WclControlKind.Border, descriptor.Kind);
    }

    [Theory]
    [InlineData("<VisualStateGroup />", "x:Name")]
    [InlineData("<VisualStateGroup x:Name=\"Common\"><VisualState x:Name=\"A\" /><VisualState x:Name=\"A\" /></VisualStateGroup>", "duplicated")]
    [InlineData("<VisualStateGroup x:Name=\"Common\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter Value=\"1\" /></VisualState.Setters></VisualState></VisualStateGroup>", "Target")]
    [InlineData("<VisualStateGroup x:Name=\"Common\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter Target=\"Surface.Opacity\" Value=\"{Binding Value}\" /></VisualState.Setters></VisualState></VisualStateGroup>", "literals")]
    [InlineData("<VisualStateGroup x:Name=\"Common\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter Target=\"Opacity\" Value=\"1\" /></VisualState.Setters></VisualState></VisualStateGroup>", "ElementName.PropertyName")]
    public void RejectsMalformedVisualStateDeclarations(string groupMarkup, string expectedMessage)
    {
        var xaml = $$"""
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <VisualStateManager.VisualStateGroups>{{groupMarkup}}</VisualStateManager.VisualStateGroups>
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RejectsDuplicateVisualStateGroupsPropertyElements()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Grid>
                    <VisualStateManager.VisualStateGroups />
                    <VisualStateManager.VisualStateGroups />
                </Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains("only once", exception.Message, StringComparison.Ordinal);
    }
}
