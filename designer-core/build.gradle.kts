plugins {
    kotlin("multiplatform")
}

kotlin {
    jvmToolchain(25)
    jvm()
    mingwX64()

    sourceSets {
        commonMain.dependencies {
            api(project(":xaml-core"))
        }
        jvmTest.dependencies {
            implementation(kotlin("test-junit5"))
            runtimeOnly("org.junit.jupiter:junit-jupiter-engine:5.12.2")
        }
    }
}

tasks.named<Test>("jvmTest") {
    useJUnitPlatform()
}
\n