# 04 — Release process

- **Status:** implemented pipeline
- **Last reviewed:** 2026-12-28

## Context

The project has a working Windows CI link step, but no installer, MSIX packaging, or runtime validation on a clean Windows machine. A release must not present a successful link as proof of a ready-to-use application.

## Decision

- Pushes to version tags matching `v*` run the same portable tests and Windows-specific checks as the main CI workflow.
- Only after the Windows Native link succeeds does CI collect the contents of the Kotlin/Native `mingwX64/debugExecutable` output directory.
- CI adds `RELEASE-INFO.txt`, creates a ZIP archive, calculates a SHA-256 checksum, and stores the archive as a short-lived Actions artifact.
- The Windows job publishes the archive and checksum as a GitHub pre-release using `softprops/action-gh-release`.
- The first milestone tag is `v0.1.0-alpha.1`; it is explicitly an alpha pre-release, not a beta or stable release.

## Limitations

- The archive is a raw Kotlin/Native debug executable plus files produced beside it. It is not an MSIX/MSI installer and is not guaranteed to be self-contained.
- CI proves JVM compilation, Native parser tests, and Native executable linking. It does not prove that the app launches or works correctly on a clean Windows installation.
- The package may require Windows App SDK runtime components or other machine prerequisites.
- The first designer shell has no canvas, live XAML preview, or full file-open/save workflow.
- The repository has not selected a source-code license. A downloadable source archive does not grant additional reuse rights.

## Code pointers

- `.github/workflows/ci.yml`
- `README.md`

## Verification

The release workflow itself is verified only when a tag run succeeds and the release page contains both the ZIP and its checksum. A successful main-branch CI run alone is not release verification.
