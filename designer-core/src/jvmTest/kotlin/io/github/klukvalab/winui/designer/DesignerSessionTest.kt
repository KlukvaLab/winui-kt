package io.github.klukvalab.winui.designer

import io.github.klukvalab.winui.xaml.XamlElementPath
import io.github.klukvalab.winui.xaml.XamlTreeEditor
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class DesignerSessionTest {
    @Test
    fun startsWithAnEditableSampleWindow() {
        val session = DesignerSession()
        assertEquals("StackPanel", session.selectedType)
        assertEquals(
            listOf("Window", "Grid", "StackPanel", "TextBlock", "Button"),
            session.treeEntries().map { it.localName },
        )
        session.select(XamlElementPath(listOf(0, 0, 0)))
        assertEquals("Heading", session.selectedName())
    }

    @Test
    fun addsAComponentToTheSelectedContainer() {
        val session = DesignerSession()
        session.addElement("Border")
        assertEquals("Border", session.selectedType)
        assertTrue(session.toXaml().contains("<Border"))
        assertTrue(session.toXaml().contains("x:Name=\"Border1\""))
    }

    @Test
    fun addingAfterSelectingALeafUsesItsParentContainer() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        session.addElement("TextBlock")
        assertEquals("TextBlock", session.selectedType)
        assertEquals(
            listOf("TextBlock", "Button", "TextBlock"),
            session.treeEntries().filter { it.depth == 3 }.map { it.localName },
        )
    }

    @Test
    fun propertyInspectorEditsNameAndPrimaryValue() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        session.applyProperties("Greeting", "Welcome")
        assertEquals("Greeting", session.selectedName())
        assertEquals("Welcome", session.selectedValue())
        assertTrue(session.toXaml().contains("x:Name=\"Greeting\""))
        assertTrue(session.toXaml().contains("Text=\"Welcome\""))
    }

    @Test
    fun deletingSelectedElementReturnsSelectionToItsParent() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 1)))
        assertTrue(session.deleteSelected())
        assertEquals("StackPanel", session.selectedType)
        assertFalse(session.treeEntries().any { it.localName == "Button" })
    }

    @Test
    fun loadsExistingXamlAndSelectsItsFirstChild() {
        val session = DesignerSession()
        session.loadXaml(
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Grid><Button Content="Open" /></Grid></Window>""",
        )

        assertEquals(listOf("Window", "Grid", "Button"), session.treeEntries().map { it.localName })
        assertEquals("Grid", session.selectedType)
    }

    @Test
    fun invalidXamlDoesNotReplaceTheCurrentDocument() {
        val session = DesignerSession()
        val before = session.toXaml()

        org.junit.jupiter.api.Assertions.assertThrows(
            IllegalArgumentException::class.java,
        ) {
            session.loadXaml("<Window><Grid></Window>")
        }

        assertEquals(before, session.toXaml())
        assertEquals("StackPanel", session.selectedType)
    }

    @Test
    fun insertedElementsReuseExistingNamespacePrefixes() {
        val session = DesignerSession()
        session.loadXaml(
            """<ui:Window xmlns:ui="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:markup="http://schemas.microsoft.com/winfx/2006/xaml"><ui:StackPanel /></ui:Window>""",
        )

        session.addElement("TextBlock")
        session.applyProperties("Greeting", "Hello")

        val result = session.toXaml()
        assertTrue(result.contains("<ui:TextBlock"))
        assertTrue(result.contains("markup:Name="))
        assertTrue(result.contains("xmlns:ui="))
    }


    @Test
    fun newWindowResetsTheDocumentToAnEmptyGrid() {
        val session = DesignerSession()
        session.createNewWindow()
        assertEquals(listOf("Window", "Grid"), session.treeEntries().map { it.localName })
        assertEquals("Grid", session.selectedType)
    }

    @Test
    fun visualTreeEntriesExposeStableIdsAndSessionSelectionUsesThem() {
        val session = DesignerSession()
        val heading = session.treeEntries().first { entry ->
            XamlTreeEditor.elementById(session.document, entry.nodeId)
                ?.attribute("Name", "http://schemas.microsoft.com/winfx/2006/xaml")?.value == "Heading"
        }

        session.select(heading.nodeId)
        val selectedId = session.selectedNodeId
        session.applyProperties("Greeting", "Welcome")

        assertEquals(selectedId, session.selectedElement.id)
        assertEquals(selectedId, session.treeEntries().single { it.isSelected }.nodeId)
        assertEquals(XamlElementPath(listOf(0, 0, 0)), session.selectedPath)
    }

}
