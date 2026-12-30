# Project logic notes

This directory contains durable engineering notes for winui-kt: module responsibilities, invariants, build topology, and decisions that are easy to lose during implementation.

These notes explain the reasoning behind the code; they do not override the implementation. When code and a note disagree, inspect the code and tests, then update the note in the same change that establishes the new behavior.

## Notes

| Note | Subject |
| --- | --- |
| [01 — Module boundaries](01-module-boundaries.md) | Responsibilities and allowed dependencies across Kotlin Designer and WCL |
| [02 — XAML document model](02-xaml-document-model.md) | Parsing, preservation, editing, serialization, and safe preview boundaries |
| [03 — Platform and build topology](03-platform-and-build.md) | Kotlin/JVM, mingwX64, Kotlin/WinRT, .NET, Avalonia, and verification |
| [04 — Release process](04-release-process.md) | Tag-triggered Windows pre-releases and binary package limits |
| [05 — WCL runtime prototype](05-wcl-runtime.md) | What the first Avalonia-backed preview currently implements |
| [06 — WinUI compatibility architecture](06-winui-runtime-architecture.md) | Target architecture: WinUI-compatible runtime with Avalonia as backend |
| [07 — Visual State Manager semantics](07-visual-state-semantics.md) | WinUI state groups, setter/value-source requirements, and staged WCL implementation |
| [Plan — WCL implementation plan](plan.md) | Active implementation milestones, acceptance criteria, and next tasks |

## Architecture at a glance

The repository currently has two distinct UI-related tracks:

- The Kotlin Multiplatform Designer keeps the editable XAML document model, a Windows-native WinUI application shell, and a separate Linux JVM placeholder.
- WCL is a side-by-side .NET prototype that parses a supported XAML subset and creates a Linux-capable preview using Avalonia.

The intended direction for WCL is broader than a one-to-one XAML converter: implement WinUI-facing object, property, layout, control, styling, and interaction semantics, while delegating platform windows and drawing to Avalonia. The repository now has a working preview vertical slice plus a growing backend-neutral runtime; notes 05–07 and the live plan distinguish implemented subsets from deferred WinUI semantics. This is not full WinUI compatibility. See note 06.

## Adding a note

Use a short, descriptive filename. A durable note should include:

- **Status:** implemented, accepted, proposed, or superseded.
- **Date:** when the note was last materially reviewed.
- **Context:** the problem or constraint.
- **Decision:** what the project currently does or has agreed to do.
- **Consequences:** trade-offs and limitations.
- **Code pointers:** the files that implement the behavior.
- **Verification:** commands or CI evidence that support claims.

Do not turn this directory into a transcript or a dump of temporary debugging steps. Keep temporary experiments in issues or pull requests; promote only reusable conclusions here.
