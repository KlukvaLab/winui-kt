package io.github.klukvalab.winui.xaml

import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Test

class XamlSecurityTest {
    @Test
    fun rejectsDocumentsWithDoctypeDeclarations() {
        val source = """
            <!DOCTYPE Grid [
                <!ENTITY local SYSTEM "file:///etc/passwd">
            ]>
            <Grid>&local;</Grid>
        """.trimIndent()
        assertThrows(XamlParseException::class.java) {
            XamlParser.parse(source)
        }
    }

    @Test
    fun rejectsMalformedXml() {
        assertThrows(XamlParseException::class.java) {
            XamlParser.parse("<Grid><Button></Grid>")
        }
    }

    @Test
    fun rejectsEmptyInput() {
        assertThrows(XamlParseException::class.java) {
            XamlParser.parse("  \n")
        }
    }

    @Test
    fun rejectsInputAboveTheSharedMaximumLength() {
        val source = "x".repeat(16 * 1024 * 1024 + 1)

        val exception = assertThrows(XamlParseException::class.java) {
            XamlParser.parse(source)
        }

        org.junit.jupiter.api.Assertions.assertTrue(
            exception.message.orEmpty().contains("size limit"),
        )
    }

    @Test
    fun acceptsTheSharedMaximumElementDepth() {
        val depth = 512
        val source = "<Grid>".repeat(depth) + "</Grid>".repeat(depth)

        val document = XamlParser.parse(source)

        org.junit.jupiter.api.Assertions.assertEquals("Grid", document.root.name.localName)
    }

    @Test
    fun rejectsElementNestingBeyondTheSharedMaximumDepth() {
        val depth = 513
        val source = "<Grid>".repeat(depth) + "</Grid>".repeat(depth)

        val exception = assertThrows(XamlParseException::class.java) {
            XamlParser.parse(source)
        }

        org.junit.jupiter.api.Assertions.assertNotNull(exception.message)
    }

}
