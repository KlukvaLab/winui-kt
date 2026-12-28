plugins {
    kotlin("multiplatform") version "2.4.0"
    id("io.github.compose-fluent.windows-toolkit") version "0.1.0"
}

kotlin {
    jvmToolchain(25)
    jvm {
        compilerOptions { freeCompilerArgs.add("-Xno-optimize") }
    }
    sourceSets {
        getByName("jvmMain").dependencies {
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
        namespace("Microsoft.UI.Xaml")
        namespace("Microsoft.UI.Xaml.Controls")
    }
}
