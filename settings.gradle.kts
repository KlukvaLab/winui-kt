pluginManagement {
    repositories {
        gradlePluginPortal()
        mavenCentral()
    }
    resolutionStrategy {
        eachPlugin {
            if (requested.id.id == "io.github.compose-fluent.windows-toolkit") {
                useModule("io.github.compose-fluent:windows-toolkit-gradle-plugin:${requested.version}")
            }
        }
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories { mavenCentral() }
}
rootProject.name = "winui-kt"
include(":xaml-core", ":designer-core")

val hostOs = System.getProperty("os.name")
val isLinux = hostOs.startsWith("Linux", ignoreCase = true)
val isWindows = hostOs.startsWith("Windows", ignoreCase = true)

val includeLinuxUi = isLinux ||
    providers.gradleProperty("includeLinuxUi").orNull == "true"
val includeWindowsUi = isWindows ||
    providers.gradleProperty("includeWindowsUi").orNull == "true" ||
    providers.gradleProperty("includeWinUi").orNull == "true"

if (includeLinuxUi) include(":winui-linux")
if (includeWindowsUi) include(":winui-windows")
