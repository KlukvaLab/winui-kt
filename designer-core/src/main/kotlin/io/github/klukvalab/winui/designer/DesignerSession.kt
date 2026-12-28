package io.github.klukvalab.winui.designer

import io.github.klukvalab.winui.xaml.XamlAttribute
import io.github.klukvalab.winui.xaml.XamlDocument
import io.github.klukvalab.winui.xaml.XamlElement
import io.github.klukvalab.winui.xaml.XamlElementPath
import io.github.klukvalab.winui.xaml.XamlName
import io.github.klukvalab.winui.xaml.XamlParser
import io.github.klukvalab.winui.xaml.XamlSerializer
import io.github.klukvalab.winui.xaml.XamlTreeEditor

private const val PRESENTATION_NAMESPACE =
    "http://schemas.microsoft.com/winfx/2006/xaml/presentation"
private const val XAML_NAMESPACE =
    "http://schemas.microsoft.com/winfx/2006/xaml"

val DESIGNER_COMPONENTS = listOf(
    "Window", "Grid", "StackPanel", "Border", "TextBlock", "Button",
)

data class DesignerTreeEntry(
    val path: XamlElementPath,
    val localName: String,
    val depth: Int,
    val isSelected: Boolean,
)

/** Platform-independent editor state. All document edits use XamlTreeEditor. */
class DesignerSession {
    private var currentDocument: XamlDocument = XamlParser.parse(STARTER_XAML)
    private var nextGeneratedName = 1

    var selectedPath: XamlElementPath = XamlElementPath(listOf(0, 0))
        private set

    val document: XamlDocument
        get() = currentDocument

    val selectedElement: XamlElement
        get() = XamlTreeEditor.elementAt(currentDocument, selectedPath)

    val selectedType: String
        get() = selectedElement.name.localName

    val valuePropertyName: String
        get() = when (selectedType) {
            "TextBlock" -> "Text"
            "Button" -> "Content"
            else -> "Tag"
        }

    fun select(path: XamlElementPath) {
        XamlTreeEditor.elementAt(currentDocument, path)
        selectedPath = path
    }

    fun selectedName(): String =
        selectedElement.attribute("Name", XAML_NAMESPACE)?.value.orEmpty()

    fun selectedValue(): String =
        selectedElement.attribute(valuePropertyName)?.value.orEmpty()

    fun addElement(localName: String) {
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
        currentDocument = XamlTreeEditor.insertElement(
            currentDocument, parentPath, insertionIndex, createElement(localName),
        )
        selectedPath = parentPath.child(insertionIndex)
    }

    fun createNewWindow() {
        currentDocument = XamlParser.parse(
            """<Window xmlns="$PRESENTATION_NAMESPACE" xmlns:x="$XAML_NAMESPACE" Title="Untitled - winui-kt"><Grid /></Window>""",
        )
        selectedPath = XamlElementPath(listOf(0))
    }

    fun applyProperties(name: String, value: String) {
        val xamlName = XamlName("Name", XAML_NAMESPACE, "x")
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
        if (selectedPath.indices.isEmpty()) return false
        val parentPath = XamlElementPath(selectedPath.indices.dropLast(1))
        currentDocument = XamlTreeEditor.removeElement(
            currentDocument, parentPath, selectedPath.indices.last(),
        )
        selectedPath = parentPath
        return true
    }

    fun treeEntries(): List<DesignerTreeEntry> = buildList {
        fun append(element: XamlElement, path: XamlElementPath, depth: Int) {
            add(DesignerTreeEntry(path, element.name.localName, depth, path == selectedPath))
            element.children.filterIsInstance<XamlElement>().forEachIndexed { index, child ->
                append(child, path.child(index), depth + 1)
            }
        }
        append(currentDocument.root, XamlElementPath(), 0)
    }

    fun toXaml(): String = XamlSerializer.serialize(currentDocument)

    private fun createElement(localName: String): XamlElement {
        val attributes = mutableListOf(
            XamlAttribute(
                XamlName("Name", XAML_NAMESPACE, "x"),
                "${localName}${nextGeneratedName++}",
            ),
        )
        when (localName) {
            "TextBlock" -> attributes += XamlAttribute(XamlName("Text"), "TextBlock")
            "Button" -> attributes += XamlAttribute(XamlName("Content"), "Button")
        }
        return XamlElement(XamlName(localName, PRESENTATION_NAMESPACE), attributes)
    }

    private fun isContainer(element: XamlElement): Boolean =
        element.name.localName in setOf("Window", "Grid", "StackPanel", "Border")

    private companion object {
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
