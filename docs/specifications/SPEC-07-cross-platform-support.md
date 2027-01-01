# SPEC-07: Cross-platform and architecture support

## Requirement

The backend, web client, and Avalonia application must support Windows and Linux on x64 and ARM64, and macOS on ARM64 (Apple silicon), subject to the actual support matrices of .NET 10, Avalonia, the selected datastore, and their native dependencies. The user approved excluding 32-bit x86 on 2026-10-31 after upstream review showed it is unavailable for .NET 10 Linux/macOS and Avalonia classifies Windows x86 desktop support as commercial-only Tier 3. The user approved dropping macOS x64 (Intel Macs) on 2026-12-12: Apple sells no Intel Macs, macOS 26 is the last macOS for them, and GitHub retires its last Intel macOS runner (`macos-15-intel`) in fall 2027. Players on an Intel Mac still use the web client in a browser.

On Linux, the supported distributions are Ubuntu and Debian (user decision of 2027-01-01): Ubuntu 24.04 LTS and 26.04 LTS, and Debian 13. .NET 10 lists them as supported (checked on 2027-01-01), and the list is checked again before each release. Avalonia's list names Ubuntu only up to 25.x (read on 2027-01-01), so the evidence for the Management application on 26.04 is this project's own. Fedora is wanted later and is listed under the future work of [SPEC-22](SPEC-22-implementation-order.md).

The lowest supported versions of the other systems:

- **Windows 11 24H2**, on x64 and ARM64. It is in the list of .NET 10 (checked on 2027-01-01). Microsoft stopped updating the Home and Pro editions of 24H2 on 13 October 2026; 25H2 still gets updates.
- **Windows 10 22H2, on x64 only** (asked for by the user on 2027-01-01). Microsoft no longer updates its Home and Pro editions, so .NET 10 lists only Enterprise and IoT editions of Windows 10. The programs are expected to run there, and a trial by hand before each release shows whether they do. When a later .NET or PostgreSQL stops running there, the user decides what happens. Windows 10 on ARM64 is not supported, because it cannot run the x64 files of PostgreSQL.
- **macOS 13** (decided by the user on 2027-01-01). macOS 15 and newer are in the list of .NET 10 and are tested in CI. macOS 13 and 14 are accepted with a warning, after a trial by hand before each release. Checked on 2027-01-01, the shipped parts are built for these versions or newer: Typst 11, .NET 10 and Avalonia 12, `step` and PostgreSQL 18 from EDB 13. [Avalonia's list](https://docs.avaloniaui.net/docs/supported-platforms) (read on 2027-01-01) has macOS 14 and 15 in Tier 2, kept working as well as it can, and macOS 13 and earlier in Tier 3, where it fixes faults only for paying customers. A fault in the windows of the Management application or the installer on macOS 13 may therefore stay. The release page and the installer's warning say so. Nobody has run the product on macOS 13 yet. When a part stops running there, the user decides what happens.
- An old system that still runs the programs is accepted, but not in silence. The release page and the installer say when a version and edition no longer gets security updates, and advise a newer one for the server, which holds the game's secrets and the certificate keys.
- Before each release, the lists of .NET and Avalonia and the end dates of each system are checked again. The [platform support matrix](../architecture/platform-support-matrix.md) records them for each lowest version.

GitHub's x64 Windows machines run Windows Server, so the evidence for Windows 11 on x64 and for Windows 10 comes from trials by hand. GitHub's list of machines has no macOS older than 15.

## Acceptance criteria

- The approved target matrix is exactly `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, and `osx-arm64`; 32-bit x86 and `osx-x64` are not represented as supported.
- Upstream framework/runtime constraints are reviewed and recorded before selecting dependent packages or making support claims.
- Publish/build and smoke-test results are recorded for every approved OS/architecture pair, and on Linux for each supported distribution version, before product release; unsupported or unverified pairs are not represented as shipped support.
- CI validates the full requested matrix where hosted runners and upstream toolchains permit it. Any missing runner coverage has an explicit documented alternative verification.
- Runtime packaging, native dependencies, database setup, file paths, and line endings do not assume Windows or a single CPU architecture.
- If an upstream framework/runtime does not support a requested pair, record the exact limitation and obtain user approval for a compatible alternative before claiming the requirement is met.

## Platform review

- The upstream .NET 10 and Avalonia matrices have been reviewed and recorded in the [platform support matrix](../architecture/platform-support-matrix.md).
- The review identifies 32-bit x86 as unsupported by the official .NET 10 Linux/macOS runtime distributions, and Windows x86 Avalonia desktop support as Tier 3 (commercial support only). The user approved a 64-bit-only matrix, then dropped `osx-x64` on 2026-12-12.
- The framework-level matrix and scope decision are complete. Product-level build/publish and smoke-test evidence remains a release gate for the later Avalonia, deployment, and CI tasks; until that evidence exists, do not claim a target as shipped support.
