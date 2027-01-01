package io.github.klukvalab.winui.xaml

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Test

class XamlTreeEditorTest {
    @Test
    fun setAndRemoveAttributeOnlyChangesTheSelectedElement() {
        val document = XamlParser.parse(
            """<Grid xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><Button x:Name="A" Content="Open" /><Button x:Name="B" Content="Close" /></Grid>""",
        )
        val selected = XamlElementPath().child(0)
        val edited = XamlTreeEditor.setAttribute(
            document,
            selected,
            XamlAttribute(XamlName("Content"), "Save"),
        )
        val withoutName = XamlTreeEditor.removeAttribute(
            edited,
            selected,
            XamlName("Name", "http://schemas.microsoft.com/winfx/2006/xaml", "x"),
        )

        val first = XamlTreeEditor.elementAt(withoutName, selected)
        val second = XamlTreeEditor.elementAt(withoutName, XamlElementPath().child(1))
        assertEquals("Save", first.attribute("Content")?.value)
        assertNull(first.attribute("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))
        assertEquals("Close", second.attribute("Content")?.value)

        // The operation is immutable; the source document still has its original values.
        assertEquals("Open", XamlTreeEditor.elementAt(document, selected).attribute("Content")?.value)
    }

    @Test
    fun insertAndRemoveElementsUseVisualTreeIndices() {
        val document = XamlParser.parse("<Grid>\n  <Button />\n  <TextBlock />\n</Grid>")
        val inserted = XamlTreeEditor.insertElement(
            document,
            XamlElementPath(),
            1,
            XamlElement(XamlName("Border")),
        )
        assertEquals(
            listOf("Button", "Border", "TextBlock"),
            inserted.root.children.filterIsInstance<XamlElement>().map { it.name.localName },
        )

        val removed = XamlTreeEditor.removeElement(inserted, XamlElementPath(), 0)
        assertEquals(
            listOf("Border", "TextBlock"),
            removed.root.children.filterIsInstance<XamlElement>().map { it.name.localName },
        )
    }

    @Test
    fun pathsIgnoreCommentsAndTextNodes() {
        val document = XamlParser.parse("<Grid><!-- marker --><Button /><TextBlock /></Grid>")
        val selected = XamlTreeEditor.elementAt(document, XamlElementPath().child(1))
        assertEquals("TextBlock", selected.name.localName)
    }

    @Test
    fun invalidPathsAreRejected() {
        val document = XamlParser.parse("<Grid><Button /></Grid>")
        assertThrows(IllegalArgumentException::class.java) {
            XamlTreeEditor.elementAt(document, XamlElementPath().child(4))
        }
        assertThrows(IllegalArgumentException::class.java) {
            XamlTreeEditor.insertElement(
                document,
                XamlElementPath(),
                2,
                XamlElement(XamlName("Border")),
            )
        }
    }

    @Test
    fun stableElementIdentityResolvesAfterSiblingInsertionAndAttributeEdits() {
        val document = XamlParser.parse(
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Grid><Button Content="Run" /><TextBlock Text="Selected" /></Grid></Window>""",
        )
        val selectedPath = XamlElementPath(listOf(0, 1))
        val selectedId = XamlTreeEditor.elementAt(document, selectedPath).id

        val withAttribute = XamlTreeEditor.setAttribute(
            document,
            selectedPath,
            XamlAttribute(XamlName("Tag"), "preserve-id"),
        )
        val withNewSibling = XamlTreeEditor.insertElement(
            withAttribute,
            XamlElementPath(listOf(0)),
            0,
            XamlElement(XamlName("TextBlock")),
        )

        assertEquals(XamlElementPath(listOf(0, 2)), XamlTreeEditor.pathOf(withNewSibling, selectedId))
        assertEquals(selectedId, XamlTreeEditor.elementById(withNewSibling, selectedId)?.id)
        assertEquals("Selected", XamlTreeEditor.elementById(withNewSibling, selectedId)?.attribute("Text")?.value)
        assertEquals("preserve-id", XamlTreeEditor.elementAt(withNewSibling, XamlElementPath(listOf(0, 2))).attribute("Tag")?.value)

        val withoutEarlierSibling = XamlTreeEditor.removeElement(
            withNewSibling,
            XamlElementPath(listOf(0)),
            0,
        )
        assertEquals(XamlElementPath(listOf(0, 1)), XamlTreeEditor.pathOf(withoutEarlierSibling, selectedId))
        assertEquals(selectedId, XamlTreeEditor.elementById(withoutEarlierSibling, selectedId)?.id)
    }

    @Test
    fun rejectsInsertionThatWouldDuplicateElementIdentities() {
        val document = XamlParser.parse(
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Grid><Button /></Grid></Window>""",
        )
        val existing = XamlTreeEditor.elementAt(document, XamlElementPath(listOf(0, 0)))

        val exception = org.junit.jupiter.api.Assertions.assertThrows(IllegalArgumentException::class.java) {
            XamlTreeEditor.insertElement(document, XamlElementPath(listOf(0)), 0, existing)
        }

        assertTrue(exception.message.orEmpty().contains("identity already present"))
    }

    @Test
    fun rejectsInsertionSubtreesWithRepeatedElementIdentities() {
        val document = XamlParser.parse("<Grid />")
        val original = XamlElement(XamlName("Button"))
        val subtreeWithRepeatedId = XamlElement(
            XamlName("StackPanel"),
            children = listOf(original, original.copy(name = XamlName("TextBlock"))),
        )

        val exception = assertThrows(IllegalArgumentException::class.java) {
            XamlTreeEditor.insertElement(document, XamlElementPath(), 0, subtreeWithRepeatedId)
        }

        assertTrue(exception.message.orEmpty().contains("duplicate element identities"))
    }

    @Test
    fun parsedElementsReceiveDistinctStableIdentities() {
        val document = XamlParser.parse(
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Grid><Button /><TextBlock /></Grid></Window>""",
        )
        val ids = listOf(
            document.root.id,
            document.root.children.filterIsInstance<XamlElement>()[0].id,
            document.root.children.filterIsInstance<XamlElement>()[0].children.filterIsInstance<XamlElement>()[0].id,
            document.root.children.filterIsInstance<XamlElement>()[0].children.filterIsInstance<XamlElement>()[1].id,
        )

        assertEquals(ids.size, ids.toSet().size)
    }

}
