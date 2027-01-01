# Platform and architecture support matrix

## Approved requirement and review status

The user approved 64-bit-only support on Windows, Linux, and macOS. The required runtime identifiers are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, and `osx-arm64`. Thirty-two-bit x86 and `osx-x64` (Intel Macs) are explicitly out of scope and must not be advertised or packaged as supported product targets.

Here, **x86 means 32-bit Intel**, distinct from **x64**, which includes Intel/AMD 64-bit processors. This distinction matters: current macOS and Linux .NET distributions provide x64 and ARM64 binaries, but not a 32-bit x86 .NET 10 runtime. The .NET 10 download matrix does list a Windows x86 SDK/runtime.

| Operating system | Architecture | .NET 10 upstream availability | Avalonia desktop status | Result |
|---|---|---|---|---|
| Windows | x86 (32-bit) | .NET 10 binaries exist | Avalonia Tier 3 (commercial support only) on earlier Windows builds | Explicitly out of scope by user approval |
| Windows | x64 | Available | Tier 1 on Windows 11 24H2+, Tier 2 on Windows 11 22H2 and Windows 10 22H2 | Approved target; product release build and smoke test remain pending |
| Windows | ARM64 | Available | Tier 1 on Windows 11 24H2+, Tier 2 on Windows 11 22H2 | Approved target; product release build and smoke test remain pending |
| Linux | x86 (32-bit) | No official .NET 10 x86 Linux distribution listed; Linux ARM32 is a different architecture | Not in the listed desktop Linux architectures | Explicitly out of scope by user approval |
| Linux | x64 | Available | Tier 1 for Ubuntu 25.x and Debian 13; Fedora 43 | Approved target; distro, display-library, product build, and smoke-test evidence remain pending |
| Linux | ARM64 | Available | Tier 1 for Ubuntu 25.x and Debian 13; Tier 2 on older listed Ubuntu/Debian versions | Approved target; distro, display-library, product build, and smoke-test evidence remain pending |
| macOS | x86 (32-bit) | No official .NET 10 macOS x86 distribution; the published Intel target is x64 | Not listed | Explicitly out of scope by user approval |
| macOS | x64 | Available for Intel Macs | Tier 1 on macOS 26; Tier 2 on macOS 14/15 | Dropped by user approval on 2026-12-12 |
| macOS | ARM64 | Available for Apple silicon | Tier 1 on macOS 26; Tier 2 on macOS 14/15; Tier 3 on macOS 13 and earlier | Approved target; product release build and smoke test remain pending |

Approval resolves the 32-bit scope conflict and establishes the framework-level target matrix; it does not mean all targets have already been built, published, or smoke-tested. Product-level verification for all five RIDs, including native dependencies, packaging, database setup, and runtime behavior, is a release gate in the later Avalonia, deployment, and CI steps. Do not claim a target as shipped support before that evidence exists.

The CI job `card-printing-platforms` runs the character card API tests on a GitHub-hosted runner for each of the five RIDs (`ubuntu-latest`, `ubuntu-24.04-arm`, `windows-latest`, `windows-11-arm`, `macos-latest`). It checks that the bundled Typst downloads, runs, and renders cards on each target with PostgreSQL. It is backend evidence for one feature, not the full release smoke test.

## Lowest accepted versions

Decided on 2027-01-01 in [SPEC-07](../specifications/SPEC-07-cross-platform-support.md). Both upstream lists were read that day. "Warning" means that the installer and the release page warn about the version.

| System | Architectures | .NET 10 list | Avalonia list | Accepted |
|---|---|---|---|---|
| Windows 11 24H2 | x64, ARM64 | Listed | Tier 1 | Yes; warning on Home and Pro, which get no more security updates |
| Windows 10 22H2 | x64 | Enterprise and IoT editions only | Tier 2 | Warning |
| macOS 15 | ARM64 | Listed | Tier 2 | Yes |
| macOS 14 | ARM64 | Not listed | Tier 2 | Warning |
| macOS 13 and earlier | ARM64 | Not listed | Tier 3: faults are fixed only for paying customers | No |
| Ubuntu 24.04 LTS | x64, ARM64 | Listed | Tier 2 | Yes |
| Ubuntu 26.04 LTS | x64, ARM64 | Listed | Not named; the list ends at 25.x, and it counts what it does not name as Tier 3 | Yes, on this project's own tests |
| Debian 13 | x64, ARM64 | Listed | Tier 1 | Yes |

These are decisions, not evidence: no release has been tried on any of them yet.

## Upstream evidence reviewed

Reviewed 2026-10-31:

- Microsoft, [.NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0): Windows SDK downloads list x64, x86, and ARM64; Linux lists x64, ARM64, and ARM32; macOS lists x64 and ARM64. Linux ARM32 does not satisfy x86.
- Microsoft, [.NET on Windows support matrix](https://learn.microsoft.com/en-us/dotnet/core/install/windows): .NET 10 lists Windows client x64, x86, and ARM64.
- Microsoft, [.NET on macOS](https://learn.microsoft.com/en-us/dotnet/core/install/macos): installer architectures are ARM64 and x64.
- Avalonia, [supported platforms](https://docs.avaloniaui.net/docs/supported-platforms): Windows x86 on earlier Windows builds is Tier 3 (commercial support only); supported desktop Linux tables list x64/ARM64; macOS lists ARM64/x64.

These are upstream framework matrices, not proof that this product's eventual dependencies, native assets, database package, or application builds work on those targets.

## Scope decision

The user approved a 64-bit-only platform matrix on 2026-10-31. Do not claim Linux/macOS 32-bit x86 support through .NET 10 or treat Avalonia's Windows x86 Tier 3 classification as ordinary open-source support. Keep the product build/publish/smoke-test release gate open until evidence for all five approved RIDs is recorded.

The user dropped `osx-x64` on 2026-12-12. Reviewed that day:

- Apple sells no Intel Macs. macOS 26 Tahoe is the last macOS for them; macOS 27 needs Apple silicon ([TechRadar](https://www.techradar.com/computing/mac-os/its-official-your-intel-mac-wont-get-macos-27-with-macos-tahoe-26-marking-the-end-of-an-era)).
- GitHub's `macos-15-intel` is its last Intel macOS runner and retires in fall 2027 ([GitHub changelog](https://github.blog/changelog/2025-09-19-github-actions-macos-13-runner-image-is-closing-down/)).
- Players on an Intel Mac still use the web client in a browser; only the backend and the Management application need a macOS build.
