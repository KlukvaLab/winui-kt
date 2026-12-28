plugins {
    kotlin("jvm")
}
kotlin { jvmToolchain(25) }
dependencies {
    testImplementation(kotlin("test-junit5"))
    testRuntimeOnly("org.junit.jupiter:junit-jupiter-engine:5.12.2")
}
tasks.test { useJUnitPlatform() }
