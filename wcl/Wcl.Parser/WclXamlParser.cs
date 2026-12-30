using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Wcl.IR;

namespace Wcl.Parser;

/// <summary>
/// Parses the deliberately small, data-only WCL XAML subset.
/// DTDs and external entity resolution are disabled; parsing never activates CLR types.
/// </summary>
public static class WclXamlParser
{
    public const string PresentationNamespace =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    public const string XamlLanguageNamespace =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private const long MaximumDocumentCharacters = 16 * 1024 * 1024;
    private const long MaximumFileBytes = 64 * 1024 * 1024;
    private const int MaximumXmlDepth = 128;
    private const int MaximumXmlNodes = 100_000;
    private static readonly HashSet<string> EventAttributes =
        new(StringComparer.Ordinal) { "Click", "TextChanged", "Checked", "Unchecked", "SelectionChanged" };

    public static WclDocument ParseFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("XAML file was not found.", fullPath);
        using var fileStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (fileStream.Length > MaximumFileBytes)
            throw new WclException("XAML file exceeds the maximum supported size.", WclSourceLocation.Unknown);

        var source = ReadBoundedFileText(fileStream);
        return Parse(source, fullPath);
    }

    private static string ReadBoundedFileText(Stream fileStream)
    {
        using var bytes = new MemoryStream();
        var byteBuffer = new byte[81_920];
        long totalBytes = 0;
        int bytesRead;
        while ((bytesRead = fileStream.Read(byteBuffer, 0, byteBuffer.Length)) > 0)
        {
            totalBytes += bytesRead;
            if (totalBytes > MaximumFileBytes)
                throw new WclException("XAML file exceeds the maximum supported size.", WclSourceLocation.Unknown);
            bytes.Write(byteBuffer, 0, bytesRead);
        }

        bytes.Position = 0;
        using var reader = new StreamReader(bytes, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = new StringBuilder();
        var charBuffer = new char[8_192];
        int charsRead;
        while ((charsRead = reader.Read(charBuffer, 0, charBuffer.Length)) > 0)
        {
            if (text.Length + charsRead > MaximumDocumentCharacters)
                throw new WclException("XAML input exceeds the maximum supported size.", WclSourceLocation.Unknown);
            text.Append(charBuffer, 0, charsRead);
        }
        return text.ToString();
    }

    public static WclDocument Parse(string source, string sourcePath = "<memory>")
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length > MaximumDocumentCharacters)
            throw new WclException("XAML input exceeds the maximum supported size.", WclSourceLocation.Unknown);
        if (string.IsNullOrWhiteSpace(source))
            throw new WclException("XAML input is empty.", WclSourceLocation.Unknown);

        try
        {
            ValidateXmlLimits(source);
            using var stringReader = new StringReader(source);
            using var xmlReader = XmlReader.Create(stringReader, CreateSecureReaderSettings());
            var xml = XDocument.Load(
                xmlReader,
                LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);

            if (xml.Root is null)
                throw new WclException("XAML document has no root element.", WclSourceLocation.Unknown);

            var root = ParseElement(xml.Root);
            return new WclDocument(root, sourcePath, source);
        }
        catch (WclException)
        {
            throw;
        }
        catch (XmlException exception)
        {
            throw new WclException(
                $"Invalid XAML XML: {exception.Message}",
                new WclSourceLocation(exception.LineNumber, exception.LinePosition),
                exception);
        }
        catch (IOException exception)
        {
            throw new WclException(
                $"Unable to read XAML: {exception.Message}",
                WclSourceLocation.Unknown,
                exception);
        }
    }

    private static XmlReaderSettings CreateSecureReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaximumDocumentCharacters,
        MaxCharactersFromEntities = 0,
        IgnoreComments = false,
        IgnoreWhitespace = false,
        CloseInput = true
    };

    private static void ValidateXmlLimits(string source)
    {
        using var stringReader = new StringReader(source);
        using var reader = XmlReader.Create(stringReader, CreateSecureReaderSettings());
        var nodeCount = 0;
        while (reader.Read())
        {
            if (++nodeCount > MaximumXmlNodes)
                throw new WclException("XAML document exceeds the maximum supported XML node count.",
                    new WclSourceLocation(reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo() ? lineInfo.LineNumber : 0,
                        reader is IXmlLineInfo columnInfo && columnInfo.HasLineInfo() ? columnInfo.LinePosition : 0));
            if (reader.Depth > MaximumXmlDepth)
                throw new WclException("XAML document exceeds the maximum supported XML nesting depth.",
                    new WclSourceLocation(reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo() ? lineInfo.LineNumber : 0,
                        reader is IXmlLineInfo columnInfo && columnInfo.HasLineInfo() ? columnInfo.LinePosition : 0));
        }
    }

    private static WclElement ParseElement(XElement element, bool isResource = false)
    {
        var location = GetLocation(element);
        var isDoubleResource = isResource &&
            string.Equals(element.Name.NamespaceName, XamlLanguageNamespace, StringComparison.Ordinal) &&
            string.Equals(element.Name.LocalName, "Double", StringComparison.Ordinal);
        if (!isDoubleResource &&
            !string.Equals(
                element.Name.NamespaceName,
                PresentationNamespace,
                StringComparison.Ordinal))
        {
            throw new WclException(
                $"Element '{element.Name}' is outside the supported presentation namespace.",
                location);
        }

        string? name = null;
        string? resourceKey = null;
        var properties = new List<WclProperty>();
        var events = new List<WclEvent>();
        var propertyElements = new List<WclPropertyElement>();
        WclVisualStateGroupsDefinition? visualStateGroups = null;

        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
                continue;

            var attributeLocation = GetLocation(attribute);
            var namespaceUri = attribute.Name.NamespaceName;
            var localName = attribute.Name.LocalName;

            if (namespaceUri == XamlLanguageNamespace)
            {
                if (localName == "Name")
                {
                    if (name is not null)
                        throw new WclException("An element cannot declare x:Name more than once.", attributeLocation);
                    name = attribute.Value;
                    continue;
                }

                if (localName == "Key" && isResource)
                {
                    if (resourceKey is not null)
                        throw new WclException("A resource cannot declare x:Key more than once.", attributeLocation);
                    resourceKey = attribute.Value;
                    continue;
                }

                throw new WclException(
                    $"XAML directive 'x:{localName}' is not supported in this context.",
                    attributeLocation);
            }

            if (!string.IsNullOrEmpty(namespaceUri))
            {
                throw new WclException(
                    $"Namespaced attribute '{attribute.Name}' is not supported.",
                    attributeLocation);
            }

            if (localName == "Name")
            {
                if (name is not null)
                    throw new WclException("Both Name and x:Name were specified.", attributeLocation);
                name = attribute.Value;
            }
            else if (EventAttributes.Contains(localName))
            {
                events.Add(new WclEvent(localName, attribute.Value, attributeLocation));
            }
            else
            {
                properties.Add(new WclProperty(
                    localName,
                    namespaceUri,
                    attribute.Value,
                    attributeLocation)
                {
                    StaticResourceReference = ParseStaticResourceReference(attribute.Value, attributeLocation),
                    DynamicResourceReference = ParseDynamicResourceReference(attribute.Value, attributeLocation),
                    BindingReference = ParseBindingReference(attribute.Value, attributeLocation),
                    TemplateBindingReference = ParseTemplateBindingReference(attribute.Value, attributeLocation)
                });
            }
        }

        var children = new List<WclElement>();
        foreach (var child in element.Elements())
        {
            var childName = child.Name.LocalName;
            var separator = childName.IndexOf('.');
            if (separator > 0)
            {
                var ownerType = childName[..separator];
                var propertyName = childName[(separator + 1)..];
                if (!string.Equals(child.Name.NamespaceName, PresentationNamespace, StringComparison.Ordinal))
                    throw new WclException("Property elements must use the supported presentation namespace.", GetLocation(child));
                var isVisualStateGroups = ownerType == "VisualStateManager" && propertyName == "VisualStateGroups";
                if (!isVisualStateGroups &&
                    !string.Equals(ownerType, element.Name.LocalName, StringComparison.Ordinal))
                    throw new WclException(
                        $"Property element '{childName}' does not belong to '{element.Name.LocalName}'.",
                        GetLocation(child));
                if (string.IsNullOrWhiteSpace(propertyName))
                    throw new WclException("Property element name is empty.", GetLocation(child));
                if (child.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration))
                    throw new WclException("Attributes on property elements are not supported in this WCL subset.", GetLocation(child));
                if (child.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                    throw new WclException("Text content inside property elements is not supported.", GetLocation(child));

                WclElement[] items;
                WclDataTemplateDefinition? dataTemplate = null;
                WclControlTemplateDefinition? controlTemplate = null;
                WclVisualStateGroupsDefinition? parsedVisualStateGroups = null;
                WclGridViewDefinition? parsedGridView = null;
                if (isVisualStateGroups)
                {
                    if (visualStateGroups is not null)
                        throw new WclException("VisualStateManager.VisualStateGroups can be declared only once per element.", GetLocation(child));
                    parsedVisualStateGroups = ParseVisualStateGroups(child);
                    visualStateGroups = parsedVisualStateGroups;
                    items = Array.Empty<WclElement>();
                }
                else if (propertyName == "Resources")
                {
                    items = child.Elements().Select(item => ParseElement(item, isResource: true)).ToArray();
                    foreach (var item in items)
                    {
                        if (string.IsNullOrWhiteSpace(item.ResourceKey) && item.StyleDefinition is null)
                            throw new WclException(
                                $"Every item in '{ownerType}.Resources' must declare a non-empty x:Key unless it is an implicit Style.",
                                item.Source);
                    }
                }
                else if (propertyName == "View" && ownerType == "ListView")
                {
                    var views = child.Elements().ToArray();
                    if (views.Length != 1 || views[0].Name.LocalName != "GridView" ||
                        views[0].Name.NamespaceName != PresentationNamespace ||
                        views[0].Attributes().Any(attribute => !attribute.IsNamespaceDeclaration))
                        throw new WclException("ListView.View must contain exactly one empty GridView declaration.", GetLocation(child));
                    var columnProperties = views[0].Elements().ToArray();
                    if (columnProperties.Length != 1 || columnProperties[0].Name.LocalName != "GridView.Columns" ||
                        columnProperties[0].Name.NamespaceName != PresentationNamespace ||
                        columnProperties[0].Attributes().Any(attribute => !attribute.IsNamespaceDeclaration))
                        throw new WclException("GridView must contain exactly one GridView.Columns property.", GetLocation(views[0]));
                    var columns = new List<WclGridViewColumnDefinition>();
                    foreach (var column in columnProperties[0].Elements())
                    {
                        if (column.Name.LocalName != "GridViewColumn" || column.Name.NamespaceName != PresentationNamespace ||
                            column.Elements().Any() || column.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration &&
                                attribute.Name.LocalName is not ("Header" or "DisplayMemberBinding" or "Width")))
                            throw new WclException("GridView.Columns supports only GridViewColumn elements with Header, DisplayMemberBinding, and Width.", GetLocation(column));
                        var header = (string?)column.Attribute("Header");
                        var binding = (string?)column.Attribute("DisplayMemberBinding");
                        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrWhiteSpace(binding))
                            throw new WclException("GridViewColumn requires non-empty Header and DisplayMemberBinding attributes.", GetLocation(column));
                        const string bindingPrefix = "{Binding ";
                        if (!binding.StartsWith(bindingPrefix, StringComparison.Ordinal) || !binding.EndsWith('}'))
                            throw new WclException("GridViewColumn.DisplayMemberBinding must be a simple Binding path.", GetLocation(column));
                        var path = binding[bindingPrefix.Length..^1].Trim();
                        if (string.IsNullOrWhiteSpace(path) || path.Contains(' '))
                            throw new WclException("GridViewColumn binding path is invalid.", GetLocation(column));
                        double? width = null;
                        var widthText = (string?)column.Attribute("Width");
                        if (widthText is not null)
                        {
                            if (!double.TryParse(widthText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedWidth) ||
                                !double.IsFinite(parsedWidth) || parsedWidth <= 0)
                                throw new WclException("GridViewColumn.Width must be a positive finite number.", GetLocation(column));
                            width = parsedWidth;
                        }
                        columns.Add(new WclGridViewColumnDefinition(header, path, width, GetLocation(column)));
                    }
                    if (columns.Count == 0) throw new WclException("GridView.Columns must contain at least one column.", GetLocation(columnProperties[0]));
                    parsedGridView = new WclGridViewDefinition(columns, GetLocation(views[0]));
                    items = Array.Empty<WclElement>();
                }
                else if (propertyName is "ContentTemplate" or "ItemTemplate")
                {
                    if (propertyName == "ContentTemplate" && ownerType is not ("Button" or "ContentControl" or "ContentPresenter") ||
                        propertyName == "ItemTemplate" && ownerType is not ("ItemsControl" or "ListView" or "ComboBox"))
                        throw new WclException($"ContentTemplate is not supported on '{ownerType}'.", GetLocation(child));

                    var templateElements = child.Elements().ToArray();
                    if (templateElements.Length != 1 ||
                        templateElements[0].Name.LocalName != "DataTemplate" ||
                        templateElements[0].Name.NamespaceName != PresentationNamespace)
                        throw new WclException(
                            "Template property must contain exactly one DataTemplate element.",
                            GetLocation(child));

                    var parsedTemplate = ParseElement(templateElements[0]);
                    if (parsedTemplate.Properties.Count != 0 || parsedTemplate.PropertyElements.Count != 0 ||
                        parsedTemplate.Events.Count != 0 || parsedTemplate.Name is not null || parsedTemplate.ResourceKey is not null)
                        throw new WclException("DataTemplate attributes, resources, and events are not supported in this WCL subset.", parsedTemplate.Source);
                    if (parsedTemplate.Children.Count == 0)
                        throw new WclException(
                            "DataTemplate must contain at least one root visual element.",
                            parsedTemplate.Source);

                    dataTemplate = new WclDataTemplateDefinition(parsedTemplate.Children, parsedTemplate.Source);
                    items = Array.Empty<WclElement>();
                }
                else if (propertyName == "Template")
                {
                    if (ownerType is not ("Button" or "CheckBox"))
                        throw new WclException($"ControlTemplate is not supported on '{ownerType}' in this WCL subset.", GetLocation(child));
                    var templateElements = child.Elements().ToArray();
                    if (templateElements.Length != 1 || templateElements[0].Name.LocalName != "ControlTemplate" ||
                        templateElements[0].Name.NamespaceName != PresentationNamespace)
                        throw new WclException($"{ownerType}.Template must contain exactly one ControlTemplate element.", GetLocation(child));
                    var parsedTemplate = ParseElement(templateElements[0]);
                    if (parsedTemplate.Properties.Count != 0 || parsedTemplate.PropertyElements.Count != 0 ||
                        parsedTemplate.Events.Count != 0 || parsedTemplate.Name is not null || parsedTemplate.ResourceKey is not null)
                        throw new WclException("ControlTemplate attributes, resources, and events are not supported in this WCL subset.", parsedTemplate.Source);
                    if (parsedTemplate.Children.Count != 1)
                        throw new WclException("ControlTemplate must contain exactly one root visual element.", parsedTemplate.Source);
                    controlTemplate = new WclControlTemplateDefinition(parsedTemplate.Children[0], parsedTemplate.Source);
                    items = Array.Empty<WclElement>();
                }
                else
                {
                    items = child.Elements().Select(item => ParseElement(item)).ToArray();
                }

                propertyElements.Add(new WclPropertyElement(ownerType, propertyName, items, GetLocation(child))
                {
                    DataTemplate = dataTemplate,
                    ControlTemplate = controlTemplate,
                    VisualStateGroups = parsedVisualStateGroups,
                    GridView = parsedGridView
                });
            }
            else
            {
                children.Add(ParseElement(child));
            }
        }

        var inlineText = string.Concat(
            element.Nodes()
                .OfType<XText>()
                .Where(text => !string.IsNullOrWhiteSpace(text.Value))
                .Select(text => text.Value));

        if (!string.IsNullOrWhiteSpace(inlineText))
        {
            var propertyName = element.Name.LocalName switch
            {
                "TextBlock" => "Text",
                "Button" => "Content",
                "Thickness" when isResource => "Value",
                "Double" when isDoubleResource => "Value",
                _ => null
            };

            if (propertyName is null)
            {
                throw new WclException(
                    $"Inline text content is not supported for '{element.Name.LocalName}'.",
                    location);
            }

            if (properties.Any(property => property.Name == propertyName))
            {
                throw new WclException(
                    $"Specify either the '{propertyName}' attribute or inline text, not both.",
                    location);
            }

            properties.Add(new WclProperty(
                propertyName,
                string.Empty,
                inlineText,
                location));
        }

        WclStyleDefinition? styleDefinition = null;
        if (isResource && element.Name.LocalName == "Style")
        {
            if (!string.Equals(element.Name.NamespaceName, PresentationNamespace, StringComparison.Ordinal))
                throw new WclException("Style must use the WCL presentation namespace.", location);
            var targetTypeProperty = properties.SingleOrDefault(property => property.Name == "TargetType")
                ?? throw new WclException("Style requires a TargetType attribute.", location);
            if (properties.Any(property => property.Name != "TargetType"))
                throw new WclException("Style supports only the TargetType attribute in this subset.", properties.First(property => property.Name != "TargetType").Source);
            if (events.Count != 0 || propertyElements.Count != 0 || string.IsNullOrWhiteSpace(targetTypeProperty.Value))
                throw new WclException("Style attributes and property elements are not supported in this subset.", location);
            var setters = new List<WclStyleSetterDefinition>();
            var seenProperties = new HashSet<string>(StringComparer.Ordinal);
            foreach (var setter in children)
            {
                if (setter.NamespaceUri != PresentationNamespace || setter.TypeName != "Setter" ||
                    setter.Children.Count != 0 || setter.PropertyElements.Count != 0 || setter.Events.Count != 0)
                    throw new WclException("Style may contain only empty Setter elements.", setter.Source);
                var property = setter.FindProperty("Property") ?? throw new WclException("Style Setter requires Property.", setter.Source);
                var value = setter.FindProperty("Value") ?? throw new WclException("Style Setter requires Value.", setter.Source);
                if (setter.Properties.Count != 2)
                    throw new WclException("Style Setter supports only Property and Value attributes.", setter.Source);
                if (string.IsNullOrWhiteSpace(property.Value) || string.IsNullOrWhiteSpace(value.Value))
                    throw new WclException("Style Setter Property and Value must be non-empty.", setter.Source);
                if (value.StaticResourceReference is not null || value.DynamicResourceReference is not null ||
                    value.BindingReference is not null || value.TemplateBindingReference is not null)
                    throw new WclException("Style Setter values must be literals in this WCL subset.", value.Source);
                if (!seenProperties.Add(property.Value))
                    throw new WclException($"Style contains duplicate Setter for '{property.Value}'.", setter.Source);
                setters.Add(new WclStyleSetterDefinition(property.Value, value.Value, setter.Source));
            }
            styleDefinition = new WclStyleDefinition(targetTypeProperty.Value.Trim(), setters, location);
        }

        return new WclElement(
            element.Name.LocalName,
            element.Name.NamespaceName,
            name,
            properties,
            events,
            children,
            location)
        {
            PropertyElements = propertyElements,
            VisualStateGroups = visualStateGroups,
            ResourceKey = resourceKey,
            StyleDefinition = styleDefinition
        };
    }


    private static WclVisualStateGroupsDefinition ParseVisualStateGroups(XElement propertyElement)
    {
        var source = GetLocation(propertyElement);
        EnsurePropertyElementHasNoAttributesOrText(propertyElement, "VisualStateManager.VisualStateGroups");
        var groups = new List<WclVisualStateGroupDefinition>();
        var groupNames = new HashSet<string>(StringComparer.Ordinal);
        var stateNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var groupElement in propertyElement.Elements())
        {
            EnsurePresentationElement(groupElement, "VisualStateGroup");
            if (groupElement.Name.LocalName != "VisualStateGroup")
                throw new WclException("VisualStateManager.VisualStateGroups may contain only VisualStateGroup elements.", GetLocation(groupElement));
            var groupName = ReadRequiredXamlName(groupElement, "VisualStateGroup");
            if (!groupNames.Add(groupName))
                throw new WclException($"Visual state group '{groupName}' is duplicated.", GetLocation(groupElement));

            var states = new List<WclVisualStateDefinition>();
            TimeSpan? generatedDuration = null;
            var transitionsSeen = false;
            foreach (var stateElement in groupElement.Elements())
            {
                EnsurePresentationElement(stateElement, "VisualState or VisualStateGroup.Transitions");
                if (stateElement.Name.LocalName == "VisualStateGroup.Transitions")
                {
                    if (transitionsSeen)
                        throw new WclException("VisualStateGroup.Transitions can be declared only once.", GetLocation(stateElement));
                    transitionsSeen = true;
                    EnsurePropertyElementHasNoAttributesOrText(stateElement, "VisualStateGroup.Transitions");
                    var transitions = stateElement.Elements().ToArray();
                    if (transitions.Length != 1 || transitions[0].Name.NamespaceName != PresentationNamespace || transitions[0].Name.LocalName != "VisualTransition")
                        throw new WclException("VisualStateGroup.Transitions supports exactly one VisualTransition in this subset.", GetLocation(stateElement));
                    var transition = transitions[0];
                    var durationAttribute = transition.Attribute("GeneratedDuration");
                    if (durationAttribute is null)
                        throw new WclException("VisualTransition requires GeneratedDuration in this subset.", GetLocation(transition));
                    if (transition.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration &&
                            (attribute.Name.NamespaceName.Length != 0 || attribute.Name.LocalName != "GeneratedDuration")) ||
                        transition.Elements().Any() || transition.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                        throw new WclException("VisualTransition supports only the GeneratedDuration attribute.", GetLocation(transition));
                    if (!TimeSpan.TryParse(durationAttribute.Value, CultureInfo.InvariantCulture, out var duration) || duration < TimeSpan.Zero || duration > TimeSpan.FromMinutes(1))
                        throw new WclException("VisualTransition.GeneratedDuration must be a non-negative TimeSpan no greater than one minute.", GetLocation(durationAttribute));
                    generatedDuration = duration;
                    continue;
                }
                if (stateElement.Name.LocalName != "VisualState")
                    throw new WclException("VisualStateGroup may contain only VisualState and VisualStateGroup.Transitions elements in this subset.", GetLocation(stateElement));
                var stateName = ReadRequiredXamlName(stateElement, "VisualState");
                if (!stateNames.Add(stateName))
                    throw new WclException($"Visual state '{stateName}' is duplicated in this template.", GetLocation(stateElement));

                var setters = new List<WclVisualStateSetterDefinition>();
                var setterTargets = new HashSet<string>(StringComparer.Ordinal);
                foreach (var setterCollection in stateElement.Elements())
                {
                    EnsurePresentationElement(setterCollection, "VisualState.Setters");
                    if (setterCollection.Name.LocalName != "VisualState.Setters")
                        throw new WclException("VisualState supports only the VisualState.Setters property element.", GetLocation(setterCollection));
                    EnsurePropertyElementHasNoAttributesOrText(setterCollection, "VisualState.Setters");
                    foreach (var setterElement in setterCollection.Elements())
                    {
                        EnsurePresentationElement(setterElement, "Setter");
                        if (setterElement.Name.LocalName != "Setter")
                            throw new WclException("VisualState.Setters may contain only Setter elements.", GetLocation(setterElement));
                        var target = ReadRequiredAttribute(setterElement, "Target");
                        var value = ReadSetterValueAttribute(setterElement);
                        foreach (var attribute in setterElement.Attributes())
                        {
                            if (attribute.IsNamespaceDeclaration) continue;
                            if (attribute.Name.NamespaceName.Length != 0 ||
                                attribute.Name.LocalName is not ("Target" or "Value"))
                                throw new WclException($"Setter attribute '{attribute.Name}' is not supported.", GetLocation(attribute));
                        }
                        if (setterElement.Elements().Any() ||
                            setterElement.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                            throw new WclException("Setter must be empty and specify Target and Value as attributes.", GetLocation(setterElement));
                        ValidateSetterTarget(target, GetLocation(setterElement));
                        if (!setterTargets.Add(target))
                            throw new WclException($"Visual-state Setter target '{target}' is duplicated in state '{stateName}'.", GetLocation(setterElement));
                        setters.Add(new WclVisualStateSetterDefinition(target, value, GetLocation(setterElement)));
                    }
                }
                if (stateElement.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
                    throw new WclException("VisualState cannot contain text.", GetLocation(stateElement));
                states.Add(new WclVisualStateDefinition(stateName, setters, GetLocation(stateElement)));
            }
            groups.Add(new WclVisualStateGroupDefinition(groupName, states, GetLocation(groupElement)) { GeneratedDuration = generatedDuration });
        }

        return new WclVisualStateGroupsDefinition(groups, source);
    }

    private static void EnsurePresentationElement(XElement element, string expected)
    {
        if (element.Name.NamespaceName != PresentationNamespace)
            throw new WclException($"'{expected}' must use the supported presentation namespace.", GetLocation(element));
    }

    private static void EnsurePropertyElementHasNoAttributesOrText(XElement element, string name)
    {
        if (element.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration))
            throw new WclException($"Attributes on '{name}' are not supported.", GetLocation(element));
        if (element.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
            throw new WclException($"Text inside '{name}' is not supported.", GetLocation(element));
    }

    private static string ReadRequiredXamlName(XElement element, string kind)
    {
        string? name = null;
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration) continue;
            if ((attribute.Name.NamespaceName == XamlLanguageNamespace && attribute.Name.LocalName == "Name") ||
                (attribute.Name.NamespaceName.Length == 0 && attribute.Name.LocalName == "Name"))
            {
                if (name is not null)
                    throw new WclException($"{kind} cannot declare its name more than once.", GetLocation(attribute));
                name = attribute.Value;
            }
            else
                throw new WclException($"Attribute '{attribute.Name}' is not supported on {kind}.", GetLocation(attribute));
        }
        if (string.IsNullOrWhiteSpace(name))
            throw new WclException($"{kind} must declare a non-empty x:Name.", GetLocation(element));
        return name;
    }

    private static string ReadRequiredAttribute(XElement element, string name)
    {
        var attribute = element.Attribute(name);
        if (attribute is null || string.IsNullOrWhiteSpace(attribute.Value))
            throw new WclException($"Setter requires a non-empty '{name}' attribute.", GetLocation(element));
        return attribute.Value.Trim();
    }

    private static string ReadSetterValueAttribute(XElement element)
    {
        var attribute = element.Attribute("Value");
        if (attribute is null)
            throw new WclException("Setter requires a 'Value' attribute.", GetLocation(element));

        var value = attribute.Value;
        if (value.StartsWith("{}", StringComparison.Ordinal))
            return value[2..];
        if (value.StartsWith("{", StringComparison.Ordinal))
            throw new WclException("Visual-state Setter values must be literals; markup extensions are not supported.", GetLocation(attribute));
        return value;
    }

    private static void ValidateSetterTarget(string target, WclSourceLocation source)
    {
        var separator = target.LastIndexOf('.');
        if (separator <= 0 || separator == target.Length - 1 ||
            target.IndexOf('.') != separator ||
            !IsIdentifier(target[..separator]) || !IsIdentifier(target[(separator + 1)..]))
            throw new WclException("Setter Target must use the form 'ElementName.PropertyName'.", source);
    }

    private static bool IsIdentifier(string value) =>
        value.Length > 0 && (char.IsLetter(value[0]) || value[0] == '_') &&
        value.Skip(1).All(character => char.IsLetterOrDigit(character) || character == '_');

    private static WclStaticResourceReference? ParseStaticResourceReference(
        string value,
        WclSourceLocation source)
    {
        var expression = value.Trim();
        const string prefix = "{StaticResource";
        if (!expression.StartsWith(prefix, StringComparison.Ordinal))
            return null;

        if (!expression.EndsWith("}", StringComparison.Ordinal))
            throw new WclException("StaticResource markup extension must end with '}'.", source);

        var body = expression[1..^1].Trim();
        const string extensionName = "StaticResource";
        if (!body.StartsWith(extensionName, StringComparison.Ordinal))
            return null;
        if (body.Length > extensionName.Length && !char.IsWhiteSpace(body[extensionName.Length]))
            return null;

        var key = body[extensionName.Length..].Trim();
        if (key.Length == 0 ||
            key.Any(char.IsWhiteSpace) ||
            key.Contains('{') ||
            key.Contains('}'))
        {
            throw new WclException(
                "StaticResource requires exactly one non-empty resource key.",
                source);
        }

        return new WclStaticResourceReference(key);
    }

    private static WclDynamicResourceReference? ParseDynamicResourceReference(
        string value,
        WclSourceLocation source)
    {
        var expression = value.Trim();
        const string prefix = "{DynamicResource";
        if (!expression.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        if (!expression.EndsWith("}", StringComparison.Ordinal))
            throw new WclException("DynamicResource markup extension must end with '}'.", source);

        var body = expression[1..^1].Trim();
        const string extensionName = "DynamicResource";
        if (body.Length > extensionName.Length && !char.IsWhiteSpace(body[extensionName.Length]))
            return null;
        var key = body[extensionName.Length..].Trim();
        if (key.Length == 0 || key.Any(char.IsWhiteSpace) || key.Contains('{') || key.Contains('}'))
            throw new WclException("DynamicResource requires exactly one non-empty resource key.", source);
        return new WclDynamicResourceReference(key);
    }

    private static WclBindingReference? ParseBindingReference(string value, WclSourceLocation source)
    {
        var expression = value.Trim();
        const string prefix = "{Binding";
        if (!expression.StartsWith(prefix, StringComparison.Ordinal)) return null;
        if (expression.Length > prefix.Length && !char.IsWhiteSpace(expression[prefix.Length]) && expression[prefix.Length] != '}') return null;
        if (!expression.EndsWith("}", StringComparison.Ordinal))
            throw new WclException("Binding markup extension must end with '}'.", source);

        var body = expression[1..^1].Trim()["Binding".Length..].Trim();
        var parts = SplitBindingArguments(body);
        if (parts.Count == 0)
            throw new WclException("Binding markup extension contains malformed nested options.", source);
        var path = parts[0].Trim();
        if (!IsBindingPath(path))
            throw new WclException("Binding supports dot-separated public property paths (for example {Binding Customer.Name}).", source);

        string? elementName = null;
        string? ancestorType = null;
        var mode = WclBindingMode.OneWay;
        var modeSpecified = false;
        string? fallbackValue = null;
        var hasFallbackValue = false;
        string? targetNullValue = null;
        var hasTargetNullValue = false;
        var ancestorLevel = 1;
        foreach (var part in parts.Skip(1))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0) throw new WclException("Binding options must use Name=Value syntax.", source);
            var key = part[..separator].Trim();
            var option = part[(separator + 1)..].Trim();
            if (key == "Mode" && !modeSpecified && option is "OneTime" or "OneWay" or "TwoWay")
            {
                mode = option switch
                {
                    "OneTime" => WclBindingMode.OneTime,
                    "TwoWay" => WclBindingMode.TwoWay,
                    _ => WclBindingMode.OneWay
                };
                modeSpecified = true;
            }
            else if (key == "FallbackValue" && !hasFallbackValue && IsBindingScalar(option))
            {
                fallbackValue = option == "{x:Null}" ? null : option;
                hasFallbackValue = true;
            }
            else if (key == "TargetNullValue" && !hasTargetNullValue && IsBindingScalar(option))
            {
                targetNullValue = option == "{x:Null}" ? null : option;
                hasTargetNullValue = true;
            }
            else if (key == "ElementName" && elementName is null && IsSimpleIdentifier(option))
                elementName = option;
            else if (key == "RelativeSource" && ancestorType is null &&
                     option.StartsWith("{RelativeSource", StringComparison.Ordinal) && option.EndsWith("}", StringComparison.Ordinal))
            {
                var relativeBody = option[1..^1].Trim()["RelativeSource".Length..].Trim();
                var relativeParts = SplitBindingArguments(relativeBody);
                if (relativeParts.Count == 0 || relativeParts[0].Trim() != "FindAncestor")
                    throw new WclException("RelativeSource supports only FindAncestor.", source);
                foreach (var relativePart in relativeParts.Skip(1))
                {
                    var relativeSeparator = relativePart.IndexOf('=');
                    if (relativeSeparator <= 0) throw new WclException("RelativeSource options must use Name=Value syntax.", source);
                    var relativeKey = relativePart[..relativeSeparator].Trim();
                    var relativeValue = relativePart[(relativeSeparator + 1)..].Trim();
                    if (relativeKey == "AncestorType" && ancestorType is null && IsSimpleTypeName(relativeValue))
                        ancestorType = relativeValue;
                    else if (relativeKey == "AncestorLevel" && int.TryParse(relativeValue, out var parsedLevel) && parsedLevel > 0)
                        ancestorLevel = parsedLevel;
                    else throw new WclException($"Unsupported RelativeSource option '{relativeKey}'.", source);
                }
                if (ancestorType is null) throw new WclException("RelativeSource FindAncestor requires AncestorType.", source);
            }
            else throw new WclException($"Unsupported or duplicate Binding option '{key}'.", source);
        }
        if (elementName is not null && ancestorType is not null)
            throw new WclException("Binding cannot combine ElementName and RelativeSource.", source);
        return new WclBindingReference(path) { Mode = mode, ElementName = elementName, AncestorType = ancestorType, AncestorLevel = ancestorLevel, FallbackValue = fallbackValue, HasFallbackValue = hasFallbackValue, TargetNullValue = targetNullValue, HasTargetNullValue = hasTargetNullValue };
    }

    private static bool IsBindingScalar(string value) =>
        value == "{x:Null}" || (value.Length > 0 && !value.Contains('{') && !value.Contains('}') &&
        !value.StartsWith('=') && !value.EndsWith('='));

    private static List<string> SplitBindingArguments(string value)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '{') depth++;
            else if (value[index] == '}') depth--;
            else if (value[index] == ',' && depth == 0)
            { result.Add(value[start..index].Trim()); start = index + 1; }
            if (depth < 0) return new List<string>();
        }
        if (depth != 0) return new List<string>();
        result.Add(value[start..].Trim());
        return result;
    }

    private static bool IsBindingPath(string path) =>
        !string.IsNullOrEmpty(path) && !path.Any(char.IsWhiteSpace) && !path.Contains('[') && !path.Contains(']') &&
        path.Split('.').All(IsSimpleIdentifier);

    private static bool IsSimpleIdentifier(string value) =>
        value.Length > 0 && (char.IsLetter(value[0]) || value[0] == '_') &&
        value.Skip(1).All(character => char.IsLetterOrDigit(character) || character == '_');

    private static bool IsSimpleTypeName(string value) =>
        value.Length > 0 && value.Split('.').All(IsSimpleIdentifier);

    private static WclTemplateBindingReference? ParseTemplateBindingReference(string value, WclSourceLocation source)
    {
        var expression = value.Trim();
        const string prefix = "{TemplateBinding";
        if (!expression.StartsWith(prefix, StringComparison.Ordinal)) return null;
        if (expression.Length > prefix.Length && !char.IsWhiteSpace(expression[prefix.Length]) && expression[prefix.Length] != '}') return null;
        if (!expression.EndsWith("}", StringComparison.Ordinal))
            throw new WclException("TemplateBinding markup extension must end with '}'.", source);
        var path = expression[1..^1].Trim()["TemplateBinding".Length..].Trim();
        if (path.Length == 0 || path.Any(char.IsWhiteSpace) || path.Contains('{') || path.Contains('}') ||
            path.Split('.').Any(segment => segment.Length == 0 ||
                !(char.IsLetter(segment[0]) || segment[0] == '_') ||
                segment.Skip(1).Any(c => !(char.IsLetterOrDigit(c) || c == '_'))))
            throw new WclException("TemplateBinding supports a simple property path (for example {TemplateBinding Content} or {TemplateBinding AutomationProperties.Name}).", source);
        return new WclTemplateBindingReference(path);
    }

    private static WclSourceLocation GetLocation(XObject node)
    {
        if (node is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
            return new WclSourceLocation(lineInfo.LineNumber, lineInfo.LinePosition);

        return WclSourceLocation.Unknown;
    }
}
