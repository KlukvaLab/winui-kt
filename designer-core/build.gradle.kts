plugins {
    kotlin("jvm")
    `java-library`
}

dependencies {
    api(project(":xaml-core"))
    testImplementation(kotlin("test-junit5"))
    testRuntimeOnly("org.junit.jupiter:junit-jupiter-engine:5.12.2")
}

tasks.test {
    useJUnitPlatform()
}
