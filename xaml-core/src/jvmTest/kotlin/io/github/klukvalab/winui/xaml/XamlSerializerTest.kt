package io.github.klukvalab.winui.xaml

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNotEquals
import org.junit.jupiter.api.Test

class XamlSerializerTest {
    @Test
    fun serializesNamespacesAttributesAndNestedElements() {
        val source = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    Title="Editor">
                <StackPanel>
                    <TextBlock x:Name="Heading" Text="Hello &amp; welcome" />
                    <Button Content="Save" />
                </StackPanel>
            </Window>
        """.trimIndent()
        val result = XamlSerializer.serialize(XamlParser.parse(source))
        assertEquals(
            """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Title="Editor">
                <StackPanel>
                    <TextBlock Text="Hello &amp; welcome" x:Name="Heading" />
                    <Button Content="Save" />
                </StackPanel>
            </Window>
            """.trimIndent(),
            result,
        )
    }

    @Test
    fun escapesGeneratedTextAndAttributes() {
        val quotedValue = "A & B " + '"' + "quoted" + '"'
        val document = XamlDocument(
            XamlElement(
                XamlName("TextBlock"),
                attributes = listOf(XamlAttribute(XamlName("Text"), quotedValue)),
                children = listOf(XamlText("left < right & right > left")),
            ),
        )
        assertEquals(
            """<TextBlock Text="A &amp; B &quot;quoted&quot;">left &lt; right &amp; right &gt; left</TextBlock>""",
            XamlSerializer.serialize(document),
        )
    }

    @Test
    fun keepsMixedContentWhitespaceInline() {
        val document = XamlDocument(
            XamlElement(
                XamlName("Run"),
                children = listOf(
                    XamlText("before "),
                    XamlElement(XamlName("Bold"), children = listOf(XamlText("middle"))),
                    XamlText(" after"),
                ),
            ),
        )
        assertEquals(
            "<Run>before <Bold>middle</Bold> after</Run>",
            XamlSerializer.serialize(document),
        )
    }

    @Test
    fun elementIdentityIsInMemoryOnlyAndDoesNotAffectSerializedXaml() {
        val firstParse = XamlParser.parse("<Grid><Button Content=\"Run\" /></Grid>")
        val firstId = firstParse.root.children.filterIsInstance<XamlElement>().single().id
        val serialized = XamlSerializer.serialize(firstParse)
        val secondParse = XamlParser.parse(serialized)
        val secondId = secondParse.root.children.filterIsInstance<XamlElement>().single().id

        assertNotEquals(firstId, secondId)
        assertEquals(serialized, XamlSerializer.serialize(secondParse))
    }

}
