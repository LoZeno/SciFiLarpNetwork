# SPEC-17: Configuration documentation in README

## Requirement

The repository root `README.md` documents how to configure, build, run, and troubleshoot each product component and supported hosting mode. This row completes the documentation of the first release candidate, `1.0.0-rc.1`. The installer rows add their own part later ([SPEC-87](SPEC-87-installers-release.md)), and so does the container row ([SPEC-19](SPEC-19-container-deployment.md)).

## Acceptance criteria

- Two clearly separate parts: one for operators who run a release, and one for developers who build from source.
- Document prerequisites and configuration for the web client and its host, the backend, the Management application, and PostgreSQL 19. Say which other versions work, and that the operator then makes the users ([SPEC-80](SPEC-80-production-schema-changes.md)).
- Explain required settings, their purpose, safe local-development defaults, and how to provide secrets without committing them.
- For operators, give the full path of [SPEC-18](SPEC-18-self-hosted-deployment.md) from the archives: choosing the files, PostgreSQL and its users, schema changes ([SPEC-80](SPEC-80-production-schema-changes.md)), the first administrator, certificates ([SPEC-23](SPEC-23-venue-https-certificates.md), [SPEC-82](SPEC-82-certificate-page.md)), firewall ports, and starting.
- Describe the usual set-ups: everything on one computer, Game Master computers with only the Management application, and the web client and backend on separate computers.
- Say that the files are not signed yet, and how to allow them on Windows and macOS, including the tools and scripts in the archives ([SPEC-16](SPEC-16-ci-build-and-packaging.md)).
- Tell operators to keep the server's LAN address the same, with a reserved address in the router or a fixed one, and that of a separate web client computer too.
- Tell operators to keep the server awake during an event: how to turn off sleep on each system, to use mains power, and to leave a laptop's lid open or change what closing it does.
- Document platform/architecture support, updates, and backup/restore.
- Document that English is the default language, list supported languages (at least English and Italian), and explain how users or operators select/configure the language.
- Document closed-intranet/offline installation and configuration, local network addressing, locally served frontend assets, offline dependencies, and how to verify operation without outbound internet access (SPEC-21).
- Commands and configuration examples match the implemented project layout and are verified during implementation; README must not claim unsupported platforms or modes.
- The wiki has the operator's part in English and Italian.

## Verification

- The operator's part is followed word by word on a clean computer with the archives of the release workflow.
- After this row, the user decides when to release `1.0.0-rc.1` by merging a pull request with the labels `release:major` and `release:rc` ([SPEC-83](SPEC-83-versions-and-release-workflow.md)).
