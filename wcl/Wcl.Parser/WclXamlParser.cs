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
    private static readonly HashSet<string> EventAttributes =
        new(StringComparer.Ordinal) { "Click", "TextChanged" };

    public static WclDocument ParseFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        var source = File.ReadAllText(fullPath);
        return Parse(source, fullPath);
    }

    public static WclDocument Parse(string source, string sourcePath = "<memory>")
    {
        ArgumentNullException.ThrowIfNull(source);
        if (string.IsNullOrWhiteSpace(source))
            throw new WclException("XAML input is empty.", WclSourceLocation.Unknown);

        try
        {
            using var stringReader = new StringReader(source);
            using var xmlReader = XmlReader.Create(stringReader, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumDocumentCharacters,
                MaxCharactersFromEntities = 0,
                IgnoreComments = false,
                IgnoreWhitespace = false,
                CloseInput = true
            });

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

    private static WclElement ParseElement(XElement element)
    {
        var location = GetLocation(element);
        if (!string.Equals(
                element.Name.NamespaceName,
                PresentationNamespace,
                StringComparison.Ordinal))
        {
            throw new WclException(
                $"Element '{element.Name}' is outside the supported presentation namespace.",
                location);
        }

        string? name = null;
        var properties = new List<WclProperty>();
        var events = new List<WclEvent>();

        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
                continue;

            var attributeLocation = GetLocation(attribute);
            var namespaceUri = attribute.Name.NamespaceName;
            var localName = attribute.Name.LocalName;

            if (namespaceUri == XamlLanguageNamespace)
            {
                if (localName != "Name")
                {
                    throw new WclException(
                        $"XAML directive 'x:{localName}' is not supported by this WCL subset.",
                        attributeLocation);
                }

                if (name is not null)
                    throw new WclException("An element cannot declare x:Name more than once.", attributeLocation);

                name = attribute.Value;
                continue;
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
                    attributeLocation));
            }
        }

        var children = element.Elements().Select(ParseElement).ToArray();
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

        return new WclElement(
            element.Name.LocalName,
            element.Name.NamespaceName,
            name,
            properties,
            events,
            children,
            location);
    }

    private static WclSourceLocation GetLocation(XObject node)
    {
        if (node is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
            return new WclSourceLocation(lineInfo.LineNumber, lineInfo.LinePosition);

        return WclSourceLocation.Unknown;
    }
}
