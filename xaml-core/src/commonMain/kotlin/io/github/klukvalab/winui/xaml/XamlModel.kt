package io.github.klukvalab.winui.xaml

import kotlin.random.Random

/**
 * In-memory identity for one element node. It is intentionally not serialized:
 * reparsing a document creates a new editing session with fresh node identities.
 */
data class XamlElementId(val high: Long, val low: Long) {
    companion object {
        fun create(): XamlElementId = XamlElementId(
            high = Random.Default.nextLong(),
            low = Random.Default.nextLong(),
        )
    }
}

/** A qualified XML name; the original prefix is retained for serialization. */
data class XamlName(
    val localName: String,
    val namespaceUri: String = "",
    val prefix: String? = null,
) {
    init { require(localName.isNotBlank()) { "localName must not be blank" } }
    val qualifiedName: String
        get() = prefix?.takeIf(String::isNotBlank)?.let { "${it}:${localName}" } ?: localName
}

data class XamlAttribute(val name: XamlName, val value: String)

sealed interface XamlNode

data class XamlElement(
    val name: XamlName,
    val attributes: List<XamlAttribute> = emptyList(),
    val children: List<XamlNode> = emptyList(),
    /** Stable across immutable edits; a newly constructed element receives a fresh identity. */
    val id: XamlElementId = XamlElementId.create(),
) : XamlNode {
    fun attribute(localName: String, namespaceUri: String = ""): XamlAttribute? =
        attributes.firstOrNull {
            it.name.localName == localName && it.name.namespaceUri == namespaceUri
        }

    fun childrenNamed(localName: String, namespaceUri: String? = null): List<XamlElement> =
        children.filterIsInstance<XamlElement>().filter {
            it.name.localName == localName &&
                (namespaceUri == null || it.name.namespaceUri == namespaceUri)
        }
}

data class XamlText(val value: String, val isCData: Boolean = false) : XamlNode
data class XamlComment(val value: String) : XamlNode
data class XamlProcessingInstruction(val target: String, val data: String) : XamlNode

data class XamlXmlDeclaration(
    val version: String = "1.0",
    val encoding: String? = "UTF-8",
    val standalone: Boolean? = null,
)

data class XamlDocument(
    val root: XamlElement,
    val xmlDeclaration: XamlXmlDeclaration? = null,
)

class XamlParseException(message: String, cause: Throwable? = null) :
    IllegalArgumentException(message, cause)
