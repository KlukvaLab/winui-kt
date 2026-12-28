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
}
\n