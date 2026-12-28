plugins {
    kotlin("multiplatform")
}

kotlin {
    jvmToolchain(25)
    jvm()
    mingwX64()

    sourceSets {
        jvmTest.dependencies {
            implementation(kotlin("test-junit5"))
            runtimeOnly("org.junit.jupiter:junit-jupiter-engine:5.12.2")
        }
        mingwX64Test.dependencies {
            implementation(kotlin("test"))
        }
    }
}

tasks.named<Test>("jvmTest") {
    useJUnitPlatform()
}
\n