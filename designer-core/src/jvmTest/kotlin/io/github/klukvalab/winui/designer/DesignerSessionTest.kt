package io.github.klukvalab.winui.designer

import io.github.klukvalab.winui.xaml.XamlElement
import io.github.klukvalab.winui.xaml.XamlElementPath
import io.github.klukvalab.winui.xaml.XamlName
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
    fun undoAndRedoRestoreDocumentAndSelectionSnapshots() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        val headingId = session.selectedNodeId
        val before = session.toXaml()

        session.applyProperties("Greeting", "Welcome")
        val after = session.toXaml()
        assertTrue(session.canUndo)
        assertFalse(session.canRedo)

        // Selection changes are not edits; redo must still restore the selection
        // that existed immediately after the property change.
        session.select(XamlElementPath(listOf(0, 0, 1)))
        assertTrue(session.undo())
        assertEquals(before, session.toXaml())
        assertEquals(headingId, session.selectedNodeId)
        assertTrue(session.canRedo)
        assertFalse(session.canUndo)

        assertTrue(session.redo())
        assertEquals(after, session.toXaml())
        assertEquals(headingId, session.selectedNodeId)
        assertEquals("Greeting", session.selectedName())
    }

    @Test
    fun moveAndReplaceAreUndoableAndKeepTheSelectedIdentity() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        val selectedId = session.selectedNodeId
        val destination = session.treeEntries().first { it.localName == "Grid" && it.depth == 1 }
        val destinationId = destination.nodeId

        session.moveSelected(destinationId, 1)
        assertEquals(selectedId, session.selectedNodeId)
        assertEquals(XamlElementPath(listOf(0, 1)), session.selectedPath)
        assertTrue(session.undo())
        assertEquals(XamlElementPath(listOf(0, 0, 0)), session.selectedPath)
        assertEquals("TextBlock", session.selectedType)

        session.select(XamlElementPath(listOf(0, 0, 0)))
        session.replaceSelected(XamlElement(XamlName("Button")))
        assertEquals(selectedId, session.selectedNodeId)
        assertEquals("Button", session.selectedType)
        assertTrue(session.undo())
        assertEquals("TextBlock", session.selectedType)
        assertEquals(selectedId, session.selectedNodeId)
    }

    @Test
    fun canMoveNodeIntoListsOnlyValidContainersAndMovePreservesIdentity() {
        val session = DesignerSession()
        val source = session.treeEntries().first { it.localName == "TextBlock" && it.depth == 3 }
        val grid = session.treeEntries().first { it.localName == "Grid" && it.depth == 1 }
        val button = session.treeEntries().first { it.localName == "Button" && it.depth == 3 }

        val stackPanel = session.treeEntries().first { it.localName == "StackPanel" && it.depth == 2 }
        assertTrue(session.canMoveNodeInto(source.nodeId, grid.nodeId))
        assertFalse(session.canMoveNodeInto(source.nodeId, button.nodeId))
        assertFalse(session.canMoveNodeInto(source.nodeId, source.nodeId))
        assertFalse(session.canMoveNodeInto(source.nodeId, stackPanel.nodeId))

        session.select(source.nodeId)
        session.moveNodeInto(source.nodeId, grid.nodeId)
        assertEquals(source.nodeId, session.selectedNodeId)
        assertEquals(XamlElementPath(listOf(0, 1)), session.selectedPath)
        assertEquals("TextBlock", session.selectedType)
        assertTrue(session.undo())
        assertEquals(XamlElementPath(listOf(0, 0, 0)), session.selectedPath)
        assertTrue(session.redo())
        assertEquals(XamlElementPath(listOf(0, 1)), session.selectedPath)
    }

    @Test
    fun emptyBorderAcceptsOneMovedChildAndUndoRestoresIt() {
        val session = DesignerSession()
        session.loadXaml("<Window><Grid><Border /><Button /></Grid></Window>")
        val border = session.treeEntries().first { it.localName == "Border" }
        val button = session.treeEntries().first { it.localName == "Button" }
        session.select(button.nodeId)

        assertTrue(session.canMoveNodeInto(button.nodeId, border.nodeId))
        session.moveNodeInto(button.nodeId, border.nodeId)
        assertEquals(XamlElementPath(listOf(0, 0, 0)), session.selectedPath)
        assertTrue(session.undo())
        assertEquals(XamlElementPath(listOf(0, 1)), session.selectedPath)
        assertTrue(session.canMoveNodeInto(button.nodeId, border.nodeId))
    }

    @Test
    fun moveRejectsInvalidStructuresInsideTheMovedSubtree() {
        val session = DesignerSession()
        session.loadXaml(
            "<Window><Grid><StackPanel><Button><TextBlock /></Button></StackPanel><Border /></Grid></Window>",
        )
        val stackPanel = session.treeEntries().first { it.localName == "StackPanel" }
        val border = session.treeEntries().first { it.localName == "Border" }

        assertFalse(session.canMoveNodeInto(stackPanel.nodeId, border.nodeId))
        session.select(stackPanel.nodeId)
        val before = session.toXaml()
        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.moveNodeInto(stackPanel.nodeId, border.nodeId)
        }
        assertEquals(before, session.toXaml())
        assertFalse(session.canUndo)
    }

    @Test
    fun moveTargetMustBeAnActualRootOrSupportedContainer() {
        val session = DesignerSession()
        session.loadXaml("<Window><Grid><StackPanel><Button /></StackPanel></Grid><StackPanel><Window /></StackPanel></Window>")
        val button = session.treeEntries().first { it.localName == "Button" }
        val nestedWindow = session.treeEntries().first { it.localName == "Window" && it.depth > 0 }
        val grid = session.treeEntries().first { it.localName == "Grid" }

        assertFalse(session.canMoveNodeInto(button.nodeId, nestedWindow.nodeId))
        assertTrue(session.canMoveNodeInto(button.nodeId, grid.nodeId))

        session.select(button.nodeId)
        val before = session.toXaml()
        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.moveSelected(nestedWindow.nodeId, 0)
        }
        assertEquals(before, session.toXaml())
        assertFalse(session.canUndo)
    }

    @Test
    fun replacementRejectsInvalidRootLeafAndBorderStructures() {
        val session = DesignerSession()
        val before = session.toXaml()
        session.select(XamlElementPath(listOf(0, 0, 0)))

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.replaceSelected(
                XamlElement(XamlName("Button"), children = listOf(XamlElement(XamlName("TextBlock")))),
            )
        }
        assertEquals(before, session.toXaml())
        assertFalse(session.canUndo)

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.replaceSelected(XamlElement(XamlName("Window")))
        }
        assertEquals(before, session.toXaml())

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.replaceSelected(
                XamlElement(
                    XamlName("Border"),
                    children = listOf(XamlElement(XamlName("Button")), XamlElement(XamlName("TextBlock"))),
                ),
            )
        }
        assertEquals(before, session.toXaml())
        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.replaceSelected(
                XamlElement(
                    XamlName("Grid"),
                    children = listOf(
                        XamlElement(
                            XamlName("StackPanel"),
                            children = listOf(XamlElement(XamlName("Window"))),
                        ),
                    ),
                ),
            )
        }
        assertEquals(before, session.toXaml())
        assertFalse(session.canUndo)
    }

    @Test
    fun movesIntoNonContainersAndMultiChildBordersAreRejectedTransactionally() {
        val session = DesignerSession()
        val before = session.toXaml()
        session.select(XamlElementPath(listOf(0, 0, 1)))
        val leafId = session.treeEntries().first { it.localName == "TextBlock" && it.depth == 3 }.nodeId

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.moveSelected(leafId, 0)
        }
        assertEquals(before, session.toXaml())
        assertFalse(session.canUndo)

        session.loadXaml("<Window><Grid><Border><TextBlock /></Border><Button /></Grid></Window>")
        val borderId = session.treeEntries().first { it.localName == "Border" }.nodeId
        session.select(XamlElementPath(listOf(0, 1)))
        val beforeBorderMove = session.toXaml()
        assertFalse(session.canMoveNodeInto(session.selectedNodeId, borderId))

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.moveSelected(borderId, 1)
        }
        assertEquals(beforeBorderMove, session.toXaml())
        assertFalse(session.canUndo)
    }

    @Test
    fun aNewEditAfterUndoClearsRedoHistory() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        session.applyProperties("First", "One")
        assertTrue(session.undo())
        assertTrue(session.canRedo)

        session.applyProperties("Second", "Two")

        assertFalse(session.canRedo)
        assertFalse(session.redo())
        assertEquals("Second", session.selectedName())
    }

    @Test
    fun undoHistoryIsBoundedToOneHundredEdits() {
        val session = DesignerSession()
        session.select(XamlElementPath(listOf(0, 0, 0)))
        repeat(105) { index -> session.applyProperties("Heading$index", "Value$index") }

        repeat(100) { assertTrue(session.undo()) }
        assertFalse(session.undo())
        assertEquals("Heading4", session.selectedName())
    }

    @Test
    fun loadingAnotherDocumentClearsUndoAndRedoHistory() {
        val session = DesignerSession()
        session.applyProperties("Edited", "Value")
        assertTrue(session.canUndo)

        session.loadXaml("<Window><Grid /></Window>")

        assertFalse(session.canUndo)
        assertFalse(session.canRedo)
        assertFalse(session.undo())
        assertEquals("Grid", session.selectedType)
    }

    @Test
    fun failedTreeEditLeavesDocumentAndHistoryUnchanged() {
        val session = DesignerSession()
        val before = session.toXaml()
        val selectedId = session.selectedNodeId

        org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            session.moveSelected(selectedId, 0)
        }

        assertEquals(before, session.toXaml())
        assertEquals(selectedId, session.selectedNodeId)
        assertFalse(session.canUndo)
        assertFalse(session.canRedo)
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
