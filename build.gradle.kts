plugins {
    base
    kotlin("jvm") version "2.4.0" apply false
}
group = "io.github.klukvalab.winui"
version = "0.1.0-SNAPSHOT"
tasks.register("test") {
    group = "verification"
    description = "Runs tests for all project modules."
    dependsOn(":xaml-core:test")
}
tasks.named("check") { dependsOn("test") }
