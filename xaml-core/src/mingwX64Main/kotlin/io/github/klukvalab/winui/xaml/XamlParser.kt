package io.github.klukvalab.winui.xaml

private const val XML_NAMESPACE = "http://www.w3.org/XML/1998/namespace"
private const val XMLNS_NAMESPACE = "http://www.w3.org/2000/xmlns/"
private const val MAX_DOCUMENT_LENGTH = 16 * 1024 * 1024
private const val MAX_ELEMENT_DEPTH = 512

/**
 * Secure, dependency-free XML reader used by the Kotlin/Native target.
 * DTDs and custom entities are rejected; only built-in and numeric entities
 * are accepted, so parsing cannot resolve external resources.
 */
actual object XamlParser {
    actual fun parse(source: String): XamlDocument {
        if (source.isBlank()) throw XamlParseException("XAML input is empty")
        if (source.length > MAX_DOCUMENT_LENGTH) {
            throw XamlParseException("XAML input exceeds the supported size limit")
        }
        return try {
            NativeXmlReader(source).parse()
        } catch (exception: XamlParseException) {
            throw exception
        } catch (exception: Exception) {
            throw XamlParseException("Unable to parse XAML: " + (exception.message ?: "invalid XML"), exception)
        }
    }
}

private class NativeXmlReader(source: String) {
    private val input = source.removePrefix("\uFEFF")
        .replace("\r\n", "\n")
        .replace('\r', '\n')
    private var position = 0

    fun parse(): XamlDocument {
        skipWhitespace()
        val declaration = parseXmlDeclaration()
        skipMiscellaneous()
        if (atEnd()) fail("XAML has no root element")
        if (startsWith("<!DOCTYPE", ignoreCase = true)) fail("DOCTYPE declarations are not allowed")
        val root = parseElement(emptyMap(), 0)
        skipMiscellaneous()
        if (!atEnd()) fail("Unexpected content after the root element")
        return XamlDocument(root, declaration)
    }

    private fun parseXmlDeclaration(): XamlXmlDeclaration? {
        if (!startsWith("<?xml") || !peekAfter("<?xml").let { it == null || it.isWhitespace() || it == '?' }) {
            return null
        }
        position += 5
        val end = input.indexOf("?>", position)
        if (end < 0) fail("Unterminated XML declaration")
        val raw = input.substring(position, end)
        position = end + 2
        val values = Regex("""([A-Za-z]+)\s*=\s*(['"])(.*?)\2""")
            .findAll(raw)
            .associate { it.groupValues[1] to it.groupValues[3] }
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

    private fun skipMiscellaneous() {
        while (true) {
            skipWhitespace()
            when {
                startsWith("<!--") -> parseComment()
                startsWith("<?") -> parseProcessingInstruction()
                startsWith("<!DOCTYPE", ignoreCase = true) -> fail("DOCTYPE declarations are not allowed")
                startsWith("<!") -> fail("Unsupported XML declaration")
                else -> return
            }
        }
    }

    private fun parseElement(parentNamespaces: Map<String, String>, depth: Int): XamlElement {
        if (depth >= MAX_ELEMENT_DEPTH) fail("XML element nesting is too deep")
        expect("<")
        if (startsWith("/") || startsWith("!") || startsWith("?")) fail("Expected an element start tag")

        val rawElementName = readName()
        val rawAttributes = mutableListOf<RawAttribute>()
        val seenRawNames = mutableSetOf<String>()
        var selfClosing = false

        while (true) {
            skipWhitespace()
            when {
                startsWith("/>") -> {
                    position += 2
                    selfClosing = true
                    break
                }
                startsWith(">") -> {
                    position++
                    break
                }
                atEnd() -> fail("Unterminated start tag <$rawElementName>")
                else -> {
                    val name = readName()
                    if (!seenRawNames.add(name)) fail("Duplicate attribute '$name'")
                    skipWhitespace()
                    expect("=")
                    skipWhitespace()
                    if (atEnd() || (current() != '"' && current() != '\'')) {
                        fail("Attribute '$name' must have a quoted value")
                    }
                    val quote = current()
                    position++
                    val valueStart = position
                    while (!atEnd() && current() != quote) position++
                    if (atEnd()) fail("Unterminated value for attribute '$name'")
                    val value = decodeEntities(input.substring(valueStart, position))
                        .replace('\t', ' ')
                        .replace('\n', ' ')
                    position++
                    rawAttributes += RawAttribute(name, value)
                }
            }
        }

        val namespaces = parentNamespaces.toMutableMap()
        namespaces["xml"] = XML_NAMESPACE
        rawAttributes.forEach { attribute ->
            when {
                attribute.name == "xmlns" -> {
                    if (attribute.value == XML_NAMESPACE || attribute.value == XMLNS_NAMESPACE) {
                        fail("The XML and XMLNS namespaces cannot be the default namespace")
                    }
                    namespaces[""] = attribute.value
                }
                attribute.name.startsWith("xmlns:") -> {
                    val prefix = attribute.name.substringAfter(':')
                    if (prefix.isEmpty() || prefix == "xmlns" || prefix.contains(':')) {
                        fail("Invalid namespace declaration '" + attribute.name + "'")
                    }
                    if (prefix == "xml" && attribute.value != XML_NAMESPACE) {
                        fail("The xml prefix must use its reserved namespace")
                    }
                    if (prefix != "xml" && attribute.value == XML_NAMESPACE) {
                        fail("Only the xml prefix may use the XML namespace")
                    }
                    if (attribute.value == XMLNS_NAMESPACE) fail("The XMLNS namespace cannot be bound")
                    namespaces[prefix] = attribute.value
                }
            }
        }

        val elementName = resolveName(rawElementName, namespaces, isAttribute = false)
        val attributes = rawAttributes.map { raw ->
            val name = when {
                raw.name == "xmlns" -> XamlName("xmlns", XMLNS_NAMESPACE)
                raw.name.startsWith("xmlns:") -> XamlName(raw.name.substringAfter(':'), XMLNS_NAMESPACE, "xmlns")
                else -> resolveName(raw.name, namespaces, isAttribute = true)
            }
            XamlAttribute(name, raw.value)
        }
        val expandedNames = mutableSetOf<Pair<String, String>>()
        attributes.forEach { attribute ->
            val key = attribute.name.namespaceUri to attribute.name.localName
            if (!expandedNames.add(key)) {
                fail("Duplicate attribute '" + attribute.name.qualifiedName + "'")
            }
        }

        if (selfClosing) return XamlElement(elementName, attributes)

        val children = mutableListOf<XamlNode>()
        while (true) {
            if (atEnd()) fail("Unclosed element <$rawElementName>")
            when {
                startsWith("</") -> {
                    position += 2
                    val closingName = readName()
                    skipWhitespace()
                    expect(">")
                    if (closingName != rawElementName) {
                        fail("Closing element </$closingName> does not match <$rawElementName>")
                    }
                    break
                }
                startsWith("<!--") -> children += XamlComment(parseComment())
                startsWith("<![CDATA[") -> children += XamlText(parseCData(), isCData = true)
                startsWith("<?") -> children += parseProcessingInstruction()
                startsWith("<!DOCTYPE", ignoreCase = true) -> fail("DOCTYPE declarations are not allowed")
                startsWith("<!") -> fail("Unsupported XML declaration")
                startsWith("<") -> children += parseElement(namespaces, depth + 1)
                else -> {
                    val text = parseText()
                    if (text.isNotEmpty()) children += XamlText(text)
                }
            }
        }
        return XamlElement(elementName, attributes, children)
    }

    private fun resolveName(qualifiedName: String, namespaces: Map<String, String>, isAttribute: Boolean): XamlName {
        val colon = qualifiedName.indexOf(':')
        if (colon < 0) {
            return XamlName(qualifiedName, if (isAttribute) "" else namespaces[""].orEmpty())
        }
        if (colon == 0 || colon == qualifiedName.lastIndex || qualifiedName.indexOf(':', colon + 1) >= 0) {
            fail("Invalid qualified name '$qualifiedName'")
        }
        val prefix = qualifiedName.substring(0, colon)
        val localName = qualifiedName.substring(colon + 1)
        val namespaceUri = namespaces[prefix] ?: fail("Undeclared namespace prefix '$prefix'")
        if (namespaceUri.isEmpty()) fail("Namespace prefix '$prefix' is bound to an empty namespace")
        if (prefix == "xmlns") fail("The xmlns prefix is reserved for namespace declarations")
        return XamlName(localName, namespaceUri, prefix)
    }

    private fun parseComment(): String {
        expect("<!--")
        val end = input.indexOf("-->", position)
        if (end < 0) fail("Unterminated XML comment")
        val value = input.substring(position, end)
        if (value.contains("--") || value.endsWith("-")) fail("Invalid XML comment")
        position = end + 3
        return value
    }

    private fun parseCData(): String {
        expect("<![CDATA[")
        val end = input.indexOf("]]>", position)
        if (end < 0) fail("Unterminated CDATA section")
        val value = input.substring(position, end)
        position = end + 3
        return value
    }

    private fun parseProcessingInstruction(): XamlProcessingInstruction {
        expect("<?")
        val target = readName()
        if (target.equals("xml", ignoreCase = true)) {
            fail("XML declarations are only allowed at the beginning of a document")
        }
        val end = input.indexOf("?>", position)
        if (end < 0) fail("Unterminated processing instruction")
        val data = input.substring(position, end).trimStart()
        position = end + 2
        return XamlProcessingInstruction(target, data)
    }

    private fun parseText(): String {
        val start = position
        while (!atEnd() && current() != '<') position++
        val raw = input.substring(start, position)
        if (raw.contains("]]>")) fail("The sequence ']]>' is not allowed in normal text")
        return decodeEntities(raw)
    }

    private fun decodeEntities(value: String): String = buildString {
        var index = 0
        while (index < value.length) {
            if (value[index] != '&') {
                append(value[index])
                index++
                continue
            }
            val end = value.indexOf(';', index + 1)
            if (end < 0) fail("Unterminated XML entity reference")
            val entity = value.substring(index + 1, end)
            when (entity) {
                "amp" -> append('&')
                "lt" -> append('<')
                "gt" -> append('>')
                "quot" -> append('"')
                "apos" -> append('\'')
                else -> appendNumericEntity(entity)
            }
            index = end + 1
        }
    }

    private fun StringBuilder.appendNumericEntity(entity: String) {
        val codePoint = when {
            entity.startsWith("#x", ignoreCase = true) -> entity.substring(2).toIntOrNull(16)
            entity.startsWith("#") -> entity.substring(1).toIntOrNull()
            else -> null
        } ?: fail("Unknown or invalid XML entity '&$entity;'")

        val valid = codePoint == 0x9 || codePoint == 0xA || codePoint == 0xD ||
            codePoint in 0x20..0xD7FF || codePoint in 0xE000..0xFFFD ||
            codePoint in 0x10000..0x10FFFF
        if (!valid) fail("Invalid XML character reference '&$entity;'")

        if (codePoint <= 0xFFFF) {
            append(codePoint.toChar())
        } else {
            val adjusted = codePoint - 0x10000
            append((0xD800 + (adjusted shr 10)).toChar())
            append((0xDC00 + (adjusted and 0x3FF)).toChar())
        }
    }

    private fun readName(): String {
        if (atEnd() || !isNameStart(current())) fail("Expected an XML name")
        val start = position++
        while (!atEnd() && isNameCharacter(current())) position++
        return input.substring(start, position)
    }

    private fun isNameStart(char: Char): Boolean =
        char == '_' || char == ':' || char.isLetter() || char.code >= 0xC0

    private fun isNameCharacter(char: Char): Boolean =
        isNameStart(char) || char.isDigit() || char == '-' || char == '.' || char.code == 0xB7

    private fun skipWhitespace() {
        while (!atEnd() && current().isWhitespace()) position++
    }

    private fun expect(token: String) {
        if (!startsWith(token)) fail("Expected '$token'")
        position += token.length
    }

    private fun startsWith(token: String, ignoreCase: Boolean = false): Boolean =
        input.regionMatches(position, token, 0, token.length, ignoreCase)

    private fun peekAfter(token: String): Char? = input.getOrNull(position + token.length)
    private fun current(): Char = input[position]
    private fun atEnd(): Boolean = position >= input.length
    private fun fail(message: String): Nothing = throw XamlParseException("$message at offset $position")

    private data class RawAttribute(val name: String, val value: String)
}
\n