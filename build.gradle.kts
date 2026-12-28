plugins {
    base
    kotlin("jvm") version "2.4.0" apply false
    kotlin("multiplatform") version "2.4.0" apply false
}
group = "io.github.klukvalab.winui"
version = "0.1.0-SNAPSHOT"
tasks.register("test") {
    group = "verification"
    description = "Runs tests for platform-independent modules."
    dependsOn(":xaml-core:jvmTest")
    dependsOn(":designer-core:jvmTest")
}
tasks.named("check") { dependsOn("test") }
\n