using System.Text;
using Wcl.IR;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

public sealed class ParserTests
{
    private const string Sample = """
        <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                x:Name="Root">
            <StackPanel>
                <TextBlock Text="Hello" />
                <Button Content="Run" Click="OnRun" />
            </StackPanel>
        </Window>
        """;

    [Fact]
    public void ParsesListViewGridViewColumnsIntoBackendNeutralIr()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView>
                    <ListView.View>
                        <GridView>
                            <GridView.Columns>
                                <GridViewColumn Header="Name" DisplayMemberBinding="{Binding Name}" Width="180" />
                                <GridViewColumn Header="City" DisplayMemberBinding="{Binding Address.City}" />
                            </GridView.Columns>
                        </GridView>
                    </ListView.View>
                </ListView>
            </Window>
            """;

        var listView = WclXamlParser.Parse(xaml).Root.Children[0];
        var view = Assert.Single(listView.PropertyElements);
        Assert.Equal("View", view.Name);
        var gridView = Assert.IsType<WclGridViewDefinition>(view.GridView);
        Assert.Equal(2, gridView.Columns.Count);
        Assert.Equal("Name", gridView.Columns[0].Header);
        Assert.Equal("Name", gridView.Columns[0].DisplayMemberPath);
        Assert.Equal(180, gridView.Columns[0].Width);
        Assert.Equal("Address.City", gridView.Columns[1].DisplayMemberPath);
        Assert.Null(gridView.Columns[1].Width);
    }

    [Fact]
    public void RejectsGridViewColumnWithoutBinding()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <ListView><ListView.View><GridView><GridView.Columns>
                    <GridViewColumn Header="Name" />
                </GridView.Columns></GridView></ListView.View></ListView>
            </Window>
            """;
        Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
    }

    [Fact]
    public void BuildsIndependentIrForNestedControls()
    {
        var document = WclXamlParser.Parse(Sample, "sample.xaml");

        Assert.Equal("sample.xaml", document.SourcePath);
        Assert.Equal("Window", document.Root.TypeName);
        Assert.Equal("Root", document.Root.Name);
        Assert.Single(document.Root.Children);

        var panel = document.Root.Children[0];
        Assert.Equal("StackPanel", panel.TypeName);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal("Hello", panel.Children[0].FindProperty("Text")?.Value);
        Assert.Equal("Run", panel.Children[1].FindProperty("Content")?.Value);

        var click = Assert.Single(panel.Children[1].Events);
        Assert.Equal("Click", click.Name);
        Assert.Equal("OnRun", click.HandlerName);
    }

    [Fact]
    public void AcceptsInlineTextForTextBlockAndButton()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <TextBlock>Hello</TextBlock>
                    <Button>Launch</Button>
                </StackPanel>
            </Window>
            """;

        var document = WclXamlParser.Parse(xaml);
        var children = document.Root.Children[0].Children;

        Assert.Equal("Hello", children[0].FindProperty("Text")?.Value);
        Assert.Equal("Launch", children[1].FindProperty("Content")?.Value);
    }

    [Fact]
    public void PreservesGridPropertyElementsAndAttachedProperties()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <TextBlock Text="Header" Grid.Row="0" />
                    <Button Content="Main" Grid.Row="1" />
                </Grid>
            </Window>
            """;

        var grid = WclXamlParser.Parse(xaml).Root.Children[0];

        var rowDefinitions = Assert.Single(grid.PropertyElements);
        Assert.Equal("Grid", rowDefinitions.OwnerType);
        Assert.Equal("RowDefinitions", rowDefinitions.Name);
        Assert.Equal(new[] { "Auto", "*" }, rowDefinitions.Items
            .Select(item => item.FindProperty("Height")?.Value).ToArray());
        Assert.Equal("0", grid.Children[0].FindProperty("Grid.Row")?.Value);
        Assert.Equal("1", grid.Children[1].FindProperty("Grid.Row")?.Value);
    }

    [Fact]
    public void ParsesDataTemplateIntoTypedIrWithoutExecutingBindings()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
                    <Button>
                        <Button.ContentTemplate>
                            <DataTemplate>
                                <StackPanel>
                                    <TextBlock Text="{Binding Title}" />
                                    <TextBlock Text="Static suffix" />
                                </StackPanel>
                            </DataTemplate>
                        </Button.ContentTemplate>
                    </Button>
                </Grid>
            </Window>
            """;

        var button = WclXamlParser.Parse(xaml).Root.Children[0].Children[0];
        var property = Assert.Single(button.PropertyElements);
        var template = Assert.IsType<WclDataTemplateDefinition>(property.DataTemplate);
        Assert.Equal("ContentTemplate", property.Name);
        Assert.Equal("StackPanel", template.VisualRoot.TypeName);
        Assert.Equal("{Binding Title}", template.VisualRoot.Children[0].FindProperty("Text")?.Value);
        Assert.Null(template.VisualRoot.Children[0].FindProperty("Text")?.StaticResourceReference);
        Assert.True(template.Source.Line > 0);
    }

    [Theory]
    [InlineData("<Button.ContentTemplate />")]
    [InlineData("<Button.ContentTemplate><TextBlock Text=\"wrong\" /></Button.ContentTemplate>")]
    [InlineData("<Button.ContentTemplate><DataTemplate /><DataTemplate /></Button.ContentTemplate>")]
    public void RejectsMalformedContentTemplatePropertyElements(string propertyMarkup)
    {
        var xaml = $"""
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button>{propertyMarkup}</Button>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("DataTemplate", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RejectsContentTemplateOnUnsupportedOwner()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock>
                    <TextBlock.ContentTemplate>
                        <DataTemplate><TextBlock Text="X" /></DataTemplate>
                    </TextBlock.ContentTemplate>
                </TextBlock>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("not supported", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsPropertyElementWithWrongOwner()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid.RowDefinitions />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("does not belong", exception.Message, StringComparison.Ordinal);
    }


    [Fact]
    public void PreservesKeyedResourceDictionaryEntries()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <SolidColorBrush x:Key="AccentBrush" Color="#336699" />
                    <SolidColorBrush x:Key="SecondaryBrush" Color="#669933" />
                </Window.Resources>
                <TextBlock Text="Ready" />
            </Window>
            """;

        var root = WclXamlParser.Parse(xaml).Root;
        var resources = Assert.Single(root.PropertyElements);
        Assert.Equal("Resources", resources.Name);
        Assert.Equal("AccentBrush", resources.Items[0].ResourceKey);
        Assert.Equal("SolidColorBrush", resources.Items[0].TypeName);
        Assert.Equal("SecondaryBrush", resources.Items[1].ResourceKey);
    }

    [Fact]
    public void ParsesImplicitAndKeyedStylesWithLiteralSetters()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style TargetType="Button">
                        <Setter Property="Width" Value="180" />
                    </Style>
                    <Style x:Key="CompactText" TargetType="TextBlock">
                        <Setter Property="TextWrapping" Value="Wrap" />
                    </Style>
                </Window.Resources>
                <Button />
            </Window>
            """;

        var resources = Assert.Single(WclXamlParser.Parse(xaml).Root.PropertyElements).Items;
        Assert.Null(resources[0].ResourceKey);
        Assert.Equal("Button", resources[0].StyleDefinition?.TargetType);
        var implicitSetter = Assert.Single(resources[0].StyleDefinition!.Setters);
        Assert.Equal("Width", implicitSetter.Property);
        Assert.Equal("180", implicitSetter.Value);
        Assert.Equal("CompactText", resources[1].ResourceKey);
        Assert.Equal("TextBlock", resources[1].StyleDefinition?.TargetType);
        Assert.Equal("TextWrapping", Assert.Single(resources[1].StyleDefinition!.Setters).Property);
    }

    [Fact]
    public void ParsesXamlDoubleResourceAsTypedTextValue()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <x:Double x:Key="ControlWidth">240.5</x:Double>
                </Window.Resources>
                <Button Content="Run" />
            </Window>
            """;

        var resource = Assert.Single(WclXamlParser.Parse(xaml).Root.PropertyElements).Items[0];

        Assert.Equal("Double", resource.TypeName);
        Assert.Equal(WclXamlParser.XamlLanguageNamespace, resource.NamespaceUri);
        Assert.Equal("ControlWidth", resource.ResourceKey);
        Assert.Equal("240.5", resource.FindProperty("Value")?.Value);
    }

    [Fact]
    public void PreservesThicknessResourceTextAsValueProperty()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Thickness x:Key="ControlPadding">8,4</Thickness>
                </Window.Resources>
                <Button Content="Run" />
            </Window>
            """;

        var resource = Assert.Single(WclXamlParser.Parse(xaml).Root.PropertyElements).Items[0];

        Assert.Equal("Thickness", resource.TypeName);
        Assert.Equal("ControlPadding", resource.ResourceKey);
        Assert.Equal("8,4", resource.FindProperty("Value")?.Value);
    }

    [Fact]
    public void ParsesStaticResourceAsTypedDataOnlyReference()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{StaticResource AccentBrush}" />
            </Window>
            """;

        var property = Assert.Single(WclXamlParser.Parse(xaml).Root.Children[0].Properties);

        Assert.Equal("{StaticResource AccentBrush}", property.Value);
        Assert.Equal("AccentBrush", property.StaticResourceReference?.Key);
    }

    [Fact]
    public void ParsesDynamicResourceAsTypedDataOnlyReference()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Foreground="{DynamicResource AccentBrush}" />
            </Window>
            """;

        var property = Assert.Single(WclXamlParser.Parse(xaml).Root.Children[0].Properties);
        Assert.Equal("AccentBrush", property.DynamicResourceReference?.Key);
        Assert.Null(property.StaticResourceReference);
    }

    [Theory]
    [InlineData("{DynamicResource}")]
    [InlineData("{DynamicResource   }")]
    [InlineData("{DynamicResource Accent Brush}")]
    [InlineData("{DynamicResource AccentBrush")]
    public void RejectsMalformedDynamicResourceExpressions(string expression)
    {
        var xaml = $"""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Foreground="{expression}" /></Window>""";
        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("DynamicResource", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Theory]
    [InlineData("{StaticResource}")]
    [InlineData("{StaticResource   }")]
    [InlineData("{StaticResource Accent Brush}")]
    [InlineData("{StaticResource AccentBrush")]
    public void RejectsMalformedStaticResourceExpressions(string expression)
    {
        var xaml = $"""
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{expression}" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("StaticResource", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Location.Line > 0);
    }

    [Fact]
    public void RejectsUnsupportedDataTemplateAttributes()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Button><Button.ContentTemplate><DataTemplate x:Name="Ignored"><TextBlock Text="X" /></DataTemplate></Button.ContentTemplate></Button>
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("DataTemplate attributes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesButtonControlTemplateAndTemplateBindingAsTypedIr()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button><Button.Template><ControlTemplate><Border><ContentPresenter Content="{TemplateBinding Content}" /></Border></ControlTemplate></Button.Template></Button>
            </Window>
            """;
        var button = WclXamlParser.Parse(xaml).Root.Children[0];
        var definition = Assert.Single(button.PropertyElements).ControlTemplate;
        Assert.NotNull(definition);
        Assert.Equal("Border", definition!.VisualRoot.TypeName);
        var presenter = definition.VisualRoot.Children[0];
        Assert.Equal("Content", presenter.FindProperty("Content")!.TemplateBindingReference!.Path);
    }

    [Fact]
    public void RejectsUnsupportedControlTemplateAttributes()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Button><Button.Template><ControlTemplate x:Name="Ignored"><Border /></ControlTemplate></Button.Template></Button>
            </Window>
            """;
        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("ControlTemplate attributes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesTemplateBindingWithAttachedPropertyPath()
    {
        var document = WclXamlParser.Parse("""
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Button><Button.Template><ControlTemplate>
                    <Border AutomationProperties.Name="{TemplateBinding AutomationProperties.Name}" />
                </ControlTemplate></Button.Template></Button>
            </Window>
            """);

        var template = document.Root!.Children[0].PropertyElements.Single().ControlTemplate!;
        Assert.Equal("AutomationProperties.Name", template.VisualRoot.FindProperty("AutomationProperties.Name")!.TemplateBindingReference!.Path);
    }

    [Theory]
    [InlineData("{TemplateBinding}")]
    [InlineData("{TemplateBinding Content..Title}")]
    [InlineData("{TemplateBinding Content Name}")]
    public void RejectsUnsupportedTemplateBindingPaths(string expression)
    {
        var xaml = $"<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Button><Button.Template><ControlTemplate><ContentPresenter Content=\"{expression}\" /></ControlTemplate></Button.Template></Button></Window>";
        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("TemplateBinding supports a simple property path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesSimpleBindingAsTypedDataOnlyReference()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Title}" /></Window>
            """;
        var property=Assert.Single(WclXamlParser.Parse(xaml).Root.Children[0].Properties);
        Assert.Equal("Title",property.BindingReference?.Path);Assert.Equal("{Binding Title}",property.Value);
    }

    [Fact]
    public void ParsesNestedBindingPropertyPath()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Customer.DisplayName}" /></Window>""";
        var property = Assert.Single(WclXamlParser.Parse(xaml).Root.Children[0].Properties);
        Assert.Equal("Customer.DisplayName", property.BindingReference?.Path);
    }

    [Fact]
    public void ParsesElementNameBindingSource()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Text, ElementName=Source}" /></Window>""";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.Equal("Text", binding.Path);
        Assert.Equal("Source", binding.ElementName);
        Assert.Null(binding.AncestorType);
    }

    [Fact]
    public void ParsesRelativeSourceFindAncestorBinding()
    {
        const string xaml = """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{Binding Opacity, RelativeSource={RelativeSource FindAncestor, AncestorType=Grid, AncestorLevel=2}}" /></Window>""";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.Equal("Opacity", binding.Path);
        Assert.Equal("Grid", binding.AncestorType);
        Assert.Equal(2, binding.AncestorLevel);
    }

    [Fact]
    public void ParsesExplicitNullBindingFallbackValues()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding Title, FallbackValue={x:Null}, TargetNullValue={x:Null}}\" /></Window>";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.True(binding.HasFallbackValue);
        Assert.Null(binding.FallbackValue);
        Assert.True(binding.HasTargetNullValue);
        Assert.Null(binding.TargetNullValue);
    }

    [Fact]
    public void ParsesBindingFallbackAndTargetNullValues()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding Title, FallbackValue=Loading, TargetNullValue=Empty}\" /></Window>";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.True(binding.HasFallbackValue);
        Assert.Equal("Loading", binding.FallbackValue);
        Assert.True(binding.HasTargetNullValue);
        Assert.Equal("Empty", binding.TargetNullValue);
    }

    [Fact]
    public void ParsesExplicitOneTimeBindingMode()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding Title, Mode=OneTime}\" /></Window>";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.Equal(WclBindingMode.OneTime, binding.Mode);
    }

    [Fact]
    public void ParsesExplicitOneWayBindingMode()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding Title, Mode=OneWay}\" /></Window>";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.Equal(WclBindingMode.OneWay, binding.Mode);
    }

    [Fact]
    public void ParsesExplicitTwoWayBindingMode()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBox Text=\"{Binding Title, Mode=TwoWay}\" /></Window>";
        var binding = WclXamlParser.Parse(xaml).Root.Children[0].FindProperty("Text")!.BindingReference!;
        Assert.Equal(WclBindingMode.TwoWay, binding.Mode);
    }

    [Theory]
    [InlineData("{Binding Text, ElementName=}")]
    [InlineData("{Binding Text, RelativeSource={RelativeSource Self}}")]
    [InlineData("{Binding Text, RelativeSource={RelativeSource FindAncestor}}")]
    [InlineData("{Binding Title, Mode=OneWay, Mode=OneWay}")]
    [InlineData("{Binding Text, ElementName=Source, RelativeSource={RelativeSource FindAncestor, AncestorType=Grid}}")]
    public void RejectsUnsupportedBindingSourceForms(string expression)
    {
        var xaml = $"""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{expression}" /></Window>""";
        Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
    }

    [Theory]
    [InlineData("{Binding}")][InlineData("{Binding .Title")][InlineData("{Binding Title..Name}")][InlineData("{Binding Title.}")][InlineData("{Binding Title")]
    public void RejectsUnsupportedOrMalformedBindingPaths(string expression)
    {
        var xaml=$"""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><TextBlock Text="{expression}" /></Window>""";
        var exception=Assert.Throws<WclException>(()=>WclXamlParser.Parse(xaml));Assert.Contains("Binding",exception.Message,StringComparison.Ordinal);Assert.True(exception.Location.Line>0);
    }
    [Fact]
    public void LeavesOtherMarkupExtensionTextUnexecuted()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{Binding Title}" />
            </Window>
            """;

        var property = Assert.Single(WclXamlParser.Parse(xaml).Root.Children[0].Properties);

        Assert.Equal("{Binding Title}", property.Value);
        Assert.Null(property.StaticResourceReference);
    }

    [Fact]
    public void RejectsResourceEntriesWithoutKeys()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Window.Resources><TextBlock Text="Unkeyed" /></Window.Resources>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("x:Key", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsXamlKeyOutsideResourceDictionary()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <TextBlock x:Key="NotAResource" Text="Invalid" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("x:Key", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsExternalEntitiesAndDoctype()
    {
        const string xaml = """
            <!DOCTYPE Window [<!ENTITY local SYSTEM "file:///etc/passwd">]>
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="&local;" />
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));
        Assert.Contains("XML", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RejectsXamlInputAboveMaximumCharacterCount()
    {
        var xaml = new string(' ', 16 * 1024 * 1024 + 1);

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains("maximum supported size", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsXamlFileAboveMaximumByteCount()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wcl-oversized-{Guid.NewGuid():N}.xaml");
        try
        {
            using (var stream = File.Create(path))
                stream.SetLength(64L * 1024 * 1024 + 1);

            var exception = Assert.Throws<WclException>(() => WclXamlParser.ParseFile(path));
            Assert.Contains("maximum supported size", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ParseFilePreservesBomBasedUnicodeDecoding()
    {
        const string xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"Привет\" /></Window>";
        var path = Path.Combine(Path.GetTempPath(), $"wcl-encoding-{Guid.NewGuid():N}.xaml");
        try
        {
            File.WriteAllText(path, xaml, Encoding.Unicode);

            var document = WclXamlParser.ParseFile(path);

            Assert.Equal("Привет", document.Root.Children[0].FindProperty("Text")?.Value);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RejectsXmlNestingBeyondMaximumDepth()
    {
        const string prefix = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">";
        var xaml = prefix + string.Concat(Enumerable.Repeat("<Grid>", 130)) +
            string.Concat(Enumerable.Repeat("</Grid>", 130)) + "</Window>";

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains("nesting depth", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsXmlNodeCountBeyondMaximum()
    {
        const string prefix = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">";
        var xaml = prefix + string.Concat(Enumerable.Repeat("<TextBlock></TextBlock>", 50_001)) + "</Window>";

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains("node count", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsMalformedXmlLocation()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <Grid>
            </Window>
            """;

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.True(exception.Location.Line > 0);
        Assert.True(exception.Location.Column > 0);
    }

    [Fact]
    public void RejectsElementsOutsidePresentationNamespace()
    {
        const string xaml = "<Window xmlns=\"urn:not-winui\" />";

        var exception = Assert.Throws<WclException>(() => WclXamlParser.Parse(xaml));

        Assert.Contains("namespace", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
