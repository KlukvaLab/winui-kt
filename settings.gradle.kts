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
val includeWinUi = System.getProperty("os.name").startsWith("Windows", ignoreCase = true) ||
    providers.gradleProperty("includeWinUi").orNull == "true"
if (includeWinUi) include(":designer-app")
