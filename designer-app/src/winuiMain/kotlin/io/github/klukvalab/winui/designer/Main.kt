package io.github.klukvalab.winui.designer

import microsoft.ui.xaml.Application
import microsoft.ui.xaml.LaunchActivatedEventArgs
import microsoft.ui.xaml.Window
import microsoft.ui.xaml.controls.XamlControlsResources

private var activeApplication: DesignerApplication? = null

fun main() {
    Application.start {
        activeApplication = DesignerApplication()
    }
    activeApplication = null
}

class DesignerApplication : Application() {
    private var mainWindow: Window? = null

    override fun onLaunched(args: LaunchActivatedEventArgs?) {
        val resources = checkNotNull(this.resources)
        val mergedDictionaries = checkNotNull(resources.mergedDictionaries)
        mergedDictionaries.add(XamlControlsResources())

        val window = Window()
        window.title = "winui-kt — XAML Designer"
        val shell = DesignerShell { content -> window.content = content }
        window.content = shell.createContent()
        mainWindow = window
        window.activate()
    }
}
