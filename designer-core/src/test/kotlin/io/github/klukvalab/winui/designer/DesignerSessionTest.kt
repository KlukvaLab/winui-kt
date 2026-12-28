package io.github.klukvalab.winui.designer

import io.github.klukvalab.winui.xaml.XamlElementPath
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
    fun newWindowResetsTheDocumentToAnEmptyGrid() {
        val session = DesignerSession()
        session.createNewWindow()
        assertEquals(listOf("Window", "Grid"), session.treeEntries().map { it.localName })
        assertEquals("Grid", session.selectedType)
    }
}
