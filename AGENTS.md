# Instructions for coding agents

This file is the repository-wide working agreement. Follow it together with the relevant notes in [ai/logics/](ai/logics/README.md).

## Before changing code

1. Read README.md and ai/logics/README.md.
2. Read the logic notes relevant to the files or modules being changed.
3. Inspect the current implementation, Gradle configuration, and tests. Do not rely on old chat context when the repository can answer the question.
4. Check the current Git state before editing. Do not overwrite or discard unrelated work.
5. Keep changes scoped to the requested milestone. Do not introduce planned modules or large framework migrations speculatively.

## Architecture boundaries

The intended dependency direction is:

    designer-app → designer-core → xaml-core

- xaml-core owns the XAML document model, parser, serializer, and immutable tree-editing primitives.
- designer-core owns platform-independent designer state and editing operations. It must not depend on WinUI.
- designer-app owns WinUI controls, application startup, Windows SDK projections, and platform-specific integration.
- Keep commonMain code free of Java, WinRT, and other platform-only APIs. Put platform-specific implementations in the appropriate source set.
- designer-ui and preview-engine are roadmap ideas, not current modules. Add them only when a concrete milestone needs them.

Do not reverse dependencies to make a UI implementation easier. Prefer small interfaces in the core over leaking WinUI types into it.

## XAML correctness and security

- Preserve namespaces, prefixes, unknown attributes, text nodes, comments, CDATA, processing instructions, and XML declaration metadata where represented by the model.
- Keep serializer output deterministic. Do not silently normalize meaningful mixed-content whitespace.
- Keep tree-editing operations immutable and route document changes through XamlTreeEditor.
- Treat XAML input as untrusted XML. Reject DOCTYPE; disable external entity and external DTD/schema resolution; never fetch or read external resources while parsing.
- Keep JVM and Native parser behavior aligned. Add tests for both targets when parser behavior changes. Document intentional differences rather than silently accepting them.
- Do not equate safe XML parsing with safe execution of XAML. A future live preview must separately consider object activation, markup extensions, event handlers, and isolation.

## Kotlin Multiplatform and Windows build

- The core modules target JVM and mingwX64. Keep their shared logic in commonMain; platform parser implementations are under jvmMain and mingwX64Main.
- designer-app uses the Kotlin/WinRT Gradle toolkit. Its winuiMain sources are shared by winuiJvm and mingwX64.
- The WinUI app is conditionally included by settings.gradle.kts. A Linux build should not require Windows App tooling just to run core tests.
- Do not replace the Gradle/Kotlin-WinRT build with Amper or another system without a documented decision and a working migration plan.
- Treat the versions in the build files and CI workflow as authoritative. Do not casually upgrade Kotlin, Gradle, JDK, Windows SDK, or Windows App SDK independently.

## Verification

Run the narrowest relevant tests first, then the broader checks.

Portable checks (Linux or Windows):

    gradle clean test
    gradle :xaml-core:compileKotlinMingwX64 :designer-core:compileKotlinMingwX64

The WinUI application build and Native test execution require Windows:

    gradle :designer-app:compileKotlinWinuiJvm
    gradle :xaml-core:mingwX64Test
    gradle :designer-app:linkDebugExecutableMingwX64

A successful compile is not proof that the application runs correctly. Report exactly which tests, compile tasks, link tasks, and runtime checks were completed. Never claim a Windows build was verified from a Linux-only run.

## Keeping project notes useful

- Update ai/logics when a change establishes, supersedes, or materially clarifies an architectural decision.
- Record facts separately from proposals and open questions.
- Include affected modules/files, rationale, consequences, and verification evidence.
- Prefer updating an existing note over adding duplicate notes. Add a new numbered note for a distinct, durable decision.
- Keep README.md focused on project orientation and current build instructions; put implementation rationale and decision history in ai/logics/.
