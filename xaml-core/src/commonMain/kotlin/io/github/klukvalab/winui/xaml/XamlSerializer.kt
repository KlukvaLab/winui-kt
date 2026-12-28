package io.github.klukvalab.winui.xaml

data class XamlSerializationOptions(
    val indent: String = "    ",
    val includeXmlDeclaration: Boolean? = null,
)

/**
 * Deterministic XAML writer. Element-only content is indented; mixed content
 * is emitted inline so text whitespace is not silently rewritten.
 */
object XamlSerializer {
    fun serialize(
        document: XamlDocument,
        options: XamlSerializationOptions = XamlSerializationOptions(),
    ): String = buildString {
        val includeDeclaration = options.includeXmlDeclaration ?: (document.xmlDeclaration != null)
        if (includeDeclaration) {
            val declaration = document.xmlDeclaration ?: XamlXmlDeclaration()
            append("<?xml version=\"")
            append(escapeAttribute(declaration.version))
            append('"')
            declaration.encoding?.let {
                append(" encoding=\"")
                append(escapeAttribute(it))
                append('"')
            }
            declaration.standalone?.let {
                append(" standalone=\"")
                append(if (it) "yes" else "no")
                append('"')
            }
            append("?>\n")
        }
        appendElement(document.root, 0, options)
    }

    private fun StringBuilder.appendElement(
        element: XamlElement,
        depth: Int,
        options: XamlSerializationOptions,
    ) {
        append(options.indent.repeat(depth))
        append('<')
        append(element.name.qualifiedName)
        val sortedAttributes = element.attributes.sortedWith(
            compareBy<XamlAttribute> {
                if (it.name.qualifiedName == "xmlns" || it.name.prefix == "xmlns") 0 else 1
            }.thenBy { it.name.qualifiedName },
        )
        sortedAttributes.forEach { attribute ->
            append(' ')
            append(attribute.name.qualifiedName)
            append("=\"")
            append(escapeAttribute(attribute.value))
            append('"')
        }

        if (element.children.isEmpty()) {
            append(" />")
            return
        }

        val hasSignificantText = element.children.any { it is XamlText && it.value.isNotBlank() }
        val hasElementChild = element.children.any { it is XamlElement }
        val prettyChildren = hasElementChild && !hasSignificantText
        append('>')

        if (prettyChildren) {
            element.children.filterNot { it is XamlText && it.value.isBlank() }.forEach { child ->
                append('\n')
                appendNode(child, depth + 1, options)
            }
            append('\n')
            append(options.indent.repeat(depth))
        } else {
            element.children.forEach { child -> appendNodeInline(child, depth, options) }
        }

        append("</")
        append(element.name.qualifiedName)
        append('>')
    }

    private fun StringBuilder.appendNode(node: XamlNode, depth: Int, options: XamlSerializationOptions) {
        when (node) {
            is XamlElement -> appendElement(node, depth, options)
            is XamlText -> appendText(node)
            is XamlComment -> {
                append(options.indent.repeat(depth))
                append("<!--")
                append(node.value)
                append("-->")
            }
            is XamlProcessingInstruction -> {
                append(options.indent.repeat(depth))
                append("<?")
                append(node.target)
                if (node.data.isNotBlank()) {
                    append(' ')
                    append(node.data)
                }
                append("?>")
            }
        }
    }

    private fun StringBuilder.appendNodeInline(node: XamlNode, depth: Int, options: XamlSerializationOptions) {
        when (node) {
            is XamlElement -> appendElement(node, depth, options)
            else -> appendNode(node, depth, options)
        }
    }

    private fun StringBuilder.appendText(text: XamlText) {
        if (text.isCData) {
            append("<![CDATA[")
            append(text.value.replace("]]>", "]]]]><![CDATA[>"))
            append("]]>")
        } else {
            append(escapeText(text.value))
        }
    }

    private fun escapeText(value: String): String = value
        .replace("&", "&amp;")
        .replace("<", "&lt;")
        .replace(">", "&gt;")

    private fun escapeAttribute(value: String): String = escapeText(value)
        .replace(34.toChar().toString(), "&quot;")
        .replace("\r", "&#xD;")
        .replace("\n", "&#xA;")
        .replace("\t", "&#x9;")
}
\n