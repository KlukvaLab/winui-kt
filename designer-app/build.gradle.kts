plugins {
    kotlin("multiplatform")
    id("io.github.compose-fluent.windows-toolkit") version "0.1.0"
}

kotlin {
    jvmToolchain(25)
    jvm("winuiJvm") {
        compilerOptions {
            freeCompilerArgs.add("-Xno-optimize")
        }
    }
    mingwX64 {
        binaries {
            executable {
                entryPoint = "io.github.klukvalab.winui.designer.main"
            }
        }
    }
    sourceSets {
        getByName("winuiMain").dependencies {
            implementation(project(":designer-core"))
        }
    }
}

windows {
    application {
        mainClass = "io.github.klukvalab.winui.designer.MainKt"
        minWindowsVersion = "10.0.19041.0"
    }
    packageReferences {
        windowsSdk("10.0.26100.0", includeExtensions = false, generateProjection = true)
        nugetPackage("Microsoft.WindowsAppSDK", "2.5.1")
        type("Microsoft.UI.Xaml.Application")
        type("Microsoft.UI.Xaml.LaunchActivatedEventArgs")
        type("Microsoft.UI.Xaml.ResourceDictionary")
        type("Microsoft.UI.Xaml.RoutedEventHandler")
        type("Microsoft.UI.Xaml.Thickness")
        type("Microsoft.UI.Xaml.UIElement")
        type("Microsoft.UI.Xaml.Window")
        type("Microsoft.UI.Xaml.Controls.Button")
        type("Microsoft.UI.Xaml.Controls.Orientation")
        type("Microsoft.UI.Xaml.Controls.StackPanel")
        type("Microsoft.UI.Xaml.Controls.TextBlock")
        type("Microsoft.UI.Xaml.Controls.TextBox")
        type("Microsoft.UI.Xaml.Controls.XamlControlsResources")
    }
}
\n