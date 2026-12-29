package io.github.klukvalab.winui.xaml

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertTrue

class NativeXamlParserTest {
    @Test
    fun parsesNamespacesAndNumericEntities() {
        val document = XamlParser.parse(
            """<ui:Window xmlns:ui="urn:ui" xmlns:x="urn:x"><ui:Button x:Name="Start" Content="A &amp; B&#33;" /></ui:Window>""",
        )

        assertEquals("urn:ui", document.root.name.namespaceUri)
        val button = document.root.children.filterIsInstance<XamlElement>().single()
        assertEquals("Start", button.attribute("Name", "urn:x")?.value)
        assertEquals("A & B!", button.attribute("Content")?.value)
    }

    @Test
    fun preservesCommentsCDataAndProcessingInstructions() {
        val document = XamlParser.parse(
            """<Grid><?designer keep?><!-- marker --><![CDATA[a < b]]></Grid>""",
        )

        assertTrue(document.root.children[0] is XamlProcessingInstruction)
        assertTrue(document.root.children[1] is XamlComment)
        val cdata = document.root.children[2] as XamlText
        assertEquals("a < b", cdata.value)
        assertTrue(cdata.isCData)
    }

    @Test
    fun rejectsDtdsUnknownEntitiesAndMalformedTags() {
        assertFailsWith<XamlParseException> {
            XamlParser.parse("""<!DOCTYPE Grid [<!ENTITY x SYSTEM "file:///secret">]><Grid>&x;</Grid>""")
        }
        assertFailsWith<XamlParseException> {
            XamlParser.parse("<Grid>&notDefined;</Grid>")
        }
        assertFailsWith<XamlParseException> {
            XamlParser.parse("<Grid><Button></Grid>")
        }
    }
}
