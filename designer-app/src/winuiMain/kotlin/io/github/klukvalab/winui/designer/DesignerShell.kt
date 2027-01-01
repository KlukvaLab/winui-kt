package io.github.klukvalab.winui.designer

import microsoft.ui.xaml.RoutedEventHandler
import microsoft.ui.xaml.Thickness
import microsoft.ui.xaml.UIElement
import microsoft.ui.xaml.controls.Button
import microsoft.ui.xaml.controls.Orientation
import microsoft.ui.xaml.controls.StackPanel
import microsoft.ui.xaml.controls.TextBlock
import microsoft.ui.xaml.controls.TextBox

/** First native WinUI shell backed by the platform-independent DesignerSession. */
class DesignerShell(
    private val setWindowContent: (UIElement) -> Unit,
) {
    private val session = DesignerSession()
    private var sourceDraft: String? = null
    private var sourceFeedback: String = ""

    fun createContent(): UIElement = buildShell()

    private fun rebuild(clearSourceDraft: Boolean = false) {
        if (clearSourceDraft) {
            sourceDraft = null
            sourceFeedback = ""
        }
        setWindowContent(buildShell())
    }

    private fun buildShell(): UIElement {
        val root = StackPanel().apply {
            orientation = Orientation.Vertical
            padding = Thickness(16.0, 16.0, 16.0, 16.0)
            spacing = 12.0
        }

        root.children.add(TextBlock().apply {
            text = "winui-kt"
            fontSize = 28.0
        })
        root.children.add(TextBlock().apply {
            text = "WinUI 3 visual XAML designer — early preview"
            fontSize = 14.0
        })

        val workspace = StackPanel().apply {
            orientation = Orientation.Horizontal
            spacing = 12.0
        }
        workspace.children.add(buildPalettePanel())
        workspace.children.add(buildTreePanel())
        workspace.children.add(buildInspectorPanel())
        root.children.add(workspace)

        root.children.add(TextBlock().apply {
            text = "Generated XAML"
            fontSize = 18.0
        })
        val sourceEditor = TextBox().apply {
            text = sourceDraft ?: session.toXaml()
            isReadOnly = false
            acceptsReturn = true
            width = 780.0
            height = 240.0
        }
        root.children.add(sourceEditor)
        root.children.add(Button().apply {
            content = "Apply XAML"
            click.add(RoutedEventHandler { _, _ ->
                val submitted = sourceEditor.text.orEmpty()
                try {
                    session.loadXaml(submitted)
                    sourceDraft = null
                    sourceFeedback = "XAML parsed and applied"
                } catch (error: IllegalArgumentException) {
                    sourceDraft = submitted
                    sourceFeedback = error.message ?: "Invalid XAML"
                }
                rebuild()
            })
        })
        if (sourceFeedback.isNotEmpty()) {
            root.children.add(TextBlock().apply { text = sourceFeedback })
        }
        return root
    }

    private fun buildPalettePanel(): StackPanel = createPanel("Components", 160.0).apply {
        DESIGNER_COMPONENTS.forEach { component ->
            children.add(Button().apply {
                content = if (component == "Window") "New Window" else component
                click.add(RoutedEventHandler { _, _ ->
                    if (component == "Window") session.createNewWindow()
                    else session.addElement(component)
                    rebuild(clearSourceDraft = true)
                })
            })
        }
    }

    private fun buildTreePanel(): StackPanel = createPanel("Visual Tree", 210.0).apply {
        session.treeEntries().forEach { entry ->
            children.add(Button().apply {
                content = "${"  ".repeat(entry.depth)}${entry.localName}" +
                    if (entry.isSelected) "  •" else ""
                click.add(RoutedEventHandler { _, _ ->
                    session.select(entry.nodeId)
                    rebuild()
                })
            })
        }
    }

    private fun buildInspectorPanel(): StackPanel {
        val selected = session.selectedElement
        return createPanel("Properties", 250.0).apply {
            children.add(TextBlock().apply { text = "Element: ${selected.name.localName}" })
            children.add(TextBlock().apply { text = "x:Name" })

            val nameInput = TextBox().apply {
                text = session.selectedName()
                width = 220.0
            }
            children.add(nameInput)

            children.add(TextBlock().apply { text = session.valuePropertyName })
            val valueInput = TextBox().apply {
                text = session.selectedValue()
                width = 220.0
            }
            children.add(valueInput)

            children.add(Button().apply {
                content = "Apply properties"
                click.add(RoutedEventHandler { _, _ ->
                    session.applyProperties(nameInput.text.orEmpty(), valueInput.text.orEmpty())
                    rebuild(clearSourceDraft = true)
                })
            })
            children.add(Button().apply {
                content = "Delete selected"
                isEnabled = session.selectedPath.indices.isNotEmpty()
                click.add(RoutedEventHandler { _, _ ->
                    session.deleteSelected()
                    rebuild(clearSourceDraft = true)
                })
            })
        }
    }

    private fun createPanel(title: String, width: Double): StackPanel =
        StackPanel().apply {
            this.width = width
            padding = Thickness(8.0, 8.0, 8.0, 8.0)
            spacing = 7.0
            children.add(TextBlock().apply {
                text = title
                fontSize = 18.0
            })
        }
}
