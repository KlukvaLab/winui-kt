package io.github.klukvalab.winui.designer

import io.github.klukvalab.winui.xaml.XamlAttribute
import io.github.klukvalab.winui.xaml.XamlDocument
import io.github.klukvalab.winui.xaml.XamlElement
import io.github.klukvalab.winui.xaml.XamlElementId
import io.github.klukvalab.winui.xaml.XamlElementPath
import io.github.klukvalab.winui.xaml.XamlName
import io.github.klukvalab.winui.xaml.XamlParser
import io.github.klukvalab.winui.xaml.XamlSerializer
import io.github.klukvalab.winui.xaml.XamlTreeEditor

private const val PRESENTATION_NAMESPACE =
    "http://schemas.microsoft.com/winfx/2006/xaml/presentation"
private const val XAML_NAMESPACE =
    "http://schemas.microsoft.com/winfx/2006/xaml"
private const val XMLNS_NAMESPACE =
    "http://www.w3.org/2000/xmlns/"

val DESIGNER_COMPONENTS = listOf(
    "Window", "Grid", "StackPanel", "Border", "TextBlock", "Button",
)

data class DesignerTreeEntry(
    val nodeId: XamlElementId,
    val path: XamlElementPath,
    val localName: String,
    val depth: Int,
    val isSelected: Boolean,
)

/** Platform-independent editor state. All document edits use XamlTreeEditor. */
class DesignerSession {
    private data class Snapshot(
        val document: XamlDocument,
        val selectedNodeId: XamlElementId,
    )

    private data class HistoryEntry(
        val before: Snapshot,
        val after: Snapshot,
    )

    private val undoHistory = mutableListOf<HistoryEntry>()
    private val redoHistory = mutableListOf<HistoryEntry>()
    private var currentDocument: XamlDocument = XamlParser.parse(STARTER_XAML)
    private var nextGeneratedName = 1
    private var selectedNodeIdValue: XamlElementId =
        XamlTreeEditor.elementAt(currentDocument, XamlElementPath(listOf(0, 0))).id

    /** Current path for tree rendering and positional editing APIs. */
    val selectedPath: XamlElementPath
        get() = XamlTreeEditor.pathOf(currentDocument, selectedNodeIdValue)
            ?: error("The selected XAML element no longer exists in the current document")

    val selectedNodeId: XamlElementId
        get() = selectedNodeIdValue

    val canUndo: Boolean
        get() = undoHistory.isNotEmpty()

    val canRedo: Boolean
        get() = redoHistory.isNotEmpty()

    val document: XamlDocument
        get() = currentDocument

    val selectedElement: XamlElement
        get() = XamlTreeEditor.elementById(currentDocument, selectedNodeIdValue)
            ?: error("The selected XAML element no longer exists in the current document")

    val selectedType: String
        get() = selectedElement.name.localName

    val valuePropertyName: String
        get() = when (selectedType) {
            "TextBlock" -> "Text"
            "Button" -> "Content"
            else -> "Tag"
        }

    fun select(path: XamlElementPath) {
        selectedNodeIdValue = XamlTreeEditor.elementAt(currentDocument, path).id
    }

    fun select(nodeId: XamlElementId) {
        require(XamlTreeEditor.elementById(currentDocument, nodeId) != null) {
            "No XAML element exists with identity $nodeId"
        }
        selectedNodeIdValue = nodeId
    }

    fun loadXaml(source: String) {
        // Parse before replacing state so malformed input leaves the last good
        // document and current selection intact.
        val parsed = XamlParser.parse(source)
        currentDocument = parsed
        selectedNodeIdValue = parsed.root.children.filterIsInstance<XamlElement>().firstOrNull()?.id
            ?: parsed.root.id
        clearHistory()
    }

    fun selectedName(): String =
        selectedElement.attribute("Name", XAML_NAMESPACE)?.value.orEmpty()

    fun selectedValue(): String =
        selectedElement.attribute(valuePropertyName)?.value.orEmpty()

    fun addElement(localName: String) = edit {
        require(localName in DESIGNER_COMPONENTS && localName != "Window") {
            "Unsupported child component: $localName"
        }

        var parentPath = selectedPath
        var parent = XamlTreeEditor.elementAt(currentDocument, parentPath)

        if (!isContainer(parent) || (parent.name.localName == "Border" &&
                parent.children.any { it is XamlElement })
        ) {
            require(parentPath.indices.isNotEmpty()) { "The document root cannot accept this component." }
            parentPath = XamlElementPath(parentPath.indices.dropLast(1))
            parent = XamlTreeEditor.elementAt(currentDocument, parentPath)
        }

        require(isContainer(parent)) {
            "Selected element ${parent.name.localName} cannot contain children."
        }
        require(parent.name.localName != "Border" || parent.children.none { it is XamlElement }) {
            "A Border can contain only one child element."
        }

        val insertionIndex = parent.children.count { it is XamlElement }
        val inserted = createElement(localName)
        currentDocument = XamlTreeEditor.insertElement(
            currentDocument, parentPath, insertionIndex, inserted,
        )
        selectedNodeIdValue = inserted.id
    }

    fun createNewWindow() {
        val parsed = XamlParser.parse(
            """<Window xmlns="$PRESENTATION_NAMESPACE" xmlns:x="$XAML_NAMESPACE" Title="Untitled - winui-kt"><Grid /></Window>""",
        )
        currentDocument = parsed
        selectedNodeIdValue = currentDocument.root.children.filterIsInstance<XamlElement>().first().id
        clearHistory()
    }

    fun applyProperties(name: String, value: String) = edit {
        val xamlPrefix = ensureNamespacePrefix(XAML_NAMESPACE, "x", allowDefault = false)
        val xamlName = XamlName("Name", XAML_NAMESPACE, xamlPrefix)
        val cleanName = name.trim()
        currentDocument = if (cleanName.isEmpty()) {
            XamlTreeEditor.removeAttribute(currentDocument, selectedPath, xamlName)
        } else {
            XamlTreeEditor.setAttribute(
                currentDocument, selectedPath, XamlAttribute(xamlName, cleanName),
            )
        }

        val valueName = XamlName(valuePropertyName)
        currentDocument = if (value.isEmpty()) {
            XamlTreeEditor.removeAttribute(currentDocument, selectedPath, valueName)
        } else {
            XamlTreeEditor.setAttribute(
                currentDocument, selectedPath, XamlAttribute(valueName, value),
            )
        }
    }

    fun deleteSelected(): Boolean {
        val currentPath = selectedPath
        if (currentPath.indices.isEmpty()) return false
        edit {
            val parentPath = XamlElementPath(currentPath.indices.dropLast(1))
            val parentId = XamlTreeEditor.elementAt(currentDocument, parentPath).id
            currentDocument = XamlTreeEditor.removeElement(
                currentDocument, parentPath, currentPath.indices.last(),
            )
            selectedNodeIdValue = parentId
        }
        return true
    }

    /** Moves the selected subtree to an explicit child index of another container. */
    fun moveSelected(destinationParentId: XamlElementId, destinationIndex: Int) = edit {
        moveNode(selectedNodeIdValue, destinationParentId, destinationIndex)
    }

    /** Whether [sourceNodeId] can be appended to [destinationParentId]. */
    fun canMoveNodeInto(sourceNodeId: XamlElementId, destinationParentId: XamlElementId): Boolean {
        val sourcePath = XamlTreeEditor.pathOf(currentDocument, sourceNodeId) ?: return false
        if (sourcePath.indices.isEmpty()) return false
        val source = XamlTreeEditor.elementAt(currentDocument, sourcePath)
        if (source.name.localName == "Window") return false

        val destinationPath = XamlTreeEditor.pathOf(currentDocument, destinationParentId) ?: return false
        val destination = XamlTreeEditor.elementAt(currentDocument, destinationPath)
        if (!isContainer(destination)) return false
        if (destination.name.localName == "Window" && destinationPath.indices.isNotEmpty()) return false

        val sourceParentPath = XamlElementPath(sourcePath.indices.dropLast(1))
        val sourceParentId = XamlTreeEditor.elementAt(currentDocument, sourceParentPath).id
        if (sourceParentId == destinationParentId) return false
        val destinationChildCount = destination.children.filterIsInstance<XamlElement>().size
        if (destination.name.localName == "Border" && destinationChildCount >= 1) return false

        return try {
            validateKnownStructure(source, isRoot = false)
            val movedDocument = XamlTreeEditor.moveElement(
                currentDocument,
                sourcePath,
                destinationPath,
                destinationChildCount,
            )
            val movedSource = XamlTreeEditor.elementById(movedDocument, sourceNodeId)
                ?: error("The moved source element disappeared")
            validateKnownStructure(movedSource, isRoot = false)
            val movedDestination = XamlTreeEditor.elementById(movedDocument, destinationParentId)
                ?: error("The destination element disappeared")
            validateKnownStructure(movedDestination, isRoot = destinationPath.indices.isEmpty())
            true
        } catch (_: IllegalArgumentException) {
            false
        }
    }

    /** Appends a node to another container and selects the moved node. */
    fun moveNodeInto(sourceNodeId: XamlElementId, destinationParentId: XamlElementId) = edit {
        require(canMoveNodeInto(sourceNodeId, destinationParentId)) {
            "The selected element cannot be moved into that container."
        }
        val sourcePath = XamlTreeEditor.pathOf(currentDocument, sourceNodeId)
            ?: throw IllegalArgumentException("No source element exists with identity $sourceNodeId")
        val destinationPath = XamlTreeEditor.pathOf(currentDocument, destinationParentId)
            ?: throw IllegalArgumentException("No destination element exists with identity $destinationParentId")
        val destination = XamlTreeEditor.elementAt(currentDocument, destinationPath)
        val destinationIndex = destination.children.filterIsInstance<XamlElement>().size

        moveNode(sourceNodeId, destinationParentId, destinationIndex)
    }

    /** Replaces the selected node while retaining its identity and selection. */
    fun replaceSelected(replacement: XamlElement) = edit {
        validateReplacement(selectedPath, replacement)
        currentDocument = XamlTreeEditor.replaceElement(currentDocument, selectedPath, replacement)
    }

    private fun moveNode(
        sourceNodeId: XamlElementId,
        destinationParentId: XamlElementId,
        destinationIndex: Int,
    ) {
        val sourcePath = XamlTreeEditor.pathOf(currentDocument, sourceNodeId)
            ?: throw IllegalArgumentException("No source element exists with identity $sourceNodeId")
        require(sourcePath.indices.isNotEmpty()) { "The document root cannot be moved" }
        val source = XamlTreeEditor.elementAt(currentDocument, sourcePath)
        require(source.name.localName != "Window") { "A Window must remain the document root" }
        val destinationPath = XamlTreeEditor.pathOf(currentDocument, destinationParentId)
            ?: throw IllegalArgumentException("No destination element exists with identity $destinationParentId")
        val destinationBeforeMove = XamlTreeEditor.elementAt(currentDocument, destinationPath)
        require(isContainer(destinationBeforeMove)) {
            "${destinationBeforeMove.name.localName} cannot contain child elements."
        }
        val movedDocument = XamlTreeEditor.moveElement(
            currentDocument,
            sourcePath,
            destinationPath,
            destinationIndex,
        )
        val destination = XamlTreeEditor.elementById(movedDocument, destinationParentId)
            ?: error("The destination element disappeared after moving the selected node")
        validateKnownStructure(source, isRoot = false)
        validateKnownStructure(destination, isRoot = destinationPath.indices.isEmpty())
        currentDocument = movedDocument
        selectedNodeIdValue = sourceNodeId
    }

    private fun validateReplacement(path: XamlElementPath, replacement: XamlElement) {
        val isRoot = path.indices.isEmpty()
        require(if (isRoot) replacement.name.localName == "Window" else
            replacement.name.localName in DESIGNER_COMPONENTS && replacement.name.localName != "Window"
        ) {
            "Replacement element ${replacement.name.localName} is not valid at this location."
        }
        validateKnownStructure(replacement, isRoot)
    }

    private fun validateKnownStructure(element: XamlElement, isRoot: Boolean) {
        validateContainer(element, isRoot)
        if (element.name.localName in LEAF_COMPONENTS) {
            require(element.children.none { it is XamlElement }) {
                "${element.name.localName} cannot contain child elements."
            }
        }
        element.children.filterIsInstance<XamlElement>().forEach { child ->
            validateKnownStructure(child, isRoot = false)
        }
    }

    private fun validateContainer(element: XamlElement, isRoot: Boolean) {
        if (element.name.localName == "Window") {
            require(isRoot) { "A Window must remain the document root." }
        }
        if (element.name.localName == "Border") {
            require(element.children.count { it is XamlElement } <= 1) {
                "A Border can contain only one child element."
            }
        }
    }

    fun undo(): Boolean {
        if (undoHistory.isEmpty()) return false
        val entry = undoHistory.removeAt(undoHistory.lastIndex)
        redoHistory += entry
        restore(entry.before)
        return true
    }

    fun redo(): Boolean {
        if (redoHistory.isEmpty()) return false
        val entry = redoHistory.removeAt(redoHistory.lastIndex)
        undoHistory += entry
        restore(entry.after)
        return true
    }

    fun treeEntries(): List<DesignerTreeEntry> = buildList {
        fun append(element: XamlElement, path: XamlElementPath, depth: Int) {
            add(DesignerTreeEntry(element.id, path, element.name.localName, depth, element.id == selectedNodeIdValue))
            element.children.filterIsInstance<XamlElement>().forEachIndexed { index, child ->
                append(child, path.child(index), depth + 1)
            }
        }
        append(currentDocument.root, XamlElementPath(), 0)
    }

    fun toXaml(): String = XamlSerializer.serialize(currentDocument)

    private fun snapshot() = Snapshot(currentDocument, selectedNodeIdValue)

    private fun restore(snapshot: Snapshot) {
        currentDocument = snapshot.document
        selectedNodeIdValue = snapshot.selectedNodeId
    }

    private fun clearHistory() {
        undoHistory.clear()
        redoHistory.clear()
    }

    private inline fun edit(block: () -> Unit) {
        val before = snapshot()
        try {
            block()
        } catch (failure: Throwable) {
            restore(before)
            throw failure
        }

        val after = snapshot()
        if (after != before) {
            undoHistory += HistoryEntry(before, after)
            if (undoHistory.size > MAX_HISTORY_SIZE) {
                undoHistory.removeAt(0)
            }
            redoHistory.clear()
        }
    }

    private fun createElement(localName: String): XamlElement {
        val xamlPrefix = ensureNamespacePrefix(XAML_NAMESPACE, "x", allowDefault = false)
        val presentationPrefix = ensureNamespacePrefix(
            PRESENTATION_NAMESPACE,
            "ui",
            allowDefault = true,
        )
        val attributes = mutableListOf(
            XamlAttribute(
                XamlName("Name", XAML_NAMESPACE, xamlPrefix),
                "${localName}${nextGeneratedName++}",
            ),
        )
        when (localName) {
            "TextBlock" -> attributes += XamlAttribute(XamlName("Text"), "TextBlock")
            "Button" -> attributes += XamlAttribute(XamlName("Content"), "Button")
        }
        return XamlElement(
            XamlName(localName, PRESENTATION_NAMESPACE, presentationPrefix),
            attributes,
        )
    }

    /**
     * Reuse a namespace declaration already present on the document root.
     * If there is no suitable binding, add a prefix declaration to the root.
     * Default namespaces are valid for element names but not for attributes.
     */
    private fun ensureNamespacePrefix(
        namespaceUri: String,
        preferredPrefix: String,
        allowDefault: Boolean,
    ): String? {
        val root = currentDocument.root
        val existing = root.attributes.firstOrNull {
            it.name.namespaceUri == XMLNS_NAMESPACE && it.value == namespaceUri
        }
        if (existing != null) {
            if (existing.name.prefix == "xmlns") return existing.name.localName
            if (allowDefault) return null
        }

        val usedPrefixes = root.attributes
            .filter { it.name.namespaceUri == XMLNS_NAMESPACE && it.name.prefix == "xmlns" }
            .map { it.name.localName }
            .toSet()
        var prefix = preferredPrefix
        var suffix = 1
        while (prefix in usedPrefixes) {
            prefix = "$preferredPrefix$suffix"
            suffix++
        }

        val declaration = XamlAttribute(
            XamlName(prefix, XMLNS_NAMESPACE, "xmlns"),
            namespaceUri,
        )
        currentDocument = currentDocument.copy(
            root = root.copy(attributes = root.attributes + declaration),
        )
        return prefix
    }

    private fun isContainer(element: XamlElement): Boolean =
        element.name.localName in CONTAINER_COMPONENTS

    private companion object {
        val CONTAINER_COMPONENTS = setOf("Window", "Grid", "StackPanel", "Border")
        val LEAF_COMPONENTS = setOf("TextBlock", "Button")
        const val MAX_HISTORY_SIZE = 100

        const val STARTER_XAML = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    Title="Untitled - winui-kt">
                <Grid>
                    <StackPanel>
                        <TextBlock x:Name="Heading" Text="Hello from winui-kt" />
                        <Button x:Name="ActionButton" Content="Click me" />
                    </StackPanel>
                </Grid>
            </Window>
        """
    }
}
