# SPEC-84: PostgreSQL for the installer

## Requirement

The installer can set up PostgreSQL 19 when the computer has none, without internet access, and can use a server that is already there. On PostgreSQL 19 it prepares the two users of [SPEC-80](SPEC-80-production-schema-changes.md). On another version that Marten supports, the operator makes them first.

Requested by the user on 2027-01-01. This row delivers the files and the steps; [SPEC-85](SPEC-85-installer-engine.md) runs them.

## Trial first

Known on 2027-01-02: EDB offers PostgreSQL 19 installers and files for Windows x64 and macOS. Its page does not say which processor the macOS files are for, and for Linux it points to postgresql.org. On Windows ARM64 its installer installs the x64 version; the user ran that one on an ARM64 computer, under Windows' emulation (Prism), and it worked. The rest must be tried before anything is built on it:

| Platform | To find out |
| --- | --- |
| `win-x64` | The EDB files work without their installer, on Windows 11 and on Windows 10 22H2, each a clean system without the Microsoft Visual C++ runtime. |
| `win-arm64` | The x64 files run reliably as a service under Windows' emulation, also on a clean system without the Visual C++ runtime for x64. |
| `osx-arm64` | The EDB files run natively on Apple silicon, also on macOS 14, the lowest version of [SPEC-07](SPEC-07-cross-platform-support.md). |
| `linux-x64`, `linux-arm64` | Which source works offline on Ubuntu and Debian: bundled distribution packages or a build of our own. |

The Windows files of EDB need the Visual C++ runtime (`vcruntime140.dll`), and the archive does not put it beside `postgres.exe`. Developer computers and GitHub's machines usually have it already, so a trial there proves nothing. This row chooses how the installer brings it: beside the PostgreSQL programs, or as Microsoft's own package inside the installer. Its licence terms are recorded for [SPEC-59](SPEC-59-licences-of-shipped-packages.md).

The results, the chosen source, the licence and the added download size are recorded in this file. When a platform has no good answer, stop and ask the user before narrowing support.

## New server

- The installed server belongs to the product alone: its own folder, data folder, service, port and limited system user. It does not replace, change or share another PostgreSQL server.
- It listens on the local computer only. The port is 5432, or the next free one.
- PostgreSQL cannot delete its first superuser, and since version 16 cannot take its superuser right away. The user's request to delete `postgres` is met differently, as agreed on 2027-01-01: the first superuser gets a name of the product's own when the server is created (`initdb --username`), so a `postgres` user never exists.
- That superuser gets a random password, can connect only from the local computer, and is used only to set the server up and to repair it, as SPEC-85 describes. Its password is kept with the maintenance user's ([SPEC-85](SPEC-85-installer-engine.md)).
- The maintenance and runtime users are created with random passwords and the rights of SPEC-80. Passwords use `scram-sha-256`; no connection is accepted without one.

## Server that is already there

- The installer asks for its address and port, and for one of two kinds of login: an administrator, so the installer makes the database and the two users, or a maintenance and a runtime user that the operator already made. An administrator login is used once and never stored.
- It then checks the version, which PostgreSQL tells only after a login:

  | Version | Administrator login | Users made by the operator |
  | --- | --- | --- |
  | 19 | Makes the database and the two users | Uses them |
  | Another one that Marten supports | Changes nothing, and explains that the operator must make the database and the users, with the rights of SPEC-80 | Uses them |
  | One that Marten does not support | Refused | Refused |

- With an administrator login it creates only the product's database and two users. It never deletes or renames `postgres` or any other user, and changes no setting of the server.
- When the database or a user with that name exists, it stops and asks. It never overwrites. The exception is a database or users that the computer's installation record names as the product's own: they are used again, as [SPEC-85](SPEC-85-installer-engine.md) describes.

## Updates

- A product update may carry a newer 19.x and install it over the product's own server, keeping the data.
- Moving to a new major version is outside this row.

## Acceptance criteria

- On every supported platform, a computer without PostgreSQL gets a working server with no internet access.
- No `postgres` user exists on a new server, and no user can connect without a password.
- A second PostgreSQL server on the same computer keeps working, untouched.
- With an existing server, nothing beyond the product's database and users changes, and the administrator login is stored nowhere.
- Every library the PostgreSQL programs need is among the installer's files or is part of the system itself.
- PostgreSQL's licence is in the notices file of [SPEC-59](SPEC-59-licences-of-shipped-packages.md).

## Verification

- CI sets up a new server and an existing one on a runner of each platform, and on each Linux distribution version of [SPEC-07](SPEC-07-cross-platform-support.md), and then starts the backend against it.
- CI lists the libraries each PostgreSQL program loads, and fails when one is neither among the installer's files nor part of a clean system. On Windows, the Visual C++ runtime does not count as part of the system.
- Tests cover a taken port, a wrong login and existing names, a version that Marten does not support, and a server of another supported version with users made by the operator.
