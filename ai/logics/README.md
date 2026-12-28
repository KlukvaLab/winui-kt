# Project logic notes

This directory contains durable engineering notes for winui-kt: module responsibilities, invariants, build topology, and decisions that are easy to lose during implementation.

These notes explain the reasoning behind the code; they do not override the implementation. When code and a note disagree, inspect the code and tests, then update the note in the same change that establishes the new behavior.

## Notes

| Note | Subject |
| --- | --- |
| [01 — Module boundaries](01-module-boundaries.md) | Responsibilities and allowed dependencies |
| [02 — XAML document model](02-xaml-document-model.md) | Parsing, preservation, editing, serialization, and security |
| [03 — Platform and build topology](03-platform-and-build.md) | JVM, mingwX64, Kotlin/WinRT, and verification |
| [04 — Release process](04-release-process.md) | Tag-triggered Windows pre-releases and binary package limits |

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
