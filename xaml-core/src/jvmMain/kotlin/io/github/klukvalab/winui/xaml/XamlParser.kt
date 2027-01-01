package io.github.klukvalab.winui.xaml

import org.w3c.dom.Attr
import org.w3c.dom.Element
import org.w3c.dom.Node
import org.xml.sax.InputSource
import org.xml.sax.SAXParseException
import org.xml.sax.helpers.DefaultHandler
import java.io.StringReader
import javax.xml.XMLConstants
import javax.xml.parsers.DocumentBuilderFactory

/**
 * Namespace-aware XML parser for XAML. DOCTYPE declarations and external
 * entity resolution are disabled to prevent local-file and network access.
 */
actual object XamlParser {
    private const val MAX_DOCUMENT_LENGTH = 16 * 1024 * 1024
    private const val MAX_ELEMENT_DEPTH = 512
    private val declarationAttribute = Regex("""([A-Za-z]+)\s*=\s*(['"])(.*?)\2""")

    actual fun parse(source: String): XamlDocument {
        if (source.isBlank()) throw XamlParseException("XAML input is empty")
        if (source.length > MAX_DOCUMENT_LENGTH) {
            throw XamlParseException("XAML input exceeds the supported size limit")
        }

        try {
            val factory = DocumentBuilderFactory.newInstance().apply {
                isNamespaceAware = true
                isXIncludeAware = false
                isExpandEntityReferences = false
                setFeature(XMLConstants.FEATURE_SECURE_PROCESSING, true)
                setFeature("http://apache.org/xml/features/disallow-doctype-decl", true)
                setFeature("http://xml.org/sax/features/external-general-entities", false)
                setFeature("http://xml.org/sax/features/external-parameter-entities", false)
                setFeature("http://apache.org/xml/features/nonvalidating/load-external-dtd", false)
                setAttribute(XMLConstants.ACCESS_EXTERNAL_DTD, "")
                setAttribute(XMLConstants.ACCESS_EXTERNAL_SCHEMA, "")
                setAttribute(
                    "http://www.oracle.com/xml/jaxp/properties/maxElementDepth",
                    MAX_ELEMENT_DEPTH.toString(),
                )
            }

            val builder = factory.newDocumentBuilder().apply {
                setErrorHandler(object : DefaultHandler() {
                    override fun error(exception: SAXParseException) = throw exception
                    override fun fatalError(exception: SAXParseException) = throw exception
                })
            }
            val dom = builder.parse(InputSource(StringReader(source)))
            val root = dom.documentElement ?: throw XamlParseException("XAML has no root element")

            return XamlDocument(root.toXamlElement(), parseDeclaration(source))
        } catch (exception: XamlParseException) {
            throw exception
        } catch (exception: Exception) {
            throw XamlParseException(
                "Unable to parse XAML: ${exception.message ?: exception::class.simpleName}",
                exception,
            )
        }
    }

    private fun Element.toXamlElement(): XamlElement {
        val convertedAttributes = buildList {
            val sourceAttributes = attributes
            for (index in 0 until sourceAttributes.length) {
                val attribute = sourceAttributes.item(index) as? Attr ?: continue
                add(attribute.toXamlAttribute())
            }
        }

        val convertedChildren = buildList {
            val sourceChildren = childNodes
            for (index in 0 until sourceChildren.length) {
                val child = sourceChildren.item(index)
                when (child.nodeType) {
                    Node.ELEMENT_NODE -> add((child as Element).toXamlElement())
                    Node.TEXT_NODE -> add(XamlText(child.nodeValue.orEmpty()))
                    Node.CDATA_SECTION_NODE -> add(XamlText(child.nodeValue.orEmpty(), true))
                    Node.COMMENT_NODE -> add(XamlComment(child.nodeValue.orEmpty()))
                    Node.PROCESSING_INSTRUCTION_NODE -> add(
                        XamlProcessingInstruction(child.nodeName, child.nodeValue.orEmpty()),
                    )
                }
            }
        }
        return XamlElement(toXamlName(), convertedAttributes, convertedChildren)
    }

    private fun Attr.toXamlAttribute() = XamlAttribute(toXamlName(), value)

    private fun Node.toXamlName() = XamlName(
        localName = localName ?: nodeName.substringAfter(':'),
        namespaceUri = namespaceURI.orEmpty(),
        prefix = prefix,
    )

    private fun parseDeclaration(source: String): XamlXmlDeclaration? {
        val raw = Regex("""^\s*<\?xml\s+([^?]+)\?>""")
            .find(source)?.groupValues?.getOrNull(1) ?: return null
        val values = declarationAttribute.findAll(raw).associate {
            it.groupValues[1] to it.groupValues[3]
        }
        return XamlXmlDeclaration(
            version = values["version"] ?: "1.0",
            encoding = values["encoding"],
            standalone = values["standalone"]?.let {
                when (it.lowercase()) {
                    "yes" -> true
                    "no" -> false
                    else -> null
                }
            },
        )
    }
}
