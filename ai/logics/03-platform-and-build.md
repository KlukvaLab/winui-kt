# 03 — Platform and build topology

- **Status:** implemented and CI-verified
- **Last reviewed:** 2026-12-28

## Kotlin targets

The core modules use Kotlin Multiplatform with two targets:

| Module | JVM target | Native target |
| --- | --- | --- |
| xaml-core | jvm | mingwX64 |
| designer-core | jvm | mingwX64 |
| designer-app | winuiJvm | mingwX64 |

The core's common code lives in commonMain. The parser has JVM and Native implementations in jvmMain and mingwX64Main.

The WinUI app uses the Kotlin/WinRT Gradle toolkit. App code in designer-app/src/winuiMain is shared by the winuiJvm and mingwX64 targets. The Native target links a Windows executable, so the app does not need to ship a JVM runtime.

## Conditional inclusion

settings.gradle.kts includes designer-app when Gradle runs on Windows or when -PincludeWinUi=true is supplied. This keeps ordinary Linux core builds independent of Windows application tooling.

The property is useful for inspecting/configuring the WinUI project on Linux, but it does not make the Windows packaging toolchain portable. The Kotlin/WinRT WinApp CLI restore and full WinUI build require a Windows host.

## Toolchain versions

Current versions are defined in the build files and CI workflow, not duplicated here as an independent source of truth:

- Kotlin Gradle plugins: root build.gradle.kts;
- JDK toolchain: module build scripts;
- Gradle CI version: .github/workflows/ci.yml;
- Windows SDK and Windows App SDK: designer-app/build.gradle.kts;
- Kotlin/WinRT toolkit plugin: designer-app/build.gradle.kts.

Change these deliberately and verify all affected targets. Avoid upgrading only one module or one CI job.

## Verification commands

Portable checks on Linux or Windows:

    gradle clean test
    gradle :xaml-core:compileKotlinMingwX64 :designer-core:compileKotlinMingwX64

Windows-specific checks:

    gradle :designer-app:compileKotlinWinuiJvm
    gradle :xaml-core:mingwX64Test
    gradle :designer-app:linkDebugExecutableMingwX64

## CI evidence

On 2026-12-28, GitHub Actions run [#52367913245](https://github.com/KlukvaLab/winui-kt/actions/runs/52367913245) completed successfully:

- Ubuntu: portable tests passed.
- Windows: portable tests passed.
- Windows: :designer-app:compileKotlinWinuiJvm passed.
- Windows: :xaml-core:mingwX64Test passed.
- Windows: :designer-app:linkDebugExecutableMingwX64 passed.

This confirms compilation and linking for that commit. It does not by itself prove runtime behavior on every Windows version or machine.
