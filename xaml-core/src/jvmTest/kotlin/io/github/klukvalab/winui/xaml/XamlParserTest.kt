package io.github.klukvalab.winui.xaml

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Test

class XamlParserTest {
    @Test
    fun parsesNamespacesAndKeepsQualifiedAttributeNames() {
        val document = XamlParser.parse(
            """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:custom="urn:example"
                    x:Class="sample.MainWindow">
                <Button x:Name="Save" Grid.Row="1" custom:Mode="compact" />
            </Window>
            """.trimIndent(),
        )

        assertEquals("Window", document.root.name.localName)
        assertEquals(
            "http://schemas.microsoft.com/winfx/2006/xaml/presentation",
            document.root.name.namespaceUri,
        )
        assertEquals(
            "sample.MainWindow",
            document.root.attribute("Class", "http://schemas.microsoft.com/winfx/2006/xaml")?.value,
        )
        val button = document.root.childrenNamed("Button").single()
        assertEquals("x:Name", button.attributes.first { it.name.localName == "Name" }.name.qualifiedName)
        assertEquals("1", button.attribute("Grid.Row")?.value)
        assertEquals("compact", button.attribute("Mode", "urn:example")?.value)
    }

    @Test
    fun preservesDeclarationMetadata() {
        val document = XamlParser.parse(
            """<?xml version="1.0" encoding="utf-8" standalone="yes"?><Grid />""",
        )
        assertNotNull(document.xmlDeclaration)
        assertEquals("1.0", document.xmlDeclaration?.version)
        assertEquals("utf-8", document.xmlDeclaration?.encoding)
        assertEquals(true, document.xmlDeclaration?.standalone)
    }

    @Test
    fun documentsWithoutDeclarationRemainDeclarationFree() {
        val document = XamlParser.parse("<Grid />")
        assertNull(document.xmlDeclaration)
    }
}
\n