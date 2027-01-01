package io.github.klukvalab.winui.xaml

/**
 * A positional view of an element's current location. Indices count only
 * XamlElement children; text, comments and processing instructions do not
 * affect them. Use [XamlElementId] for persistent editor selection because
 * paths change when siblings are inserted or removed.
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

    /** Returns the current element for an identity, or null when that node was removed. */
    fun elementById(document: XamlDocument, id: XamlElementId): XamlElement? =
        findElementById(document.root, id)

    /** Resolves a stable identity to its current positional path. */
    fun pathOf(document: XamlDocument, id: XamlElementId): XamlElementPath? =
        findPath(document.root, id, XamlElementPath())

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
    ): XamlDocument {
        val documentIds = collectElementIds(document.root)
        val insertedIds = collectElementIds(element)
        require(documentIds.none(insertedIds::contains)) {
            "The inserted subtree reuses an XAML element identity already present in the document"
        }

        return updateElement(document.root, parentPath.indices, depth = 0) { parent ->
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
    }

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

    /**
     * Moves an element subtree without changing any node identities. The
     * destination index is measured in the destination parent's children after
     * the source node has been removed. The destination path is resolved before
     * the move and follows its parent by identity if the source removal shifts it.
     */
    fun moveElement(
        document: XamlDocument,
        sourcePath: XamlElementPath,
        destinationParentPath: XamlElementPath,
        destinationIndex: Int,
    ): XamlDocument {
        require(sourcePath.indices.isNotEmpty()) { "The document root cannot be moved" }

        val source = elementAt(document, sourcePath)
        val destinationParentId = elementAt(document, destinationParentPath).id
        require(findElementById(source, destinationParentId) == null) {
            "An element cannot be moved into its own subtree"
        }

        val sourceParentPath = XamlElementPath(sourcePath.indices.dropLast(1))
        val withoutSource = removeElement(
            document,
            sourceParentPath,
            sourcePath.indices.last(),
        )
        val updatedDestinationPath = pathOf(withoutSource, destinationParentId)
            ?: error("The destination parent disappeared while moving an element")
        return insertElement(withoutSource, updatedDestinationPath, destinationIndex, source)
    }

    /**
     * Replaces the element at [path] while retaining the replaced node's ID.
     * Descendant IDs supplied by [replacement] are retained, but may not collide
     * with nodes outside the replaced subtree or repeat inside the replacement.
     */
    fun replaceElement(
        document: XamlDocument,
        path: XamlElementPath,
        replacement: XamlElement,
    ): XamlDocument {
        val existing = elementAt(document, path)
        val removedIds = collectElementIds(existing)
        val documentIds = collectElementIds(document.root)
        val remainingIds = documentIds - removedIds
        val normalizedReplacement = replacement.copy(id = existing.id)
        val replacementIds = collectElementIds(normalizedReplacement)
        require(remainingIds.none(replacementIds::contains)) {
            "The replacement subtree reuses an XAML element identity outside the replaced subtree"
        }

        return updateElement(document.root, path.indices, depth = 0) {
            normalizedReplacement
        }.let { document.copy(root = it) }
    }

    private fun findElementById(current: XamlElement, id: XamlElementId): XamlElement? {
        if (current.id == id) return current
        current.children.filterIsInstance<XamlElement>().forEach { child ->
            findElementById(child, id)?.let { return it }
        }
        return null
    }

    private fun findPath(
        current: XamlElement,
        id: XamlElementId,
        path: XamlElementPath,
    ): XamlElementPath? {
        if (current.id == id) return path
        var elementIndex = 0
        current.children.forEach { child ->
            if (child is XamlElement) {
                findPath(child, id, path.child(elementIndex))?.let { return it }
                elementIndex++
            }
        }
        return null
    }

    private fun collectElementIds(root: XamlElement): Set<XamlElementId> {
        val ids = mutableSetOf<XamlElementId>()
        fun collect(element: XamlElement) {
            require(ids.add(element.id)) {
                "The XAML tree contains duplicate element identities"
            }
            element.children.filterIsInstance<XamlElement>().forEach(::collect)
        }
        collect(root)
        return ids
    }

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
