# 04 — Release process

- **Status:** implemented pipeline for the Kotlin/Native Windows app; WCL packaging not yet designed
- **Last reviewed:** 2026-12-29

## Context

The project has a working Windows CI link step, but no installer, MSIX packaging, or runtime validation on a clean Windows machine. A release must not present a successful link as proof of a ready-to-use application.

WCL now has a separately runnable Avalonia PreviewHost, but it is a development preview sidecar. It is not currently included in the existing Designer release package and has no independent distribution policy.

## Decision

- Pushes to version tags matching `v*` run the same portable tests and Windows-specific checks as the main CI workflow.
- Only after the Windows Native link succeeds does CI collect the contents of the Kotlin/Native `mingwX64/debugExecutable` output directory.
- CI adds `RELEASE-INFO.txt`, creates a ZIP archive, calculates a SHA-256 checksum, and stores the archive as a short-lived Actions artifact.
- The Windows job publishes the archive and checksum as a GitHub pre-release using `softprops/action-gh-release`.
- The first milestone tag is `v0.1.0-alpha.1`; it is explicitly an alpha pre-release, not a beta or stable release.
- The WCL workflow currently verifies restore, PreviewHost build, and tests; it does not publish binaries.

## Limitations

- The archive is a raw Kotlin/Native debug executable plus files produced beside it. It is not an MSIX/MSI installer and is not guaranteed to be self-contained.
- CI proves JVM compilation, Native parser tests, and Native executable linking. It does not prove that the app launches or works correctly on a clean Windows installation.
- The package may require Windows App SDK runtime components or other machine prerequisites.
- The first Designer shell still has no integrated canvas, WCL live preview, or full file-open/save workflow. The standalone WCL PreviewHost is separate and does not yet communicate with the Kotlin Designer.
- WCL has no packaging, signing, update, or distribution plan yet.
- The repository has not selected a source-code license. A downloadable source archive does not grant additional reuse rights.

## Code pointers

- `.github/workflows/ci.yml`
- `.github/workflows/wcl.yml`
- `README.md`
- `wcl/Wcl.PreviewHost/Wcl.PreviewHost.csproj`

## Verification

The release workflow itself is verified only when a tag run succeeds and the release page contains both the ZIP and its checksum. A successful main-branch CI run alone is not release verification. WCL's current CI is a build/test workflow, not a release workflow.
