# 03 — Platform and build topology

- **Status:** platform module split implemented; CI verification pending
- **Last reviewed:** 2026-12-30

## Kotlin targets

The shared core modules use Kotlin Multiplatform with two targets:

| Module | JVM target | Native target |
| --- | --- | --- |
| xaml-core | jvm | mingwX64 |
| designer-core | jvm | mingwX64 |
| winui-windows | winuiJvm | mingwX64 |
| winui-linux | jvm | — |

The core's common code lives in `commonMain`. The parser has JVM and Native implementations in `jvmMain` and `mingwX64Main`.

The `winui-windows` app uses the Kotlin/WinRT Gradle toolkit. App code in `winui-windows/src/winuiMain` is shared by the `winuiJvm` and `mingwX64` targets. The Native target links a Windows executable, so the app does not need to ship a JVM runtime. The `winui-linux` module is a plain Kotlin/JVM placeholder with no graphical backend.

## Conditional inclusion

`settings.gradle.kts` includes `winui-linux` by default on Linux and `winui-windows` by default on Windows. Use `-PincludeLinuxUi=true` or `-PincludeWindowsUi=true` to include a platform module explicitly. The old `-PincludeWinUi=true` property remains an alias for `includeWindowsUi`.

The Linux placeholder can be compiled with the regular JVM toolchain. Explicitly including `winui-windows` on Linux only configures the Windows project; it does not make the Windows packaging toolchain portable. Kotlin/WinRT restore and full WinUI builds require a Windows host.

## WCL .NET / Avalonia sidecar

WCL is a separate solution under `wcl/`; it does not alter the Kotlin/Gradle toolchain and does not make the existing WinUI application itself run on Linux.

- Target framework: `net10.0`.
- `wcl/global.json` requests SDK `10.0.100` and allows major-version roll-forward.
- Avalonia packages are centrally pinned in `wcl/Directory.Packages.props` (currently `12.2.2`).
- GitHub Actions workflow: `.github/workflows/wcl.yml`.

Linux build and test commands, from the repository root:

    dotnet restore wcl/Wcl.sln
    dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj --configuration Release --no-restore
    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj --configuration Release --no-restore

Run the desktop preview from a graphical Linux session:

    dotnet run --project wcl/Wcl.PreviewHost

The PreviewHost can also accept a XAML file and a theme:

    dotnet run --project wcl/Wcl.PreviewHost -- --xaml path/to/view.xaml --theme dark

The process needs an active desktop display session. A headless SSH shell without the relevant display environment is sufficient for build/tests, but not for confirming a visible window.

## Toolchain versions

Current versions are defined in the build files and CI workflow, not duplicated here as an independent source of truth:

- Kotlin Gradle plugins: root `build.gradle.kts`;
- JDK toolchain: module build scripts;
- Gradle CI version: `.github/workflows/ci.yml`;
- Windows SDK and Windows App SDK: `winui-windows/build.gradle.kts`;
- Kotlin/WinRT toolkit plugin: `winui-windows/build.gradle.kts`;
- .NET SDK: `wcl/global.json` and `.github/workflows/wcl.yml`;
- Avalonia packages: `wcl/Directory.Packages.props`.

Change these deliberately and verify all affected targets. Avoid upgrading only one module or one CI job.

## Verification commands

Portable Kotlin checks on Linux or Windows:

    gradle clean test
    gradle :xaml-core:compileKotlinMingwX64 :designer-core:compileKotlinMingwX64

Windows-specific Kotlin checks:

    gradle :winui-windows:compileKotlinWinuiJvm
    gradle :xaml-core:mingwX64Test
    gradle :winui-windows:linkDebugExecutableMingwX64

Linux placeholder:

    gradle :winui-linux:classes

WCL checks on Linux:

    dotnet build wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj
    dotnet test wcl/Wcl.Tests/Wcl.Tests.csproj

## CI evidence

Kotlin CI run [#52367913245](https://github.com/KlukvaLab/winui-kt/actions/runs/52367913245) completed successfully on 2026-12-28:

- Ubuntu: portable tests passed.
- Windows: portable tests passed.
- Windows: `:designer-app:compileKotlinWinuiJvm` passed (the module was named `designer-app` before the platform split).
- Windows: `:xaml-core:mingwX64Test` passed.
- Windows: `:designer-app:linkDebugExecutableMingwX64` passed (the module was named `designer-app` before the platform split).

WCL workflow run [#52383732781](https://github.com/KlukvaLab/winui-kt/actions/runs/52383732781) completed successfully for commit `411482b` on 2026-12-29:

- NuGet restore passed.
- PreviewHost Release build passed.
- WCL tests passed (10 tests at that commit).

The project owner also launched PreviewHost in a Linux desktop session and demonstrated a working button click and editable TextBox on 2026-12-29. This is a manual smoke test of the current sample, not a claim of full WinUI compatibility or parity across desktop environments.

CI compilation and headless tests do not prove runtime behavior on every Windows/Linux version or machine.
