package io.github.klukvalab.winui.xaml

/**
 * A positional path through element children. Indices count only XamlElement
 * children; text, comments and processing instructions do not affect them.
 *
 * Paths are intended for short-lived editor selections. A later stable-node
 * identity layer can replace them without changing the document model.
 */
data class XamlElementPath(val indices: List<Int> = emptyList()) {
    init {
        require(indices.all { it >= 0 }) { "Element path indices must be non-negative" }
    }

    fun child(index: Int): XamlElementPath = copy(indices = indices + index)
}

/**
 * Immutable editing operations used by the Visual Tree and Property Inspector.
 * Each operation returns a new document and leaves the original tree untouched.
 */
object XamlTreeEditor {
    fun elementAt(document: XamlDocument, path: XamlElementPath): XamlElement =
        findElement(document.root, path.indices, depth = 0)

    fun setAttribute(
        document: XamlDocument,
        path: XamlElementPath,
        attribute: XamlAttribute,
    ): XamlDocument = updateElement(document.root, path.indices, depth = 0) { element ->
        val existingIndex = element.attributes.indexOfFirst {
            it.name.localName == attribute.name.localName &&
                it.name.namespaceUri == attribute.name.namespaceUri
        }
        val updatedAttributes = element.attributes.toMutableList()
        if (existingIndex >= 0) {
            updatedAttributes[existingIndex] = attribute
        } else {
            updatedAttributes.add(attribute)
        }
        element.copy(attributes = updatedAttributes)
    }.let { document.copy(root = it) }

    fun removeAttribute(
        document: XamlDocument,
        path: XamlElementPath,
        name: XamlName,
    ): XamlDocument = updateElement(document.root, path.indices, depth = 0) { element ->
        element.copy(
            attributes = element.attributes.filterNot {
                it.name.localName == name.localName &&
                    it.name.namespaceUri == name.namespaceUri
            },
        )
    }.let { document.copy(root = it) }

    fun insertElement(
        document: XamlDocument,
        parentPath: XamlElementPath,
        elementIndex: Int,
        element: XamlElement,
    ): XamlDocument = updateElement(document.root, parentPath.indices, depth = 0) { parent ->
        val elementPositions = parent.children.withIndex().filter { it.value is XamlElement }
        require(elementIndex in 0..elementPositions.size) {
            "Element insertion index $elementIndex is outside 0..${elementPositions.size}"
        }
        val rawIndex = elementPositions.getOrNull(elementIndex)?.index ?: parent.children.size
        val updatedChildren = parent.children.toMutableList().apply {
            add(rawIndex, element)
        }
        parent.copy(children = updatedChildren)
    }.let { document.copy(root = it) }

    fun removeElement(
        document: XamlDocument,
        parentPath: XamlElementPath,
        elementIndex: Int,
    ): XamlDocument = updateElement(document.root, parentPath.indices, depth = 0) { parent ->
        val elementPositions = parent.children.withIndex().filter { it.value is XamlElement }
        val rawIndex = elementPositions.getOrNull(elementIndex)?.index
            ?: throw IllegalArgumentException("No element child at index $elementIndex")
        val updatedChildren = parent.children.toMutableList().apply {
            removeAt(rawIndex)
            if (none { it is XamlElement }) {
                removeAll { it is XamlText && it.value.isBlank() }
            }
        }
        parent.copy(children = updatedChildren)
    }.let { document.copy(root = it) }

    private fun findElement(
        current: XamlElement,
        path: List<Int>,
        depth: Int,
    ): XamlElement {
        if (depth == path.size) return current
        val child = elementChildAt(current, path[depth])
        return findElement(child, path, depth + 1)
    }

    private fun updateElement(
        current: XamlElement,
        path: List<Int>,
        depth: Int,
        transform: (XamlElement) -> XamlElement,
    ): XamlElement {
        if (depth == path.size) return transform(current)

        val targetIndex = path[depth]
        val rawIndex = current.children.withIndex()
            .filter { it.value is XamlElement }
            .getOrNull(targetIndex)
            ?.index
            ?: throw IllegalArgumentException("No element child at index $targetIndex")

        val target = current.children[rawIndex] as XamlElement
        val updatedTarget = updateElement(target, path, depth + 1, transform)
        val updatedChildren = current.children.toMutableList().apply {
            this[rawIndex] = updatedTarget
        }
        return current.copy(children = updatedChildren)
    }

    private fun elementChildAt(parent: XamlElement, index: Int): XamlElement =
        parent.children.filterIsInstance<XamlElement>().getOrNull(index)
            ?: throw IllegalArgumentException("No element child at index $index")
}
\n